// Streaming mode: destructive/publishing tools are locked, everything else
// still works, and user paths / custom terms are masked in tool output.
// Self-contained harness (same shape as confirm.test.ts).
import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { afterEach, describe, expect, it, vi } from "vitest";
import { Client } from "@modelcontextprotocol/sdk/client/index.js";
import { InMemoryTransport } from "@modelcontextprotocol/sdk/inMemory.js";
import type { CallToolResult } from "@modelcontextprotocol/sdk/types.js";
import type { Config } from "../src/config.js";
import { createMcpServer } from "../src/mcp/server.js";
import { RecipeLibrary } from "../src/recipes.js";
import { ProjectPool } from "../src/unity/pool.js";
import { loadStreamMode, maskText, streamLockReason, streamLockedResult } from "../src/streamMode.js";
import { SERVER_VERSION } from "../src/version.js";
import { MockPlugin, MockPluginError, type MockPluginOptions } from "./mock-plugin.js";

// F-27: vcc_project enumerates every project on the machine - locked while
// streaming alongside the destructive tools.
describe("stream locks the VCC layer", () => {
  it("vcc_project and vpm_manage are refused when enabled", () => {
    const on = { enabled: true, masks: [] };
    expect(streamLockReason("vcc_project", {}, on)).toContain("locked");
    expect(streamLockReason("vpm_manage", {}, on)).toContain("locked");
    expect(streamLockReason("get_editor_state", {}, on)).toBeNull();
  });

  it("native_dialog is refused too: it presses a button in the editor", () => {
    const on = { enabled: true, masks: [] };
    expect(streamLockReason("native_dialog", {}, on)).toContain("locked");
  });
});

// F-17: the stream-mode refusal carries the same {error, server} JSON block
// as fail() responses.
describe("streamLockedResult server identity", () => {
  it("second content entry is {error:{code:STREAM_MODE_LOCKED}, server:{version,pid}}", () => {
    const res = streamLockedResult("tool 'vrc_upload' is locked while streaming mode is on");
    expect(res.isError).toBe(true);
    const first = res.content[0];
    if (first?.type !== "text") throw new Error("expected text content");
    expect(first.text).toContain("[STREAM_MODE_LOCKED]");
    const second = res.content[1];
    if (second?.type !== "text") throw new Error("expected JSON text content");
    const json = JSON.parse(second.text) as {
      error: { code: string };
      server: { version: string; pid: number };
    };
    expect(json.error.code).toBe("STREAM_MODE_LOCKED");
    expect(json.server.version).toBe(SERVER_VERSION);
    expect(json.server.pid).toBe(process.pid);
  });
});

interface Harness {
  mock: MockPlugin;
  mcp: Client;
  callTool: (name: string, args: Record<string, unknown>) => Promise<CallToolResult>;
  cleanup: () => Promise<void>;
}

