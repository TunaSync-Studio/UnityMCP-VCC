// A real vrc_upload needs confirm:true AND the permission of a person: a press
// (the one-shot arm file) or, where they switched it on, their words with a
// ticket. Only the Unity plugin decides that and uses it up; the server hands
// both over and submits real uploads only to plugins that ask by themselves.
// The mock emulates each plugin generation. Self-contained harness (same shape
// as confirm.test.ts).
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
import { ProjectPool } from "../src/unity/pool.js";
import { SERVER_VERSION } from "../src/version.js";
import { MockPlugin, type MockPluginOptions } from "./mock-plugin.js";

interface Harness {
  mock: MockPlugin;
  /** The live options object the mock reads (mutate it to swap plugin builds). */
  pluginOpts: MockPluginOptions;
  pool: ProjectPool;
  armFile: string;
  callTool: (name: string, args: Record<string, unknown>) => Promise<CallToolResult>;
  cleanup: () => Promise<void>;
}

/** Wire feature a plugin advertises when it claims the arm itself. */
const ARM_CLAIM_FEATURE = "vrcUploadArmClaim";
/** ... and when it asks which avatar is meant and verifies the result (2.7.0+). */
const VERIFIED_FEATURE = "vrcUploadVerified";

/**
 * Plugin generations the server can meet:
 * - "claim": fixed plugin - advertises the feature and claims the arm.
 * - "readOnlyCheck": 2.6.7-2.6.8 - checks the arm read-only, no feature.
 * - "noCheck": <= 2.6.6 - no plugin-side arm gate at all, no feature.
 */
type PluginKind = "claim" | "readOnlyCheck" | "noCheck";

// Never equal to SERVER_VERSION, so "the message names the plugin version"
// cannot pass on the server version that the message also names.
const OLD_PLUGIN_VERSION: Record<Exclude<PluginKind, "claim">, string> = {
  readOnlyCheck: "2.6.7-mock",
  noCheck: "2.6.6-mock",
};

async function setup(
  kind: PluginKind = "claim",
  extra: Partial<MockPluginOptions> = {},
): Promise<Harness> {
  const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-arm-"));
  const armFile = path.join(tmp, "vrc-upload.arm");
  const pluginOpts: Partial<MockPluginOptions> =
    kind === "claim"
      ? { features: [ARM_CLAIM_FEATURE, VERIFIED_FEATURE], armGate: { file: armFile, mode: "claim" } }
      : kind === "readOnlyCheck"
        ? { pluginVersion: OLD_PLUGIN_VERSION.readOnlyCheck, armGate: { file: armFile, mode: "check" } }
        : { pluginVersion: OLD_PLUGIN_VERSION.noCheck };
  const liveOpts: MockPluginOptions = { registryDir: tmp, ...pluginOpts, ...extra };
  const mock = new MockPlugin(liveOpts);
  await mock.start();
  const cfg: Config = {
    projectSelector: undefined,
    registryDir: tmp,
    defaultTimeoutMs: 5000,
  };
  const pool = new ProjectPool(cfg);
  const recipes = new RecipeLibrary(path.join(tmp, "no-recipes-here"));
  const server = createMcpServer({ pool, cfg, recipes });
  const mcp = new Client({ name: "permission-test", version: "0.0.0" });
  const [clientTransport, serverTransport] = InMemoryTransport.createLinkedPair();
  await Promise.all([server.connect(serverTransport), mcp.connect(clientTransport)]);
  return {
    mock,
    pluginOpts: liveOpts,
    pool,
    armFile,
    callTool: async (name, args) =>
      (await mcp.callTool({ name, arguments: args }, undefined, {})) as CallToolResult,
    cleanup: async () => {
      await mcp.close().catch(() => undefined);
      await server.close().catch(() => undefined);
      pool.disposeAll();
      await mock.stop();
      fs.rmSync(tmp, { recursive: true, force: true });
    },
  };
}

