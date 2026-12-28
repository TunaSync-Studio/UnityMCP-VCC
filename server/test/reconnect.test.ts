// Reconnect state machine: bye(domain_reload) -> degraded hold queue -> mock
// rebinds -> held call completes. Plus the ghost-socket regression guard and
// grace exhaustion.

import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { Config } from "../src/config.js";
import { UnityMcpError } from "../src/errors.js";
import { Connection, type ConnectionEvents } from "../src/transport/connection.js";
import { UnityClient } from "../src/unity/client.js";
import type { Envelope, HelloPayload, ResPayload } from "../src/protocol.js";
import { MockPlugin } from "./mock-plugin.js";

function sleep(ms: number): Promise<void> {
  return new Promise((r) => setTimeout(r, ms));
}

async function waitFor(cond: () => boolean, timeoutMs = 5000, stepMs = 20): Promise<void> {
  const deadline = Date.now() + timeoutMs;
  while (!cond()) {
    if (Date.now() > deadline) throw new Error("waitFor timed out");
    await sleep(stepMs);
  }
}

describe("reconnect", () => {
  let tmp: string;
  let cfg: Config;
  let mock: MockPlugin;
  let client: UnityClient | null = null;

  beforeEach(() => {
    tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-reconn-"));
    cfg = { projectSelector: undefined, registryDir: tmp, defaultTimeoutMs: 5000 };
  });

  afterEach(async () => {
    client?.dispose();
    client = null;
    await mock.stop();
    fs.rmSync(tmp, { recursive: true, force: true });
  });

  it("holds a call through a domain reload and completes it after rebind", async () => {
    mock = new MockPlugin({ registryDir: tmp });
    await mock.start();
    client = new UnityClient({
      config: cfg,
      backoffMs: [50, 100, 200],
      heartbeatMs: 0,
    });

    await client.call("sys.echo", { warm: 1 });
    expect(client.getState()).toBe("ready");
    expect(mock.connectionCount).toBe(1);

    await mock.simulateReload({ resumeMs: 300, resumeHintMs: 100 });
    await waitFor(() => client!.getState() !== "ready");

    // Issued while degraded/reconnecting: must wait in the hold queue.
    const held = client.call("sys.echo", { heldCall: true }, { timeoutMs: 10_000 });
    const state = client.getState();
    expect(["degraded", "reconnecting", "connecting", "handshaking"]).toContain(state);

    const result = (await held) as Record<string, unknown>;
    expect(result).toEqual({ heldCall: true });
    expect(client.getState()).toBe("ready");
    expect(mock.connectionCount).toBe(2);
  });

  it("sends a request again when a reload hit before anything of it ran", async () => {
    let calls = 0;
    mock = new MockPlugin({
      registryDir: tmp,
      handlers: {
        "eval.run": async (params, ctx) => {
          calls += 1;
          if (calls === 1) await ctx.delay(60_000); // waits for the compile, then the reload hits
          return { ran: calls, params };
        },
      },
    });
    await mock.start();
    client = new UnityClient({ config: cfg, backoffMs: [50, 100, 200], heartbeatMs: 0 });

    const call = client.call("eval.run", { code: "x" }, { timeoutMs: 10_000 });
    await waitFor(() => calls === 1);
    const reload = mock.simulateReload({ resumeMs: 200, notStarted: true, byeDelayMs: 150 });
    await sleep(50);
    // Between that answer and the bye the old connection takes nothing any more.
    const later = client.call("sys.echo", { later: true }, { timeoutMs: 10_000 });
    await reload;

    expect(await call).toEqual({ ran: 2, params: { code: "x" } });
    expect(await later).toEqual({ later: true });
    expect(mock.connectionCount).toBe(2);
    const ids = mock.received.reqs.filter((r) => r.method === "eval.run").map((r) => r.id);
    expect(new Set(ids).size).toBe(2);
    expect(mock.received.reqs.filter((r) => r.method === "sys.echo")).toHaveLength(1);
  });

  it("sends a request again that crossed the bye of a reload", async () => {
    let calls = 0;
    mock = new MockPlugin({
      registryDir: tmp,
      handlers: {
        "eval.run": async (_params, ctx) => {
          calls += 1;
          if (calls === 1) await ctx.delay(60_000);
          return { ran: calls };
        },
      },
    });
    await mock.start();
    client = new UnityClient({ config: cfg, backoffMs: [50, 100, 200], heartbeatMs: 0 });

    const call = client.call("eval.run", { code: "x" }, { timeoutMs: 10_000 });
    await waitFor(() => calls === 1);
    await mock.simulateReload({ resumeMs: 100, crossed: true });
    expect(await call).toEqual({ ran: 2 });
  });

  it("never repeats a request that may have run", async () => {
    let calls = 0;
    mock = new MockPlugin({
      registryDir: tmp,
      handlers: {
        "eval.run": async (_params, ctx) => {
          calls += 1;
          await ctx.delay(60_000);
        },
      },
    });
    await mock.start();
    client = new UnityClient({ config: cfg, backoffMs: [50, 100, 200], heartbeatMs: 0 });

    const call = client.call("eval.run", { code: "x" }, { timeoutMs: 10_000 });
    const outcome = expect(call).rejects.toMatchObject({ code: "DOMAIN_RELOAD", retryable: true });
    await waitFor(() => calls === 1);
    await mock.simulateReload({ resumeMs: 100 });
    await outcome;
    await waitFor(() => client!.getState() === "ready", 8000);
    expect(calls).toBe(1);
  });

  it("a request held for a second try can still be cancelled", async () => {
    let calls = 0;
    mock = new MockPlugin({
      registryDir: tmp,
      handlers: {
        "eval.run": async (_params, ctx) => {
          calls += 1;
          await ctx.delay(60_000);
        },
      },
    });
    await mock.start();
    client = new UnityClient({ config: cfg, backoffMs: [50, 100, 200], heartbeatMs: 0 });

    const abort = new AbortController();
    const call = client.call("eval.run", { code: "x" }, { timeoutMs: 10_000, signal: abort.signal });
    const outcome = expect(call).rejects.toMatchObject({ code: "CANCELLED" });
    await waitFor(() => calls === 1);
    await mock.simulateReload({ resumeMs: 600, notStarted: true });
    abort.abort();
    await outcome;
    await waitFor(() => client!.getState() === "ready", 8000);
    expect(calls).toBe(1);
  });

  it("ghost regression (Connection level): destroying conn A leaves conn B fully working", async () => {
    mock = new MockPlugin({ registryDir: tmp });
    const port = await mock.start();

    const hello: HelloPayload = {
      v: { min: 1, max: 1 },
      client: { name: "ghost-test", version: "0", pid: process.pid, sessionId: "ghost" },
      features: [],
    };
    const silent: ConnectionEvents = {
      onRes: () => undefined,
      onProgress: () => undefined,
      onEvent: () => undefined,
      onBye: () => undefined,
      onClose: () => undefined,
      onError: () => undefined,
    };

    const connA = new Connection({ host: "127.0.0.1", port, hello, events: silent });
    await connA.connect();

    let bRes: ResPayload | null = null;
    let bClosed = false;
    const connB = new Connection({
      host: "127.0.0.1",
      port,
      hello,
      events: {
        ...silent,
        onRes: (_id, payload) => {
          bRes = payload;
        },
        onClose: () => {
          bClosed = true;
        },
      },
    });
    await connB.connect();
    connB.release();

    // Kill A while B is live. B must be completely unaffected.
    connA.destroy();
    await sleep(50);
    expect(connB.state).toBe("ready");
    expect(bClosed).toBe(false);

    const req: Envelope = {
      id: "ghost-req-1",
      type: "req",
      payload: { method: "sys.echo", params: { via: "B" } },
    };
    expect(connB.send(req)).toBe(true);
    await waitFor(() => bRes !== null);
    expect(bRes).toEqual({ ok: true, result: { via: "B" } });
    connB.destroy();
  });

  it("ghost regression (client level): a stale connection object cannot clobber the live one", async () => {
    mock = new MockPlugin({ registryDir: tmp });
    await mock.start();
    client = new UnityClient({ config: cfg, backoffMs: [50, 100, 200], heartbeatMs: 0 });

    await client.call("sys.echo", { warm: 1 });
    const connA = client.currentConnectionForTest;
    expect(connA).not.toBeNull();

    await mock.simulateReload({ resumeMs: 150 });
    await waitFor(() => client!.getState() !== "ready");
    await waitFor(() => client!.getState() === "ready", 8000);

    const connB = client.currentConnectionForTest;
    expect(connB).not.toBeNull();
    expect(connB).not.toBe(connA);

    // Stale-destroy the old connection object again (double close). The
    // identity guard must keep the client ready on conn B.
    connA?.destroy();
    await sleep(100);
    expect(client.getState()).toBe("ready");
    const out = (await client.call("sys.echo", { alive: true })) as Record<string, unknown>;
    expect(out).toEqual({ alive: true });
  });

  it("rejects held calls with RECONNECT_TIMEOUT when the grace window exhausts", async () => {
    mock = new MockPlugin({ registryDir: tmp });
    await mock.start();
    client = new UnityClient({
      config: cfg,
      backoffMs: [50, 100],
      graceReloadMs: 500,
      heartbeatMs: 0,
    });

    await client.call("sys.echo", { warm: 1 });

    // Reload that never comes back: stop the mock entirely after the bye.
    // Keep the registry file so the client keeps treating the project as
    // present (pid alive) and stays in the reconnect grace path.
    await mock.simulateReload({ resumeMs: 60_000 });
    await waitFor(() => client!.getState() !== "ready");

    const err = await client.call("sys.echo", { held: true }, { timeoutMs: 10_000 }).then(
      () => null,
      (e: unknown) => e,
    );
    expect(err).toBeInstanceOf(UnityMcpError);
    expect((err as UnityMcpError).code).toBe("RECONNECT_TIMEOUT");
    expect(client.getState()).toBe("failed");
  });

  it("a held call that cannot be transmitted answers at once instead of sitting out its deadline", async () => {
    mock = new MockPlugin({ registryDir: tmp });
    await mock.start();
    client = new UnityClient({ config: cfg, backoffMs: [50, 100], heartbeatMs: 0 });
    await client.call("sys.echo", { warm: 1 });
    await mock.simulateReload({ resumeMs: 200, resumeHintMs: 100 });
    await waitFor(() => client!.getState() !== "ready");

    // The new socket races shut between the handshake and the queue flush.
    const realSend = Connection.prototype.send;
    const send = vi.spyOn(Connection.prototype, "send").mockImplementation(function (
      this: Connection,
      env: Envelope,
    ): boolean {
      if (env.type === "req") return false;
      return realSend.call(this, env);
    });
    try {
      const started = Date.now();
      const err = await client.call("sys.echo", { held: true }, { timeoutMs: 20_000 }).then(
        () => null,
        (e: unknown) => e,
      );
      expect((err as UnityMcpError).code).toBe("UNITY_UNREACHABLE");
      expect((err as UnityMcpError).obj.retryable).toBe(true);
      expect(Date.now() - started).toBeLessThan(5000);
    } finally {
      send.mockRestore();
    }
  });

  it("treats an unknown bye reason (plugin operator stop) as terminal, not a 30 s grace", async () => {
    mock = new MockPlugin({ registryDir: tmp });
    await mock.start();
    client = new UnityClient({ config: cfg, backoffMs: [50], heartbeatMs: 0 });
    await client.call("sys.echo", { warm: 1 });
    // 2.6.x plugins send this reason from Tools > Disable; the registry
    // entry (still pointing at a live pid) is left behind here on purpose.
    await mock.sayByeAndClose("disabled_by_operator");
    await waitFor(() => client!.getState() === "failed", 2000);
    const started = Date.now();
    const err = await client.call("sys.echo", {}, { timeoutMs: 30_000 }).then(
      () => null,
      (e: unknown) => e,
    );
    expect((err as UnityMcpError).code).toBe("UNITY_UNREACHABLE");
    expect(Date.now() - started).toBeLessThan(2000);
  });

  it("a timeout longer than a timer can hold does not end a held call at once", async () => {
    mock = new MockPlugin({ registryDir: tmp });
    await mock.start();
    client = new UnityClient({ config: cfg, backoffMs: [50], heartbeatMs: 0 });
    // Held until the first connection is up.
    const result = await client.call("sys.echo", { held: 1 }, { timeoutMs: 2 ** 31 });
    expect(result).toEqual({ held: 1 });
  });

  it("the first call waits for an editor that is reloading when it comes", async () => {
    mock = new MockPlugin({ registryDir: tmp });
    await mock.start();
    await mock.simulateReload({ resumeMs: 500 }); // the entry stays, nobody listens
    client = new UnityClient({ config: cfg, backoffMs: [50, 100], heartbeatMs: 0 });
    expect(await client.call("sys.echo", { first: 1 }, { timeoutMs: 10_000 })).toEqual({ first: 1 });
    expect(client.getState()).toBe("ready");
  });

  it("the first call waits for an editor that takes the connection but does not get to answer yet", async () => {
    mock = new MockPlugin({ registryDir: tmp, silentHellos: 2 });
    await mock.start();
    client = new UnityClient({ config: cfg, backoffMs: [20], helloTimeoutMs: 150, heartbeatMs: 0 });
    expect(await client.call("sys.echo", { first: 1 }, { timeoutMs: 10_000 })).toEqual({ first: 1 });
    expect(mock.received.hellos).toHaveLength(3);
  });

  it("a held call that runs out of time says why, and that nothing of it ran", async () => {
    mock = new MockPlugin({ registryDir: tmp });
    await mock.start();
    await mock.simulateReload({ resumeMs: 60_000 });
    client = new UnityClient({ config: cfg, backoffMs: [50], heartbeatMs: 0 });
    const err = (await client.call("sys.echo", {}, { timeoutMs: 400 }).catch((e: unknown) => e)) as UnityMcpError;
    expect(err).toMatchObject({ code: "TIMEOUT", retryable: true });
    expect(err.message).toMatch(/takes no connection.*ECONNREFUSED/);
    expect(err.obj.detail).toEqual({ started: false });
  });

  it("an editor that never listens gets one wait, then calls fail fast until it writes a new entry", async () => {
    mock = new MockPlugin({ registryDir: tmp });
    await mock.start();
    await mock.simulateReload({ resumeMs: 60_000 });
    client = new UnityClient({
      config: cfg,
      backoffMs: [50],
      graceReloadMs: 300,
      heartbeatMs: 0,
      rediscoverMs: 60_000,
    });
    const refused = (): Promise<UnityMcpError> =>
      client!.call("sys.echo", {}, { timeoutMs: 30_000 }).then(
        () => Promise.reject(new Error("it answered")),
        (e: unknown) => e as UnityMcpError,
      );
    const first = await refused();
    expect(first.code).toBe("RECONNECT_TIMEOUT");
    expect(first.message).toMatch(/ECONNREFUSED/);
    expect(first.obj.detail).toEqual({ started: false });
    expect(client.getState()).toBe("failed");

    const started = Date.now();
    expect((await refused()).code).toBe("UNITY_UNREACHABLE");
    expect(Date.now() - started).toBeLessThan(2500); // Windows takes 2 s to refuse
    expect(client.getState()).toBe("failed");

    mock.writeRegistry({ startedAt: "2026-01-01T00:00:00Z" }); // the editor was started again
    expect((await refused()).code).toBe("RECONNECT_TIMEOUT");
  });
});