async function setup(
  streamMasks: string[] = [],
  mockOpts?: Partial<MockPluginOptions>,
): Promise<Harness> {
  const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-stream-"));
  const mock = new MockPlugin({ registryDir: tmp, ...mockOpts });
  await mock.start();
  const cfg: Config = {
    projectSelector: undefined,
    registryDir: tmp,
    defaultTimeoutMs: 5000,
    stream: { enabled: true, masks: streamMasks },
  };
  const pool = new ProjectPool(cfg);
  const recipes = new RecipeLibrary(path.join(tmp, "no-recipes-here"));
  const server = createMcpServer({ pool, cfg, recipes });
  const mcp = new Client({ name: "stream-test", version: "0.0.0" });
  const [clientTransport, serverTransport] = InMemoryTransport.createLinkedPair();
  await Promise.all([server.connect(serverTransport), mcp.connect(clientTransport)]);
  return {
    mock,
    mcp,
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

function allText(res: CallToolResult): string {
  return res.content
    .filter((c): c is { type: "text"; text: string } => c.type === "text")
    .map((c) => c.text)
    .join("\n");
}

describe("stream mode locks", () => {
  let h: Harness | null = null;

  afterEach(async () => {
    if (h) await h.cleanup();
    h = null;
  });

  it("locks execute_editor_command and sends nothing to the plugin", async () => {
    h = await setup();
    const res = await h.callTool("execute_editor_command", { code: "return 1;" });
    expect(res.isError).toBe(true);
    expect(textOf(res)).toContain("STREAM_MODE_LOCKED");
    expect(h.mock.received.reqs.some((r) => r.method === "eval.run")).toBe(false);
  });

  it("locks vrc_upload entirely, even dry_run", async () => {
    h = await setup();
    const res = await h.callTool("vrc_upload", { target: "avatar", dry_run: true });
    expect(res.isError).toBe(true);
    expect(textOf(res)).toContain("STREAM_MODE_LOCKED");
    expect(h.mock.received.reqs.some((r) => r.method === "job.submit")).toBe(false);
  });

  it("locks ndmf_bake_run", async () => {
    h = await setup();
    const res = await h.callTool("ndmf_bake_run", { avatar: "A" });
    expect(res.isError).toBe(true);
    expect(textOf(res)).toContain("STREAM_MODE_LOCKED");
  });

  it("locks session_lease takeover but allows status", async () => {
    h = await setup();
    const takeover = await h.callTool("session_lease", { action: "takeover" });
    expect(takeover.isError).toBe(true);
    expect(textOf(takeover)).toContain("STREAM_MODE_LOCKED");

    const status = await h.callTool("session_lease", { action: "status" });
    expect(status.isError ?? false).toBe(false);
    expect(h.mock.received.reqs.some((r) => r.method === "lease.status")).toBe(true);
    expect(h.mock.received.reqs.some((r) => r.method === "lease.takeover")).toBe(false);
  });

  it("read tools still work", async () => {
    h = await setup();
    const res = await h.callTool("get_editor_state", { max_bytes: 1000 });
    expect(res.isError ?? false).toBe(false);
    expect(h.mock.received.reqs.some((r) => r.method === "state.get")).toBe(true);
  });
});

describe("stream mode masking", () => {
  let h: Harness | null = null;

  afterEach(async () => {
    if (h) await h.cleanup();
    h = null;
  });

  it("omits the registry and project on stderr at startup even without custom masks", async () => {
    const config = {
      registryDir: "C:/Users/山田 太郎/PrivateRegistry",
      projectSelector: "PrivateAvatar",
      stream: { enabled: true, masks: [] },
    };
    vi.doMock("../src/config.js", () => ({ config }));
    vi.doMock("../src/mcp/server.js", () => ({
      createMcpServer: () => ({ server: {} }), runStdio: async () => {}, SERVER_VERSION,
    }));
    // Keep the shutdown handlers off the test process.
    vi.stubGlobal("process", { ...process, argv: [], on: vi.fn(), stdin: { once: vi.fn() } });
    const stderr = vi.spyOn(console, "error").mockImplementation(() => {});
    try {
      await import("../src/index.js");
      expect(stderr).toHaveBeenCalledWith(expect.stringContaining("on stdio (streaming mode)"));
      expect(JSON.stringify(stderr.mock.calls)).not.toMatch(/山田|Private|registry:|project:/);
    } finally {
      stderr.mockRestore();
      vi.unstubAllGlobals();
      vi.doUnmock("../src/config.js");
      vi.doUnmock("../src/mcp/server.js");
    }
  });

  it("keeps the health verdict without listing closed, missing or ambiguous projects", async () => {
    h = await setup([], { projectPath: "C:/Private/A", projectName: "PrivateA" });
    const check = async (status: string, args = {}) => {
      const res = await h!.callTool("unity_health_check", { verbose: true, ...args });
      expect(JSON.parse(textOf(res))).toMatchObject({ status, server: { version: SERVER_VERSION, pid: process.pid } });
      expect(allText(res)).not.toMatch(/Private|registry|openEditors|candidates/);
    };
    await check("not_found", { project: "C:/Private/Missing" });
    const entry = h.mock.writeRegistry();
    const other = path.join(path.dirname(entry), "other.json");
    fs.writeFileSync(other, JSON.stringify({
      ...JSON.parse(fs.readFileSync(entry, "utf8")), projectPath: "C:/Private/B", projectName: "PrivateB",
    }));
    await check("ambiguous");
    await check("ok", { project: "C:/Private/A" });
    h.mock.writeRegistry({ pid: 999_999_999 });
    fs.unlinkSync(other);
    await check("no_unity");
  });

  it.each(["TIMEOUT", "HANDLER_EXCEPTION"] as const)("keeps raw %s errors out of streaming health", async (code) => {
    h = await setup([], {
      projectName: "PrivateProject",
      projectPath: "C:/Private/Project",
      handlers: {
        "sys.status": () => { throw new MockPluginError(code, "Private failure", false, { path: "C:/Private" }); },
      },
    });
    const res = await h.callTool("unity_health_check", { verbose: true });
    const body = JSON.parse(textOf(res, res.isError ? 1 : 0));
    expect(body).toMatchObject({ error: { code }, server: { version: SERVER_VERSION, pid: process.pid } });
    if (code === "TIMEOUT") expect(body.status).toBe("unresponsive");
    else expect(res.isError).toBe(true);
    expect(allText(res)).not.toMatch(/Private|registry|openEditors|candidates/);
  });

  it("masks user directory segments echoed back in results", async () => {
    h = await setup();
    const res = await h.callTool("scene_query", {
      query: "C:\\Users\\testuser\\Projects\\secret.png",
    });
    const text = allText(res);
    expect(text).not.toContain("testuser");
    expect(text).toContain("****");
  });

  it("masks custom terms from the mask list", async () => {
    h = await setup(["SecretProj"]);
    const res = await h.callTool("scene_query", { query: "SecretProj demo object" });
    const text = allText(res);
    expect(text).not.toContain("SecretProj");
    expect(text).toContain("****");
  });

  it("masks recipe resource reads too (they bypass the tool wrapper)", async () => {
    // The unavailable-library message lists the absolute paths it probed.
    h = await setup(["no-recipes-here"]);
    const err = await h.mcp.readResource({ uri: "recipe://x/y" }).then(
      () => null,
      (e: unknown) => e as Error,
    );
    expect(err).not.toBeNull();
    expect(String(err?.message)).toContain("not built yet");
    expect(String(err?.message)).not.toContain("no-recipes-here");
  });
});

describe("maskText unit behavior", () => {
  const state = { enabled: true, masks: [] as string[] };

  it("masks back-slash, forward-slash and JSON-escaped user paths", () => {
    expect(maskText("C:\\Users\\exampleuser\\x.txt", state)).toBe("C:\\Users\\****\\x.txt");
    expect(maskText("C:/Users/exampleuser/x.txt", state)).toBe("C:/Users/****/x.txt");
    // JSON.stringify form: doubled backslashes
    expect(maskText("C:\\\\Users\\\\exampleuser\\\\x.txt", state)).toBe(
      "C:\\\\Users\\\\****\\\\x.txt",
    );
  });

  it("masks whole user names with spaces, any case, and POSIX home dirs", () => {
    expect(maskText("C:\\Users\\John Smith\\Documents\\a.txt", state)).toBe(
      "C:\\Users\\****\\Documents\\a.txt",
    );
    expect(maskText("C:\\Users\\田中\u3000太郎\\Unity", state)).toBe("C:\\Users\\****\\Unity");
    expect(maskText("c:/users/alice/x", state)).toBe("c:/users/****/x");
    expect(maskText("save to C:/Users/alice, then retry", state)).toBe(
      "save to C:/Users/****, then retry",
    );
    expect(maskText("/Users/alice/Library and /home/bob/proj", state)).toBe(
      "/Users/****/Library and /home/****/proj",
    );
    expect(maskText("\\\\nas\\Users\\John Smith\\x and //pc/C$/Users/alice/y", state)).toBe(
      "\\\\nas\\Users\\****\\x and //pc/C$/Users/****/y",
    );
    expect(maskText("\\\\\\\\nas\\\\Users\\\\alice\\\\x", state), "JSON form").toBe(
      "\\\\\\\\nas\\\\Users\\\\****\\\\x",
    );
    for (const url of ["https://example.com/users/alice", "https://example.com/a/homes/alice"]) {
      expect(maskText(url, state)).toBe(url);
    }
    // Not a home dir: URL path segments are left alone.
    expect(maskText("https://example.com/home/page", state)).toBe("https://example.com/home/page");
  });

  it.each([
    ["/Users/John Smith/Avatar", "/Users/****/Avatar"],
    ["/Users/O'Neil/project", "/Users/****/project"],
    ["/home/田中　太郎/Unity", "/home/****/Unity"],
    ["/Volumes/homes-1/Mary O'Neil/x", "/Volumes/homes-1/****/x"],
    ["/Users/John Smith", "/Users/****"],
    ["/Users/John Smith, then retry", "/Users/****, then retry"],
    ["/home/O'Neil: permission denied", "/home/****: permission denied"],
    ["[/home/田中　太郎]", "[/home/****]"],
    ["/Users/John Smith and /home/O'Neil/x", "/Users/**** and /home/****/x"],
    ["/home/alice and /Users/O'Neil/x", "/home/**** and /Users/****/x"],
    ["/Users/alice, then retry", "/Users/****, then retry"],
    ["/home/Ai:/usr/bin", "/home/****:/usr/bin"],
    ["/home/alice:/home/bob", "/home/****:/home/****"],
    ["/Users/alice, see Assets/Hat.prefab", "/Users/****, see Assets/Hat.prefab"],
    ["/Volumes/Work Disk/Users/田中 太郎/P", "/Volumes/Work Disk/Users/****/P"],
  ])("masks the full POSIX home name in %s", (input, masked) => {
    expect(maskText(input, state)).toBe(masked);
    expect(maskText(JSON.stringify({ path: input }), state)).toBe(JSON.stringify({ path: masked }));
  });

  it("masks user names on a NAS, below other folders and after a line break", () => {
    for (const [path, masked] of [
      ["\\\\nas\\homes\\John Smith\\x", "\\\\nas\\homes\\****\\x"],
      ["//nas/homes/alice/Unity", "//nas/homes/****/Unity"],
      ["Z:\\homes\\alice\\x", "Z:\\homes\\****\\x"],
      ["\\\\pc\\D\\Users\\alice\\x", "\\\\pc\\D\\Users\\****\\x"],
      ["\\\\pc\\backup\\old pc\\Users\\alice\\x", "\\\\pc\\backup\\old pc\\Users\\****\\x"],
      ["D:\\Backup\\Users\\alice\\x", "D:\\Backup\\Users\\****\\x"],
      ["C:\\Users\\alice\\old\\Users\\bob\\x", "C:\\Users\\****\\old\\Users\\****\\x"],
      ["/Volumes/homes/alice/x", "/Volumes/homes/****/x"],
      ["/Volumes/homes-1/alice/x", "/Volumes/homes-1/****/x"],
      ["/Volumes/Backup/Users/alice/x", "/Volumes/Backup/Users/****/x"],
      ["/System/Volumes/Data/Users/alice/x", "/System/Volumes/Data/Users/****/x"],
      ["/mnt/c/Users/John Smith/x", "/mnt/c/Users/****/x"],
      ["/mnt/homes/alice/x", "/mnt/homes/****/x"],
      ["/var/services/homes/alice/x", "/var/services/homes/****/x"],
      ["/var/home/alice/x", "/var/home/****/x"],
      ["/Users/alice", "/Users/****"],
      ["C:\\Users\\alice", "C:\\Users\\****"],
      ["file://nas/homes/alice/x", "file://nas/homes/****/x"],
    ] as const) {
      expect(maskText(path, state)).toBe(masked);
      // In a tool answer it is JSON: a quote and a line break are two characters there.
      const json = (p: string): string => JSON.stringify(`"${p}" moved to\n${p}`);
      expect(maskText(json(path), state)).toBe(json(masked));
    }
    for (const path of [
      "C:\\Projects\\Avatar\\Assets\\a.png",
      "//nas/share/Avatar/b.png",
      "Assets\\Homes\\Kitchen.cs",
      "Assets\\\\Homes\\\\Kitchen.cs", // in JSON
      "Assets/Media/Users/x.cs",
    ]) {
      expect(maskText(path, state)).toBe(path);
    }
  });

  it("masks the names of all paths that stand in one line", () => {
    for (const [text, masked] of [
      ["C:\\Users\\alice C:\\Users\\bob", "C:\\Users\\**** C:\\Users\\****"],
      ["C:/Users/alice/a b D:/Backup/Users/bob/x", "C:/Users/****/a b D:/Backup/Users/****/x"],
      ["C:\\x to D:\\old\\Users\\John Smith E:\\homes\\bob", "C:\\x to D:\\old\\Users\\**** E:\\homes\\****"],
    ] as const) {
      expect(maskText(text, state)).toBe(masked);
      expect(maskText(JSON.stringify(text), state)).toBe(JSON.stringify(masked));
    }
  });

  it("never touches bare words (TOKEN survives the default rules)", () => {
    expect(maskText("AUTH_TOKEN=abc TOK alone", state)).toBe("AUTH_TOKEN=abc TOK alone");
  });

  it("custom masks are literal replacements (incl. JSON-escaped variants)", () => {
    const s = { enabled: true, masks: ["C:\\Projects\\SecretProject"] };
    expect(maskText("path C:\\Projects\\SecretProject end", s)).toBe("path **** end");
    expect(maskText("json C:\\\\Projects\\\\SecretProject end", s)).toBe("json **** end");
  });

  it("masks a whole private path even where automatic and custom masks overlap", () => {
    for (const sep of ["/", "\\"]) {
      const home = ["C:", "Users", "John Smith"].join(sep);
      const project = home + sep + "PrivateAvatar";
      const s = { enabled: true, masks: ["John", home, project] };
      const path = project + sep + "Outfits";
      expect(maskText(path, s)).toBe("****" + sep + "Outfits");
      expect(maskText(JSON.stringify(path), s)).toBe(JSON.stringify("****" + sep + "Outfits"));
      // Replacing "John" first would leave " Smith" on screen.
      expect(maskText(home, { ...s, masks: ["John"] })).toBe("C:" + sep + "Users" + sep + "****");
    }
  });

  it("also matches a custom path copied from an already masked screen", () => {
    for (const sep of ["/", "\\"]) {
      const path = ["C:", "Users", "山田 太郎", "未公開", "Assets"].join(sep);
      const mask = ["C:", "Users", "****", "未公開"].join(sep);
      const s = { enabled: true, masks: [mask, "山田"] };
      expect(maskText(path, s)).toBe("****" + sep + "Assets");
      expect(maskText(JSON.stringify(path), s)).toBe(JSON.stringify("****" + sep + "Assets"));
    }
  });

  it("does nothing when disabled", () => {
    expect(maskText("C:\\Users\\exampleuser\\x", { enabled: false, masks: ["exampleuser"] })).toBe(
      "C:\\Users\\exampleuser\\x",
    );
  });
});

describe("loadStreamMode", () => {
  it("parses the env contract", () => {
    expect(loadStreamMode({}).enabled).toBe(false);
    expect(loadStreamMode({ UNITY_MCP_STREAM_MODE: "1" }).enabled).toBe(true);
    expect(loadStreamMode({ UNITY_MCP_STREAM_MODE: "true" }).enabled).toBe(true);
    expect(loadStreamMode({ UNITY_MCP_STREAM_MODE: "0" }).enabled).toBe(false);
    expect(
      loadStreamMode({ UNITY_MCP_STREAM_MODE: "1", UNITY_MCP_STREAM_MASK: "a; b ;;c" }).masks,
    ).toEqual(["a", "b", "c"]);
  });
});