function textOf(res: CallToolResult, i = 0): string {
  const c = res.content[i];
  if (!c || c.type !== "text") throw new Error("expected text content");
  return c.text;
}

function submitCount(mock: MockPlugin): number {
  return mock.received.reqs.filter((r) => r.method === "job.submit").length;
}

const REAL_UPLOAD = { target: "avatar", dry_run: false, confirm: true, timeout_ms: 2_000 };

describe("vrc_upload and the permission of a person", () => {
  let h: Harness | null = null;

  afterEach(async () => {
    if (h) await h.cleanup();
    h = null;
  });

  it("a confirmed real upload that nobody has permitted: the plugin's refusal comes back", async () => {
    h = await setup();
    const res = await h.callTool("vrc_upload", REAL_UPLOAD);
    expect(res.isError).toBe(true);
    expect(textOf(res)).toContain("[PERMISSION_REQUIRED]");
    expect(textOf(res)).toContain("arm file not found");
  });

  it("words and ticket reach the plugin, and a ticket is good for one upload", async () => {
    h = await setup();
    h.pluginOpts.armGate!.tickets = new Set(["1a2b3c4d"]);
    const wordless = await h.callTool("vrc_upload", { ...REAL_UPLOAD, ticket: "1a2b3c4d" });
    expect(textOf(wordless)).toContain("[PERMISSION_REQUIRED]");
    const chat = { ...REAL_UPLOAD, approval: "go, upload it", ticket: "1a2b3c4d" };
    const res = await h.callTool("vrc_upload", chat);
    expect(res.isError ?? false, textOf(res)).toBe(false);
    const submits = h.mock.received.reqs.filter((r) => r.method === "job.submit");
    const params = (submits[1]?.params as { params: Record<string, unknown> }).params;
    expect(params).toMatchObject({ confirm: true, approval: "go, upload it", ticket: "1a2b3c4d" });
    expect(textOf(await h.callTool("vrc_upload", chat))).toContain("[PERMISSION_REQUIRED]");
  });

  it("confirm gate still fires first, even when armed", async () => {
    h = await setup();
    fs.writeFileSync(h.armFile, "armed by test");
    const res = await h.callTool("vrc_upload", { target: "avatar", dry_run: false });
    expect(res.isError).toBe(true);
    expect(textOf(res)).toContain("CONFIRM_REQUIRED");
    // Arm file must NOT be consumed by a refused call.
    expect(fs.existsSync(h.armFile)).toBe(true);
  });

  it("armed + confirmed real upload completes; the plugin consumes the arm (one-shot)", async () => {
    h = await setup();
    fs.writeFileSync(h.armFile, "armed by test");
    const res = await h.callTool("vrc_upload", REAL_UPLOAD);
    // Regression (2.6.7-2.6.8): the server consumed the arm before submitting
    // the job, so the plugin-side gate refused every real upload.
    expect(res.isError ?? false, textOf(res)).toBe(false);
    expect((JSON.parse(textOf(res)) as { state: string }).state).toBe("completed");
    const submit = h.mock.received.reqs.find((r) => r.method === "job.submit");
    expect(submit).toBeDefined();
    const params = (submit?.params as { params: Record<string, unknown> }).params;
    expect(params.confirm).toBe(true);
    expect(params.dryRun).toBe(false);
    // Consumed by the plugin's claim, and no claim leftovers next to it.
    expect(fs.existsSync(h.armFile)).toBe(false);
    expect(
      fs.readdirSync(path.dirname(h.armFile)).filter((f) => f.startsWith("vrc-upload.arm")),
    ).toEqual([]);

    // Second attempt without another press.
    const again = await h.callTool("vrc_upload", REAL_UPLOAD);
    expect(again.isError).toBe(true);
    expect(textOf(again)).toContain("PERMISSION_REQUIRED");
  });

  it("two concurrent armed attempts: exactly one uploads (L-3)", async () => {
    h = await setup();
    fs.writeFileSync(h.armFile, "armed by test");
    const results = await Promise.all([
      h.callTool("vrc_upload", REAL_UPLOAD),
      h.callTool("vrc_upload", REAL_UPLOAD),
    ]);
    const uploaded = results.filter((r) => !(r.isError ?? false));
    const refused = results.filter((r) => r.isError === true);
    expect(uploaded).toHaveLength(1);
    expect(refused).toHaveLength(1);
    expect(textOf(refused[0]!)).toContain("PERMISSION_REQUIRED");
    expect(fs.existsSync(h.armFile)).toBe(false);
  });

  it("binds the feature check to the job.submit of a real upload (not of a dry run)", async () => {
    h = await setup();
    const { client } = h.pool.resolve(undefined);
    const submits: Array<{ dryRun: unknown; requireWelcome: unknown }> = [];
    const original = client.call.bind(client);
    (client as unknown as { call: typeof client.call }).call = (method, params, opts) => {
      if (method === "job.submit") {
        const inner = (params as { params: { dryRun: unknown } }).params;
        submits.push({ dryRun: inner.dryRun, requireWelcome: opts?.requireWelcome });
      }
      return original(method, params, opts);
    };
    await h.callTool("vrc_upload", { target: "avatar", dry_run: true, timeout_ms: 2_000 });
    fs.writeFileSync(h.armFile, "armed by test");
    const res = await h.callTool("vrc_upload", REAL_UPLOAD);
    expect(res.isError ?? false, textOf(res)).toBe(false);
    expect(submits).toHaveLength(2);
    expect(submits[0]!.dryRun).toBe(true);
    expect(submits[0]!.requireWelcome).toBeUndefined();
    expect(submits[1]!.dryRun).toBe(false);
    const predicate = submits[1]!.requireWelcome as (w: unknown) => boolean;
    expect(typeof predicate).toBe("function");
    expect(predicate(client.getWelcome())).toBe(true);
    expect(predicate({ ...client.getWelcome()!, features: [] })).toBe(false);
  });

  it("a domain reload into a plugin that claims the arm: the real upload still completes", async () => {
    h = await setup();
    await h.callTool("vrc_upload", { target: "avatar", dry_run: true, timeout_ms: 2_000 });
    await h.mock.simulateReload({ resumeMs: 200, resumeHintMs: 100 });
    fs.writeFileSync(h.armFile, "armed by test");
    const res = await h.callTool("vrc_upload", REAL_UPLOAD);
    expect(res.isError ?? false, textOf(res)).toBe(false);
    expect(fs.existsSync(h.armFile)).toBe(false);
  });

  it("a domain reload into a build without the claim (downgrade): refused, arm untouched", async () => {
    h = await setup();
    await h.callTool("vrc_upload", { target: "avatar", dry_run: true, timeout_ms: 2_000 });
    // The editor comes back from the reload running a 2.6.7-2.6.8 style plugin.
    h.pluginOpts.features = [];
    h.pluginOpts.pluginVersion = OLD_PLUGIN_VERSION.readOnlyCheck;
    h.pluginOpts.armGate = { file: h.armFile, mode: "check" };
    await h.mock.simulateReload({ resumeMs: 200, resumeHintMs: 100 });
    fs.writeFileSync(h.armFile, "armed by test");
    const res = await h.callTool("vrc_upload", REAL_UPLOAD);
    expect(res.isError).toBe(true);
    expect(textOf(res)).toContain("PLUGIN_UPDATE_REQUIRED");
    expect(textOf(res)).toContain(OLD_PLUGIN_VERSION.readOnlyCheck);
    expect(fs.existsSync(h.armFile)).toBe(true);
    expect(submitCount(h.mock)).toBe(1); // the dry run only
  });

  it.each([
    ["2.6.7-2.6.8, read-only plugin check", "readOnlyCheck"],
    ["<= 2.6.6, no plugin check", "noCheck"],
  ] as const)(
    "refuses a real upload to a plugin without the arm claim (%s): arm untouched, nothing submitted",
    async (_label, kind) => {
      h = await setup(kind);
      fs.writeFileSync(h.armFile, "armed by test");
      const res = await h.callTool("vrc_upload", REAL_UPLOAD);
      expect(res.isError).toBe(true);
      expect(textOf(res)).toContain("PLUGIN_UPDATE_REQUIRED");
      expect(textOf(res)).toContain(OLD_PLUGIN_VERSION[kind]);
      const json = JSON.parse(textOf(res, 1)) as {
        error: { code: string; retryable: boolean; detail: { pluginVersion: string | null } };
        server: { version: string };
      };
      expect(json.error.code).toBe("PLUGIN_UPDATE_REQUIRED");
      expect(json.error.retryable).toBe(false);
      expect(json.error.detail.pluginVersion).toBe(OLD_PLUGIN_VERSION[kind]);
      expect(json.server.version).toBe(SERVER_VERSION);
      expect(fs.existsSync(h.armFile)).toBe(true);
      expect(submitCount(h.mock)).toBe(0);
    },
  );

  it("a 2.6.9-2.6.10 plugin claims the arm but guesses the avatar: refused, arm untouched", async () => {
    h = await setup("claim", { features: [ARM_CLAIM_FEATURE], pluginVersion: "2.6.10-mock" });
    fs.writeFileSync(h.armFile, "armed by test");
    const res = await h.callTool("vrc_upload", REAL_UPLOAD);
    expect(res.isError).toBe(true);
    expect(textOf(res)).toContain("PLUGIN_UPDATE_REQUIRED");
    expect(textOf(res)).toContain(VERIFIED_FEATURE);
    expect(textOf(res)).toContain("2.6.10-mock");
    expect(fs.existsSync(h.armFile)).toBe(true);
    expect(submitCount(h.mock)).toBe(0);
  });

  it("ai_usage with a plugin that would ignore it: refused, arm untouched", async () => {
    h = await setup("claim");
    fs.writeFileSync(h.armFile, "armed by test");
    const res = await h.callTool("vrc_upload", { ...REAL_UPLOAD, target: "world", ai_usage: ["code"] });
    expect(res.isError).toBe(true);
    expect(textOf(res)).toContain("PLUGIN_UPDATE_REQUIRED");
    expect(textOf(res)).toContain("vrcWorldAiUsage");
    expect(fs.existsSync(h.armFile)).toBe(true);
    expect(submitCount(h.mock)).toBe(0);
  });

  it("dry_run needs neither confirm nor arm, and leaves an existing arm untouched", async () => {
    h = await setup();
    fs.writeFileSync(h.armFile, "armed by test");
    const res = await h.callTool("vrc_upload", { target: "avatar", dry_run: true, timeout_ms: 2_000 });
    expect(res.isError ?? false).toBe(false);
    expect(submitCount(h.mock)).toBe(1);
    expect(fs.existsSync(h.armFile)).toBe(true);
  });

  it("dry_run still works against a plugin without the arm claim", async () => {
    h = await setup("noCheck");
    const res = await h.callTool("vrc_upload", { target: "avatar", dry_run: true, timeout_ms: 2_000 });
    expect(res.isError ?? false).toBe(false);
    expect(submitCount(h.mock)).toBe(1);
  });

  // F-17: the hand-built early-return error carries the same server identity
  // block as fail() responses (sibling of error, never inside detail).
  it("CONFIRM_REQUIRED carries {error, server} JSON", async () => {
    h = await setup();
    const confirmRes = await h.callTool("vrc_upload", { target: "avatar", dry_run: false });
    expect(confirmRes.isError).toBe(true);
    const confirmJson = JSON.parse(textOf(confirmRes, 1)) as {
      error: { code: string };
      server: { version: string };
    };
    expect(confirmJson.error.code).toBe("CONFIRM_REQUIRED");
    expect(confirmJson.server.version).toBe(SERVER_VERSION);
  });
});
