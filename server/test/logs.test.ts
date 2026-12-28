// get_logs: one time-ordered list out of the plugin's buffer (logs.get) and the
// live log events. Live events alone miss what was logged before the
// connection; the plugin's buffer alone is emptied by every domain reload.

import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { afterEach, describe, expect, it } from "vitest";
import { Client } from "@modelcontextprotocol/sdk/client/index.js";
import { InMemoryTransport } from "@modelcontextprotocol/sdk/inMemory.js";
import type { CallToolResult } from "@modelcontextprotocol/sdk/types.js";
import type { Config } from "../src/config.js";
import { createMcpServer } from "../src/mcp/server.js";
import { RecipeLibrary } from "../src/recipes.js";
import { LogRing } from "../src/unity/logs.js";
import { ProjectPool } from "../src/unity/pool.js";
import { MockPlugin, RESPOND_METHOD_NOT_FOUND } from "./mock-plugin.js";

interface PluginEntry {
  id: number;
  ts: string;
  level: string;
  message: string;
  firstStackLine?: string;
}

/** LogCapture.Entry as the plugin serializes it; the second is the time. */
function logged(id: number, second: number, level: string, message: string): PluginEntry {
  return { id, ts: `2026-01-01T00:00:${String(second).padStart(2, "0")}.0000000Z`, level, message };
}

interface Harness {
  mock: MockPlugin;
  /** What the plugin has buffered; replace it like a domain reload does. */
  buffer: { entries: PluginEntry[] };
  get: (args?: Record<string, unknown>) => Promise<{
    project?: string;
    lastId: number;
    incomplete?: string;
    entries: Array<Record<string, unknown>>;
  }>;
  call: (name: string, args: Record<string, unknown>) => Promise<CallToolResult>;
  cleanup: () => Promise<void>;
}

async function setup(entries: PluginEntry[], hasLogsGet = true): Promise<Harness> {
  const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-logs-"));
  const buffer = { entries };
  const mock = new MockPlugin({
    registryDir: tmp,
    handlers: {
      "logs.get": (params) =>
        hasLogsGet
          ? { entries: buffer.entries.slice(-((params as { count?: number }).count ?? 50)) }
          : RESPOND_METHOD_NOT_FOUND,
      "logs.clear": () => {
        buffer.entries = [];
        return { cleared: true };
      },
    },
  });
  await mock.start();
  const cfg: Config = { projectSelector: undefined, registryDir: tmp, defaultTimeoutMs: 5000 };
  const pool = new ProjectPool(cfg);
  const server = createMcpServer({ pool, cfg, recipes: new RecipeLibrary(path.join(tmp, "none")) });
  const mcp = new Client({ name: "logs-test", version: "0.0.0" });
  const [ct, st] = InMemoryTransport.createLinkedPair();
  await Promise.all([server.connect(st), mcp.connect(ct)]);
  const call = async (name: string, args: Record<string, unknown>): Promise<CallToolResult> =>
    (await mcp.callTool({ name, arguments: args })) as CallToolResult;
  return {
    mock,
    buffer,
    call,
    get: async (args = {}) => {
      const c = (await call("get_logs", args)).content[0];
      if (!c || c.type !== "text") throw new Error("expected text");
      return JSON.parse(c.text);
    },
    cleanup: async () => {
      await mcp.close().catch(() => undefined);
      await server.close().catch(() => undefined);
      pool.disposeAll();
      await mock.stop();
      fs.rmSync(tmp, { recursive: true, force: true });
    },
  };
}

const settle = (): Promise<void> => new Promise((r) => setTimeout(r, 50));
const messages = (body: { entries: Array<Record<string, unknown>> }): unknown[] =>
  body.entries.map((e) => e.message);

