// BUSY_MODAL without a dialog that waits for somebody: Unity is importing,
// compiling or reloading scripts. The client asks again until Unity answers.

import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import type { Config } from "../src/config.js";
import { UnityMcpError } from "../src/errors.js";
import { UnityClient } from "../src/unity/client.js";
import { MockPlugin, MockPluginError } from "./mock-plugin.js";

const DECISION = { title: "Save scene?", buttons: ["Save", "Cancel"], kind: "human-only" };
const PROGRESS = { title: "Importing (busy for 00:12)", buttons: ["Cancel"], kind: "progress" };

function busy(detail: Record<string, unknown> | undefined): MockPluginError {
  return new MockPluginError("BUSY_MODAL", "editor main thread unresponsive for 4000 ms", true, detail);
}

describe("a busy Unity", () => {
  let tmp: string;
  let cfg: Config;
  let mock: MockPlugin;
  let client: UnityClient;

  beforeEach(() => {
    tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-busy-"));
    cfg = { projectSelector: undefined, registryDir: tmp, defaultTimeoutMs: 5000 };
  });

  afterEach(async () => {
    client.dispose();
    await mock.stop();
    fs.rmSync(tmp, { recursive: true, force: true });
  });

  /** scene.query answers BUSY_MODAL with these details one after the other, then ok. */
  async function start(answers: Array<Record<string, unknown> | undefined>, repeat = false): Promise<void> {
    let calls = 0;
    mock = new MockPlugin({
      registryDir: tmp,
      handlers: {
        "scene.query": () => {
          const detail = answers[repeat ? 0 : calls];
          calls += 1;
          if (repeat || calls <= answers.length) throw busy(detail);
          return { found: calls };
        },
      },
    });
    await mock.start();
    client = new UnityClient({ config: cfg, busyRetryMs: 30, heartbeatMs: 0 });
  }

  const asked = (): Array<{ id: string; timeoutMs?: number }> =>
    mock.received.reqs.filter((r) => r.method === "scene.query");

  const failure = async (call: Promise<unknown>): Promise<UnityMcpError> => {
    const err = await call.then(
      () => null,
      (e: unknown) => e,
    );
    expect(err).toBeInstanceOf(UnityMcpError);
    return err as UnityMcpError;
  };

  it("is waited for, also behind a progress bar", async () => {
    await start([
      { modalCount: 0, lastTickAgoMs: 4000 },
      { modalCount: 1, modal: PROGRESS, lastTickAgoMs: 5000 },
    ]);
    const said: string[] = [];
    const result = await client.call("scene.query", {}, {
      timeoutMs: 3000,
      onProgress: (p) => said.push(p.message ?? ""),
    });
    expect(result).toEqual({ found: 3 });
    expect(new Set(asked().map((r) => r.id)).size).toBe(3);
    expect(said).toEqual([
      "waiting: Unity is busy (no answer for 4 s)",
      "waiting: Unity is busy (no answer for 5 s)",
    ]);
    // Each request carries the time that is left.
    const left = asked().map((r) => r.timeoutMs ?? 0);
    expect(left[0]).toBeGreaterThan(2900);
    expect(left[2]).toBeLessThanOrEqual((left[0] ?? 0) - 50);
  });

  it("is reported at once when a dialog waits for somebody", async () => {
    await start([{ modalCount: 1, modal: DECISION }], true);
    const err = await failure(client.call("scene.query", {}, { timeoutMs: 3000 }));
    expect(err.code).toBe("BUSY_MODAL");
    expect(asked()).toHaveLength(1);
  });

  it("is reported at once when an old plugin does not say whether a dialog is open", async () => {
    await start([undefined], true);
    expect((await failure(client.call("scene.query", {}, { timeoutMs: 3000 }))).code).toBe("BUSY_MODAL");
    expect(asked()).toHaveLength(1);
  });

  it("ends as BUSY_MODAL, with time to spare, when it stays busy", async () => {
    await start([{ modalCount: 0 }], true);
    const begin = Date.now();
    const err = await failure(client.call("scene.query", {}, { timeoutMs: 600 }));
    expect(err.code).toBe("BUSY_MODAL");
    expect(asked().length).toBeGreaterThan(3);
    expect(Date.now() - begin).toBeLessThan(600);
  });

  it("is not asked again after a cancel", async () => {
    await start([{ modalCount: 0 }], true);
    const abort = new AbortController();
    const call = client.call("scene.query", {}, { timeoutMs: 3000, signal: abort.signal });
    setTimeout(() => abort.abort(), 100);
    expect((await failure(call)).code).toBe("CANCELLED");
    const pause = (ms: number): Promise<void> => new Promise((r) => setTimeout(r, ms));
    await pause(60); // the last question may still be on its way
    const before = asked().length;
    await pause(120);
    expect(asked()).toHaveLength(before);
  });
});