describe("get_logs", () => {
  let h: Harness | null = null;
  afterEach(async () => {
    if (h) await h.cleanup();
    h = null;
  });

  it("level is the minimum severity: error includes exceptions and asserts", async () => {
    h = await setup([
      logged(1, 1, "info", "boot"),
      logged(2, 2, "warning", "careful"),
      logged(3, 3, "error", "broken"),
      logged(4, 4, "exception", "NullReferenceException"),
      logged(5, 5, "assert", "assert failed"),
    ]);
    const levels = async (level: string): Promise<unknown[]> =>
      (await h!.get({ level })).entries.map((e) => e.level);
    expect(await levels("error")).toEqual(["error", "exception", "assert"]);
    expect(await levels("warning")).toEqual(["warning", "error", "exception", "assert"]);
    expect(await levels("debug")).toHaveLength(5);
    // The plugin matches a level exactly, so it is never asked for one.
    const wire = h.mock.received.reqs.filter((r) => r.method === "logs.get");
    expect(wire.length).toBeGreaterThan(0);
    expect(wire.every((r) => (r.params as Record<string, unknown>).level === undefined)).toBe(true);
  });

  it("lists what was logged before the connection, also after a live event came in", async () => {
    h = await setup([logged(1, 1, "error", "before the server connected")]);
    await h.call("get_editor_state", {}); // connects
    await settle();
    h.mock.sendEvent("log", logged(2, 2, "info", "live"));
    await settle();
    const body = await h.get();
    expect(messages(body)).toEqual(["before the server connected", "live"]);
    expect(body.entries.map((e) => e.pluginId)).toEqual([1, 2]);
    expect(body.incomplete).toBeUndefined();
  });

  it("keeps messages across a domain reload and adds the ones logged before the reconnect", async () => {
    h = await setup([logged(1, 1, "info", "old domain")]);
    await h.get();
    h.buffer.entries = [logged(1, 10, "error", "new domain, nobody connected")];
    await h.mock.simulateReload({ resumeMs: 30 });
    await h.call("get_editor_state", {}); // waits for the reconnect
    h.mock.sendEvent("log", logged(2, 11, "info", "live again"));
    h.buffer.entries.push(logged(2, 11, "info", "live again"));
    await settle();
    // Same plugin id in both domains, and one message known from both ways.
    expect(messages(await h.get())).toEqual(["old domain", "new domain, nobody connected", "live again"]);
  });

  it("since_id returns only what is new to the caller", async () => {
    h = await setup([logged(1, 1, "info", "a")]);
    const { lastId } = await h.get();
    expect(messages(await h.get({ since_id: lastId }))).toEqual([]);
    h.buffer.entries.push(logged(2, 2, "info", "b"));
    expect(messages(await h.get({ since_id: lastId }))).toEqual(["b"]);
  });

  it("clear empties both sides", async () => {
    h = await setup([logged(1, 1, "info", "a")]);
    await h.get();
    await h.call("get_logs", { clear: true });
    expect(messages(await h.get())).toEqual([]);
  });

  it("answers from memory when Unity is gone, and says so", async () => {
    h = await setup([logged(1, 1, "error", "last words")]);
    await h.get();
    await h.mock.sayByeAndClose("quit");
    await settle();
    const body = await h.get();
    expect(messages(body)).toEqual(["last words"]);
    expect(body.incomplete).toContain("not connected");
  });

  it("keeps the last messages of an editor that is not registered any more", async () => {
    h = await setup([logged(1, 1, "error", "last words")]);
    await h.get({ project: h.mock.projectName });
    await h.mock.stop();
    await settle();
    for (const args of [{}, { project: h.mock.projectName }, { project: h.mock.projectPath }]) {
      const body = await h.get(args);
      expect(messages(body)).toEqual(["last words"]);
      expect(body.project).toBe(h.mock.projectPath);
      expect(body.incomplete).toMatch(/this editor is not connected: .*has crashed.*unity_health_check.*Editor\.log/);
    }
    for (const args of [{ project: "Other" }, { clear: true }]) {
      expect((await h.call("get_logs", args)).isError).toBe(true);
    }
  });

  it("stops a pattern that would never end", async () => {
    h = await setup([logged(1, 1, "info", "a".repeat(60) + "!")]);
    const res = await h.call("get_logs", { regex: "(a+)+$" });
    expect(res.isError).toBe(true);
    expect(JSON.stringify(res.content[0])).toMatch(/INVALID_PARAMS.*takes too long/);
    expect((await h.call("get_logs", { regex: "(" })).isError).toBe(true);
    expect(messages(await h.get({ regex: "A{60}!" }))).toHaveLength(1);
  });

  it("works with a plugin that has no logs.get", async () => {
    h = await setup([], false);
    await h.call("get_editor_state", {});
    h.mock.sendEvent("log", logged(1, 1, "info", "live"));
    await settle();
    expect(messages(await h.get())).toEqual(["live"]);
  });
});

describe("LogRing.merge", () => {
  it("keeps the newest messages when both together exceed the capacity", () => {
    const ring = new LogRing(3);
    ring.push(logged(4, 4, "info", "d"));
    ring.merge({ entries: [1, 2, 3, 4].map((n) => logged(n, n, "info", "abcd"[n - 1]!)) });
    expect(ring.query().map((e) => e.message)).toEqual(["b", "c", "d"]);
    // An entry that fell out is not taken for a known one later on.
    ring.clear();
    ring.merge({ entries: [logged(4, 4, "info", "d")] });
    expect(ring.query()).toHaveLength(1);
  });

  it("ignores an answer without entries", () => {
    const ring = new LogRing();
    for (const answer of [null, undefined, "x", {}, { entries: "x" }]) ring.merge(answer);
    expect(ring.size).toBe(0);
  });
});
