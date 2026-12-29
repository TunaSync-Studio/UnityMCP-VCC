// VCC/VPM layer (v2.4.0): pure-file reads (no vrc-get), the action->argv
// mapping, and the vpm_manage tool end-to-end with an injected fake runner.
import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { Client } from "@modelcontextprotocol/sdk/client/index.js";
import { InMemoryTransport } from "@modelcontextprotocol/sdk/inMemory.js";
import type { CallToolResult } from "@modelcontextprotocol/sdk/types.js";
import type { Config } from "../src/config.js";
import { createMcpServer } from "../src/mcp/server.js";
import { setVpmRunner } from "../src/mcp/tools.js";
import { RecipeLibrary } from "../src/recipes.js";
import { ProjectPool } from "../src/unity/pool.js";
import {
  VRC_GET_INSTALL_HINT,
  VrcGetTimeoutError,
  closeProcessGracefully,
  createProject,
  defaultRunner,
  findVrcGet,
  listProjects,
  projectInfo,
  registerInVcc,
  resetVrcGetCache,
  resolveUnityExe,
  unityEnvironment,
  vpmActionSpec,
} from "../src/vcc.js";
import type { VrcGetResult } from "../src/vcc.js";

// Keep real file operations, with a writable namespace for simulating concurrent writes.
vi.mock("node:fs", async (load) => ({ ...await load<typeof import("node:fs")>() }));

function textOf(res: CallToolResult, i = 0): string {
  const c = res.content[i];
  if (!c || c.type !== "text") throw new Error("expected text content");
  return c.text;
}

function makeProject(root: string, name: string, unity = "2022.3.22f1"): string {
  const p = path.join(root, name);
  fs.mkdirSync(path.join(p, "ProjectSettings"), { recursive: true });
  fs.writeFileSync(
    path.join(p, "ProjectSettings", "ProjectVersion.txt"),
    `m_EditorVersion: ${unity}\n`,
  );
  fs.mkdirSync(path.join(p, "Packages"), { recursive: true });
  fs.writeFileSync(
    path.join(p, "Packages", "vpm-manifest.json"),
    JSON.stringify({
      dependencies: { "com.vrchat.avatars": { version: "3.10.3" } },
      locked: {
        "com.vrchat.avatars": { version: "3.10.3", dependencies: { "com.vrchat.base": "3.10.3" } },
        "com.vrchat.base": { version: "3.10.3" },
      },
    }),
  );
  return p;
}

/** What an installed editor looks like: Unity.exe and the data file that names its version. */
function makeEditor(root: string, folder: string, version: string): string {
  const exe = path.join(root, folder, "Editor", "Unity.exe");
  const resources = path.join(path.dirname(exe), "Data", "Resources");
  fs.mkdirSync(resources, { recursive: true });
  fs.writeFileSync(exe, "");
  fs.writeFileSync(path.join(resources, "unity_builtin_extra"), `${"\0".repeat(48)}${version}\0`);
  return exe;
}

describe("vcc file reads", () => {
  it("reads UTF-8 with a BOM from Windows editors without losing projects or packages", () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-vcc-bom-"));
    try {
      const project = makeProject(tmp, "アバター A");
      const settings = path.join(tmp, "settings.json");
      const manifest = path.join(project, "Packages", "vpm-manifest.json");
      fs.writeFileSync(settings, "\uFEFF" + JSON.stringify({ userProjects: [project] }));
      fs.writeFileSync(manifest, "\uFEFF" + fs.readFileSync(manifest, "utf8"));
      expect(listProjects(settings).projects[0]?.name).toBe("アバター A");
      expect(projectInfo(project).packages).toHaveLength(2);
      const next = path.join(tmp, "B");
      expect(registerInVcc(next, settings).registered).toBe(true);
      expect(registerInVcc(next, settings).registered).toBe(true);
      expect(listProjects(settings).projects).toHaveLength(2);
    } finally {
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("says why the project list could not be read instead of showing none", () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-vcc-broken-"));
    try {
      const settings = path.join(tmp, "settings.json");
      const read = (): string => {
        const out = listProjects(settings);
        expect(out.projects).toEqual([]);
        return out.warning ?? "";
      };
      expect(read()).toContain("UNITY_MCP_VCC_SETTINGS"); // no file
      fs.writeFileSync(settings, '{"userProjects": [');
      expect(read()).toContain("could not be parsed");
      fs.writeFileSync(settings, "{}");
      expect(read()).toContain("no userProjects");
      fs.writeFileSync(settings, '{"userProjects": []}');
      expect(read()).toBe("");
    } finally {
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("never writes a project list VCC did not have", () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-vcc-nolist-"));
    try {
      const settings = path.join(tmp, "settings.json");
      fs.writeFileSync(settings, "{}");
      expect(registerInVcc(path.join(tmp, "New"), settings).registered).toBe(false);
      expect(fs.readFileSync(settings, "utf8")).toBe("{}");
    } finally {
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("listProjects reads userProjects and flags missing dirs", () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-vcc-"));
    try {
      const real = makeProject(tmp, "RealProject");
      const settings = path.join(tmp, "settings.json");
      fs.writeFileSync(
        settings,
        JSON.stringify({ userProjects: [real, path.join(tmp, "GoneProject")] }),
      );
      const out = listProjects(settings);
      expect(out.projects).toHaveLength(2);
      const a = out.projects[0]!;
      const b = out.projects[1]!;
      expect(a.name).toBe("RealProject");
      expect(a.exists).toBe(true);
      expect(a.unityVersion).toBe("2022.3.22f1");
      expect(a.hasVpmManifest).toBe(true);
      expect(b.exists).toBe(false);
      expect(b.unityVersion).toBeNull();
    } finally {
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("projectInfo reads locked packages sorted and flags legacy folders", () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-vccinfo-"));
    try {
      const p = makeProject(tmp, "P");
      fs.mkdirSync(path.join(p, "Assets", "UnityMCPPlugin"), { recursive: true });
      const info = projectInfo(p);
      expect(info.packages.map((x) => x.name)).toEqual([
        "com.vrchat.avatars",
        "com.vrchat.base",
      ]);
      expect(info.packages[0]!.locked).toBe("3.10.3");
      expect(info.legacyAssetsFolders).toEqual(["UnityMCPPlugin"]);
    } finally {
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });
});

describe("closeProcessGracefully", () => {
  // taskkill only exists on Windows; quit used to be impossible elsewhere.
  it.skipIf(process.platform === "win32")("sends SIGTERM off Windows", async () => {
    const { spawn } = await import("node:child_process");
    const child = spawn(process.execPath, ["-e", "setInterval(() => {}, 1000)"], {
      stdio: "ignore",
    });
    const exited = new Promise<NodeJS.Signals | null>((r) => child.on("exit", (_c, sig) => r(sig)));
    try {
      const res = await closeProcessGracefully(child.pid ?? -1);
      expect(res.requested).toBe(true);
      expect(await exited).toBe("SIGTERM");
    } finally {
      if (child.exitCode === null && child.signalCode === null) child.kill("SIGKILL");
    }
  });
});

describe("findVrcGet", () => {
  it("includes a Windows command and the Scoop prerequisite when vrc-get is absent", () => {
    expect(VRC_GET_INSTALL_HINT).toContain("winget install anatawa12.vrc-get");
    expect(VRC_GET_INSTALL_HINT).toContain("xrtools bucket");
    expect(VRC_GET_INSTALL_HINT).toContain("https://github.com/vrc-get/vrc-get#installation");
  });

  it("finds vrc-get installed after a miss without a server restart", () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-vrcget-"));
    const savedPath = process.env.PATH;
    resetVrcGetCache();
    try {
      process.env.PATH = tmp;
      expect(findVrcGet()).toBeNull(); // the install hint says: install, then retry
      const exe = path.join(tmp, process.platform === "win32" ? "vrc-get.exe" : "vrc-get");
      fs.writeFileSync(exe, "");
      fs.chmodSync(exe, 0o755);
      expect(findVrcGet()).toBe(exe);
    } finally {
      process.env.PATH = savedPath;
      resetVrcGetCache();
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });
});

describe("vpmActionSpec", () => {
  it("maps actions to vrc-get argv", () => {
    expect(vpmActionSpec("repos", {}).args).toEqual(["repo", "list"]);
    expect(vpmActionSpec("add", { project: "P", package: "com.x", version: "1.2.3" })).toEqual({
      args: ["install", "-y", "--project", "P", "com.x", "1.2.3"],
      json: false,
      write: true,
    });
    expect(vpmActionSpec("outdated", { project: "P" }).json).toBe(true);
  });

  it("rejects flag-like values for every argv slot (L-2), incl. upgrade's package", () => {
    expect(() => vpmActionSpec("add", { project: "P", package: "--evil" })).toThrow(/may not start/);
    expect(() => vpmActionSpec("upgrade", { project: "P", package: "--project=C:/other" })).toThrow(
      /'package' may not start with '-'/,
    );
    expect(() => vpmActionSpec("upgrade", { project: "-P" })).toThrow(/'project' may not start/);
    expect(() => vpmActionSpec("upgrade", { project: "P", package: "" }), "not: upgrade everything").toThrow(
      /'package' is empty/,
    );
    expect(vpmActionSpec("upgrade", { project: "P", package: "com.x" }).args).toEqual([
      "upgrade",
      "--project",
      "P",
      "com.x",
      "-y",
    ]);
  });

  it("throws on missing params and unknown actions", () => {
    expect(() => vpmActionSpec("add", { project: "P" })).toThrow(/'package' is required/);
    expect(() => vpmActionSpec("outdated", {})).toThrow(/'project' is required/);
    expect(() => vpmActionSpec("nope", {})).toThrow(/unknown action/);
  });
});

describe("the editor for a project", () => {
  let tmp: string;
  let project: string;
  const saved = { vcc: process.env.UNITY_MCP_VCC_SETTINGS, programs: process.env.ProgramFiles };

  /** VCC's settings; no Hub install is visible. */
  function settings(content: Record<string, unknown>, bom = ""): void {
    const file = path.join(tmp, "settings.json");
    fs.writeFileSync(file, bom + JSON.stringify(content));
    process.env.UNITY_MCP_VCC_SETTINGS = file;
    process.env.ProgramFiles = tmp;
  }

  beforeEach(() => {
    tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-editor-"));
    project = makeProject(tmp, "P");
  });

  afterEach(() => {
    if (saved.vcc === undefined) delete process.env.UNITY_MCP_VCC_SETTINGS;
    else process.env.UNITY_MCP_VCC_SETTINGS = saved.vcc;
    if (saved.programs === undefined) delete process.env.ProgramFiles;
    else process.env.ProgramFiles = saved.programs;
    fs.rmSync(tmp, { recursive: true, force: true });
  });

  it("is one of the project's own version, wherever VCC lists it and whatever its folder is called", () => {
    const unity6 = makeEditor(tmp, "2022.3.22f1-new", "6000.0.67f1");
    const unity2022 = makeEditor(tmp, "unity-lts", "2022.3.22f1");
    settings({ unityEditors: [unity6], preferredUnityEditors: { "2022": unity2022 } });
    expect(resolveUnityExe(project)).toEqual({
      exe: unity2022,
      source: "vcc",
      projectVersion: "2022.3.22f1",
      editorVersion: "2022.3.22f1",
    });
  });

  it("finds the matching editor in settings that start with a BOM", () => {
    const exe = makeEditor(tmp, "エディター", "2022.3.22f1");
    settings({ unityEditors: [exe] }, "\uFEFF");
    expect(resolveUnityExe(project)).toMatchObject({ exe, source: "vcc" });
  });

  it("is not guessed when no such version is installed or the project's version is unknown", () => {
    settings({ unityEditors: [makeEditor(tmp, "u6", "6000.0.67f1")] });
    expect(resolveUnityExe(project)).toMatchObject({ exe: null, source: "none" });
    fs.rmSync(path.join(project, "ProjectSettings"), { recursive: true });
    expect(resolveUnityExe(project)).toMatchObject({ exe: null, projectVersion: null });
  });

  it("can be named, with both versions in the answer; without a data file the path tells", () => {
    settings({});
    const unity6 = makeEditor(tmp, "u6", "6000.0.67f1");
    expect(resolveUnityExe(project, unity6)).toEqual({
      exe: unity6,
      source: "editor_path",
      projectVersion: "2022.3.22f1",
      editorVersion: "6000.0.67f1",
    });
    const bare = path.join(tmp, "2022.3.22f1", "Unity.exe");
    fs.mkdirSync(path.dirname(bare));
    fs.writeFileSync(bare, "");
    expect(resolveUnityExe(project, bare).editorVersion).toBe("2022.3.22f1");
    expect(resolveUnityExe(project, path.join(tmp, "nope", "Unity.exe")).exe).toBeNull();
  });
});

describe("vpm_manage over MCP (injected runner)", () => {
  let cleanup: (() => Promise<void>) | null = null;

  afterEach(async () => {
    setVpmRunner(defaultRunner);
    if (cleanup) await cleanup();
    cleanup = null;
  });

  async function setup(): Promise<{
    callTool: (name: string, args: Record<string, unknown>) => Promise<CallToolResult>;
  }> {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-vpm-"));
    const cfg: Config = { projectSelector: undefined, registryDir: tmp, defaultTimeoutMs: 5000 };
    const pool = new ProjectPool(cfg);
    const recipes = new RecipeLibrary(path.join(tmp, "none"));
    const server = createMcpServer({ pool, cfg, recipes });
    const mcp = new Client({ name: "vcc-test", version: "0.0.0" });
    const [ct, st] = InMemoryTransport.createLinkedPair();
    await Promise.all([server.connect(st), mcp.connect(ct)]);
    cleanup = async () => {
      await mcp.close().catch(() => undefined);
      await server.close().catch(() => undefined);
      pool.disposeAll();
      fs.rmSync(tmp, { recursive: true, force: true });
    };
    return {
      callTool: async (name, args) =>
        (await mcp.callTool({ name, arguments: args }, undefined, {})) as CallToolResult,
    };
  }

  it("never drops a plural packages argument to run a wider operation", async () => {
    const h = await setup();
    const calls: string[][] = [];
    setVpmRunner(async (argv) => {
      calls.push(argv);
      return { code: 0, stdout: "", stderr: "" };
    });
    const project = "C:/Fox";
    const base = { project, clean_library: false };
    for (const action of ["upgrade", "resolve", "remove"]) {
      for (const packages of [["nadena.dev.ndmf"], []]) {
        const res = await h.callTool("vpm_manage", { ...base, action, packages });
        expect(res.isError).toBe(true);
        expect(textOf(res)).toMatch(/INVALID_PARAMS.*packages.*create/);
        if (action === "upgrade") expect(textOf(res)).toContain("'package'");
      }
    }
    expect(calls).toEqual([]);
    await h.callTool("vpm_manage", { ...base, action: "upgrade", package: "nadena.dev.ndmf" });
    await h.callTool("vpm_manage", { ...base, action: "upgrade" });
    expect(calls).toEqual([
      ["upgrade", "--project", project, "nadena.dev.ndmf", "-y"],
      ["upgrade", "--project", project, "-y"],
    ]);
  });

  it("runs an action through the runner and returns command + output", async () => {
    const h = await setup();
    const calls: string[][] = [];
    setVpmRunner(async (args): Promise<VrcGetResult> => {
      calls.push(args);
      return { code: 0, stdout: "https://vpm.example/index.json | Example Repo\n", stderr: "" };
    });
    const res = await h.callTool("vpm_manage", { action: "repos" });
    expect(res.isError ?? false).toBe(false);
    const body = JSON.parse(textOf(res)) as { command: string; exitCode: number; output: string };
    expect(body.command).toBe("vrc-get repo list");
    expect(body.exitCode).toBe(0);
    expect(body.output).toContain("Example Repo");
    expect(calls).toHaveLength(1);
  });

  it("parses JSON actions and surfaces non-zero exits as VRC_GET_FAILED with server identity", async () => {
    const h = await setup();
    setVpmRunner(async (args): Promise<VrcGetResult> =>
      args[0] === "outdated"
        ? { code: 0, stdout: '{"outdated":[]}', stderr: "" }
        : { code: 1, stdout: "", stderr: "no such package" },
    );
    const okRes = await h.callTool("vpm_manage", { action: "outdated", project: "P" });
    const okBody = JSON.parse(textOf(okRes)) as { result: { outdated: unknown[] } };
    expect(okBody.result.outdated).toEqual([]);

    const bad = await h.callTool("vpm_manage", {
      action: "add",
      project: "P",
      package: "com.nope",
    });
    expect(bad.isError).toBe(true);
    expect(textOf(bad)).toContain("VRC_GET_FAILED");
    const err = JSON.parse(textOf(bad, 1)) as {
      error: { code: string; detail: { stderr: string } };
      server: { version: string };
    };
    expect(err.error.code).toBe("VRC_GET_FAILED");
    expect(err.error.detail.stderr).toContain("no such package");
    expect(err.server.version).toBeDefined();
  });

  it("vcc_project info reads a BOM and preserves other facts when the package list is unknown", async () => {
    const root = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-info-"));
    try {
      const h = await setup();
      const project = makeProject(root, "P");
      fs.mkdirSync(path.join(project, "Assets", "VRCSDK"), { recursive: true });
      const manifest = path.join(project, "Packages", "vpm-manifest.json");
      const info = async () => {
        const res = await h.callTool("vcc_project", { action: "info", project_path: project });
        expect(res.isError, textOf(res)).toBeFalsy();
        const body = JSON.parse(textOf(res));
        expect(body).toMatchObject({
          name: "P", exists: true, unityVersion: "2022.3.22f1", legacyAssetsFolders: ["VRCSDK"],
        });
        return body;
      };
      fs.writeFileSync(manifest, "\uFEFF" + fs.readFileSync(manifest, "utf8"));
      const valid = await info();
      expect(valid.packages.map((p: { name: string }) => p.name)).toEqual(["com.vrchat.avatars", "com.vrchat.base"]);
      expect(valid.packagesWarning).toBeUndefined();
      for (const content of [
        '{"locked":{"com.a":{"version":"1"},"com.b":null,"com.c":{"version":"3"}}}',
        '[]', '{"locked":[]}', '{"locked":{"com.a":{"version":7}}}',
        '{"locked":{" ":{"version":"1"}}}', '{"locked":{"com.a":{"version":"  "}}}',
        '{"locked":{"com.a":{"dependencies":{"com.b":false}}}}',
        '{"locked":{"com.a":{"dependencies":{"com.b":" "}}}}',
      ]) {
        fs.writeFileSync(manifest, content);
        const body = await info();
        expect(body, content).toMatchObject({ hasVpmManifest: true, packages: [] });
        expect(body.packagesWarning).toMatch(/could not read.*invalid.*vpm-manifest\.json/i);
      }
      fs.writeFileSync(manifest, '{"locked":');
      expect(await info()).toMatchObject({ packages: [], packagesWarning: expect.stringMatching(/invalid JSON/i) });
      fs.writeFileSync(manifest, '{"dependencies":{}}');
      const unlocked = await info();
      expect(unlocked).toMatchObject({ hasVpmManifest: true, packages: [] });
      expect(unlocked.packagesWarning).toBeUndefined();
      fs.unlinkSync(manifest);
      const missing = await info();
      expect(missing).toMatchObject({ hasVpmManifest: false, packages: [] });
      expect(missing.packagesWarning).toBeUndefined();
      fs.mkdirSync(manifest);
      expect(await info()).toMatchObject({ packages: [], packagesWarning: expect.stringMatching(/folder|EISDIR/i) });
    } finally {
      fs.rmSync(root, { recursive: true, force: true });
    }
  });

  it("vcc_project info without project_path is INVALID_PARAMS", async () => {
    const h = await setup();
    const res = await h.callTool("vcc_project", { action: "info" });
    expect(res.isError).toBe(true);
    expect(textOf(res)).toContain("INVALID_PARAMS");
  });

  // F-22: vrc-get's benign "nothing to do" exit 1 is a success-equivalent.
  it.each([
    ["nothing to do\n", ""],
    ["warning: old index\r\nNOTHING TO DO\r\n\r\n", "checking packages"],
    ["nothing to do", "error: access denied"],
  ])("uses the last nonempty stderr line for a no-op (%s)", async (stderr, stdout) => {
    const h = await setup();
    setVpmRunner(async () => ({ code: 1, stdout, stderr }));
    const res = await h.callTool("vpm_manage", {
      action: "add",
      project: "P",
      package: "com.x",
    });
    expect(res.isError ?? false).toBe(false);
    const body = JSON.parse(textOf(res)) as { noop: boolean; exitCode: number };
    expect(body.noop).toBe(true);
    expect(body.exitCode).toBe(0);
  });

  it("does not hide package failures behind a path or mixed 'nothing to do' output", async () => {
    const h = await setup();
    const error = "error: cannot write C:/Nothing To Do/Packages/vpm-manifest.json: access denied";
    for (const [code, stderr, stdout] of [
      [2, error, ""], [1, error, ""], [2, "nothing to do", ""],
      [1, "nothing to do\naccess denied", ""], [1, "error: nothing to do", ""],
      [1, " nothing to do", ""], [1, "nothing to do ", ""], [1, "", "nothing to do"],
    ] as const) {
      setVpmRunner(async () => ({ code, stderr, stdout }));
      const res = await h.callTool("vpm_manage", { action: "resolve", project: "C:/Nothing To Do" });
      expect(res.isError).toBe(true);
      expect(JSON.parse(textOf(res, 1)).error.detail).toMatchObject({
        exitCode: code, output: stdout, ...(stderr ? { stderr } : {}),
      });
    }
  });

  it("keeps a failed resolve in the creation steps alongside a real no-op", async () => {
    const root = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-steps-"));
    const before = process.env.UNITY_MCP_VCC_TEMPLATES;
    try {
      makeProject(root, "Avatar");
      process.env.UNITY_MCP_VCC_TEMPLATES = root;
      const h = await setup();
      const error = "access denied: C:/Nothing To Do/Packages";
      setVpmRunner(async (argv) => argv[0] === "resolve"
        ? { code: 1, stdout: "", stderr: error }
        : { code: 1, stdout: "checking", stderr: "warning: old index\nNothing to do\r\n" });
      const res = await h.callTool("vpm_manage", {
        action: "create", project: path.join(root, "Fox"), packages: ["com.x"], register: false,
      });
      expect(JSON.parse(textOf(res)).steps).toMatchObject([
        { step: "resolve", exitCode: 1, stderr: error }, { step: "add com.x", exitCode: 0, noop: true },
      ]);
    } finally {
      if (before === undefined) delete process.env.UNITY_MCP_VCC_TEMPLATES;
      else process.env.UNITY_MCP_VCC_TEMPLATES = before;
      fs.rmSync(root, { recursive: true, force: true });
    }
  });

  // F-23: a timeout kill answers VRC_GET_FAILED with retryable:true, not a
  // generic HANDLER_EXCEPTION.
  it("maps runner timeouts to retryable VRC_GET_FAILED", async () => {
    const h = await setup();
    setVpmRunner(async () => {
      throw new VrcGetTimeoutError(1);
    });
    const res = await h.callTool("vpm_manage", { action: "resolve", project: "P" });
    expect(res.isError).toBe(true);
    const err = JSON.parse(textOf(res, 1)) as {
      error: { code: string; retryable: boolean; detail: { timeoutMs: number } };
      server: { version: string };
    };
    expect(err.error.code).toBe("VRC_GET_FAILED");
    expect(err.error.retryable).toBe(true);
    expect(err.error.detail.timeoutMs).toBe(1);
    expect(err.server.version).toBeDefined();
  });

  // F-24: unknown actions are validated in the handler (not the zod enum) so
  // the {error, server} block survives.
  it("unknown actions get INVALID_PARAMS with server identity", async () => {
    const h = await setup();
    setVpmRunner(async (): Promise<VrcGetResult> => ({ code: 0, stdout: "", stderr: "" }));
    const res = await h.callTool("vpm_manage", { action: "frobnicate" });
    expect(res.isError).toBe(true);
    const err = JSON.parse(textOf(res, 1)) as {
      error: { code: string };
      server: { version: string };
    };
    expect(err.error.code).toBe("INVALID_PARAMS");
    expect(err.server.version).toBeDefined();

    const res2 = await h.callTool("vcc_project", { action: "frobnicate" });
    expect(res2.isError).toBe(true);
    expect(textOf(res2)).toContain("unknown action");
  });

  // F-28: success-path stderr chatter is surfaced as warnings, not stderr.
  it("renames success stderr to warnings", async () => {
    const h = await setup();
    setVpmRunner(async (): Promise<VrcGetResult> => ({
      code: 0,
      stdout: "done",
      stderr: "w: some localized warning\n",
    }));
    const res = await h.callTool("vpm_manage", { action: "resolve", project: "P" });
    const body = JSON.parse(textOf(res)) as { warnings?: string; stderr?: string };
    expect(body.warnings).toContain("localized warning");
    expect(body.stderr).toBeUndefined();
  });

  it("does not put the SDK of another Unity version into a project", async () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-sdk-"));
    const versions = { "3.10.7": { unity: "2022.3" }, "3.11.0-beta.3": { unity: "6000.0" } };
    fs.mkdirSync(path.join(tmp, "Repos"));
    fs.writeFileSync(
      path.join(tmp, "Repos", "vrc-official.json"),
      JSON.stringify({ repo: { packages: { "com.vrchat.avatars": { versions } } } }),
    );
    process.env.UNITY_MCP_VCC_SETTINGS = path.join(tmp, "settings.json");
    try {
      const h = await setup();
      const argvLog: string[][] = [];
      setVpmRunner(async (argv): Promise<VrcGetResult> => {
        argvLog.push(argv);
        return { code: 1, stdout: "", stderr: "e: no matching package not found" };
      });
      const add = (project: string, version?: string): Promise<CallToolResult> =>
        h.callTool("vpm_manage", {
          action: "add",
          project,
          package: "com.vrchat.avatars",
          version,
        });
      const unity2022 = makeProject(tmp, "P2022");
      const unity6 = makeProject(tmp, "P6", "6000.0.67f1");

      expect(textOf(await add(unity2022, "3.11.0-beta.3"))).toContain("is the SDK for Unity 6000.0");
      expect(textOf(await add(unity6, "3.10.7"))).toContain("is the SDK for Unity 2022.3");
      expect(argvLog).toEqual([]);

      await add(unity6, "3.11.0-beta.3"); // fits
      await add(unity6, "9.9.9"); // not in the list: vrc-get decides
      expect(argvLog.map((a) => a.at(-1))).toEqual(["3.11.0-beta.3", "9.9.9"]);
      expect(textOf(await add(unity6), 1)).toContain("prerelease:true");
    } finally {
      delete process.env.UNITY_MCP_VCC_SETTINGS;
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("unity_editor launch refuses an editor of another version", async () => {
    const h = await setup();
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-launch-"));
    try {
      const res = await h.callTool("unity_editor", {
        action: "launch",
        project: makeProject(tmp, "P"),
        editor_path: makeEditor(tmp, "u6", "6000.0.67f1"),
      });
      expect(res.isError).toBe(true);
      expect(textOf(res)).toContain("allow_version_change");
    } finally {
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it.each(["same", "below", "junction"])("create refuses the template before making any folders (%s)", (where) => {
    const root = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-template-"));
    try {
      vi.stubEnv("UNITY_MCP_VCC_TEMPLATES", root);
      const template = makeProject(root, "Avatar");
      const parent = where === "junction" ? path.join(root, "alias") : template;
      if (where === "junction") fs.symlinkSync(template, parent, "junction");
      const dest = where === "same" ? parent : path.join(parent, "New", "Fox");
      const create = (p: string) => createProject({ name: "Avatar", unityVersion: null }, p);
      expect(() => create(dest)).toThrow(/outside.*template/i);
      expect(fs.existsSync(path.join(template, "New"))).toBe(false);
      expect(create(path.join(root, "Avatar Copy")).copiedFiles).toBe(2);
    } finally {
      vi.unstubAllEnvs();
      fs.rmSync(root, { recursive: true, force: true });
    }
  });

  it("create reports the partial folder and leaves it alone if copying stops halfway", async () => {
    const root = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-partial-"));
    try {
      vi.stubEnv("UNITY_MCP_VCC_TEMPLATES", root);
      makeProject(root, "Avatar");
      const h = await setup();
      const runner = vi.fn(async () => ({ code: 0, stdout: "", stderr: "" }));
      setVpmRunner(runner);
      const copy = fs.cpSync;
      vi.spyOn(fs, "cpSync").mockImplementationOnce(copy).mockImplementationOnce(() => { throw new Error("disk full"); });
      const project = path.join(root, "Fox");
      const res = await h.callTool("vpm_manage", { action: "create", project });
      expect(res.isError).toBe(true);
      expect(textOf(res)).toContain(project);
      expect(textOf(res)).toMatch(/partial/i);
      expect(textOf(res)).toContain("disk full");
      expect(fs.readdirSync(project)).toHaveLength(1);
      expect(runner).not.toHaveBeenCalled();
    } finally {
      vi.restoreAllMocks();
      vi.unstubAllEnvs();
      fs.rmSync(root, { recursive: true, force: true });
    }
  });

  it("reserves the destination even when a competing create wins after an existence check", () => {
    const root = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-race-"));
    try {
      vi.stubEnv("UNITY_MCP_VCC_TEMPLATES", root);
      makeProject(root, "Avatar");
      const dest = makeProject(root, "Fox", "other-template");
      // Simulate a stale negative check. Only an exclusive mkdir can reserve this directory.
      vi.spyOn(fs, "existsSync").mockReturnValueOnce(false);
      expect(() => createProject({ name: "Avatar", unityVersion: null }, dest)).toThrow(/already exists/);
      expect(fs.readFileSync(path.join(dest, "ProjectSettings/ProjectVersion.txt"), "utf8")).toContain("other-template");
    } finally {
      vi.restoreAllMocks();
      vi.unstubAllEnvs();
      fs.rmSync(root, { recursive: true, force: true });
    }
  });

  it("create copies a template, resolves, adds extras and registers in VCC", async () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-create-"));
    const templates = path.join(tmp, "VRCTemplates");
    fs.mkdirSync(path.join(templates, "Avatar", "ProjectSettings"), { recursive: true });
    fs.mkdirSync(path.join(templates, "Avatar", "Packages"), { recursive: true });
    fs.writeFileSync(
      path.join(templates, "Avatar", "ProjectSettings", "ProjectVersion.txt"),
      "m_EditorVersion: 2022.3.22f1\n",
    );
    fs.writeFileSync(
      path.join(templates, "Avatar", "Packages", "vpm-manifest.json"),
      JSON.stringify({ dependencies: { "com.vrchat.avatars": { version: "~3.10.x" } } }),
    );
    const settings = path.join(tmp, "settings.json");
    fs.writeFileSync(settings, JSON.stringify({ userProjects: [] }));
    process.env.UNITY_MCP_VCC_TEMPLATES = templates;
    process.env.UNITY_MCP_VCC_SETTINGS = settings;
    try {
      const h = await setup();
      const argvLog: string[][] = [];
      setVpmRunner(async (argv): Promise<VrcGetResult> => {
        argvLog.push(argv);
        return { code: 0, stdout: "", stderr: "" };
      });
      const dest = path.join(tmp, "NewAvatarProject");
      const res = await h.callTool("vpm_manage", {
        action: "create",
        project: dest,
        template: "avatar",
        packages: ["nadena.dev.modular-avatar", "nadena.dev.ndmf@1.15.4"],
        prerelease: true,
      });
      expect(res.isError ?? false).toBe(false);
      const body = JSON.parse(textOf(res)) as {
        template: string;
        unityVersion: string;
        copiedFiles: number;
        steps: Array<{ step: string; exitCode: number }>;
        vccRegistration: { registered: boolean };
      };
      expect(body.template).toBe("Avatar");
      expect(body.unityVersion).toBe("2022.3.22f1");
      expect(body.copiedFiles).toBe(2);
      expect(body.steps.map((s) => s.step)).toEqual([
        "resolve",
        "add nadena.dev.modular-avatar",
        "add nadena.dev.ndmf@1.15.4",
      ]);
      const install = ["install", "-y", "--prerelease", "--project", dest];
      expect(argvLog).toEqual([
        ["resolve", "--project", dest],
        [...install, "nadena.dev.modular-avatar"],
        [...install, "nadena.dev.ndmf", "1.15.4"],
      ]);
      expect(body.vccRegistration.registered).toBe(true);
      const written = JSON.parse(fs.readFileSync(settings, "utf8")) as { userProjects: string[] };
      expect(written.userProjects).toHaveLength(1);
      expect(fs.existsSync(settings + ".bak-unity-mcp")).toBe(true);
      expect(
        fs.existsSync(path.join(dest, "ProjectSettings", "ProjectVersion.txt")),
      ).toBe(true);

      // Never overwrites: same destination again is INVALID_PARAMS.
      const again = await h.callTool("vpm_manage", { action: "create", project: dest });
      expect(again.isError).toBe(true);
      expect(textOf(again)).toContain("already exists");
    } finally {
      delete process.env.UNITY_MCP_VCC_TEMPLATES;
      delete process.env.UNITY_MCP_VCC_SETTINGS;
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("create rejects flag-like project/packages before touching anything", async () => {
    const h = await setup();
    const argvLog: string[][] = [];
    setVpmRunner(async (argv): Promise<VrcGetResult> => {
      argvLog.push(argv);
      return { code: 0, stdout: "", stderr: "" };
    });
    const res = await h.callTool("vpm_manage", {
      action: "create",
      project: path.join(os.tmpdir(), "unitymcp-never-created"),
      packages: ["--prerelease"],
    });
    expect(res.isError).toBe(true);
    expect(textOf(res)).toContain("INVALID_PARAMS");
    expect(textOf(res)).toContain("packages[]");
    expect(argvLog).toEqual([]);
    expect(fs.existsSync(path.join(os.tmpdir(), "unitymcp-never-created"))).toBe(false);
  });

  it("create refuses a relative path: it would land where the AI client was started", async () => {
    const h = await setup();
    const res = await h.callTool("vpm_manage", { action: "create", project: "MyAvatar" });
    expect(textOf(res)).toContain("must be a full path");
    expect(fs.existsSync("MyAvatar")).toBe(false);
  });

  it.runIf(process.platform === "win32")("create refuses a path without its drive", async () => {
    const h = await setup();
    for (const project of ["\\MyAvatar", "/MyAvatar", "C:MyAvatar"]) {
      const res = await h.callTool("vpm_manage", { action: "create", project });
      expect(textOf(res), project).toContain("must be a full path");
    }
  });

  it("create makes a 2022.3 project unless another Unity version is asked for", async () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-create6-"));
    const templates = path.join(tmp, "VRCTemplates");
    makeProject(templates, "Avatar", "6000.0.67f1");
    makeProject(templates, "Avatar 2022");
    process.env.UNITY_MCP_VCC_TEMPLATES = templates;
    process.env.UNITY_MCP_VCC_SETTINGS = path.join(tmp, "settings.json");
    try {
      const h = await setup();
      setVpmRunner(async (): Promise<VrcGetResult> => ({ code: 0, stdout: "", stderr: "" }));
      const create = (name: string, args: Record<string, unknown>): Promise<CallToolResult> =>
        h.callTool("vpm_manage", {
          action: "create",
          project: path.join(tmp, name),
          register: false,
          ...args,
        });

      const refused = await create("A", {});
      expect(textOf(refused)).toContain("Avatar 2022 (Unity 2022.3.22f1)");
      expect(fs.existsSync(path.join(tmp, "A"))).toBe(false);

      const stable = JSON.parse(textOf(await create("B", { template: "avatar 2022" })));
      expect(stable).toMatchObject({ template: "Avatar 2022", unityVersion: "2022.3.22f1" });
      const unity6 = JSON.parse(textOf(await create("C", { unity: "6000.0" })));
      expect(unity6).toMatchObject({ template: "Avatar", unityVersion: "6000.0.67f1" });

      const listed = JSON.parse(textOf(await h.callTool("vcc_project", { action: "list" })));
      expect(listed.templates).toEqual([
        { name: "Avatar", unityVersion: "6000.0.67f1" },
        { name: "Avatar 2022", unityVersion: "2022.3.22f1" },
      ]);
    } finally {
      delete process.env.UNITY_MCP_VCC_TEMPLATES;
      delete process.env.UNITY_MCP_VCC_SETTINGS;
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("create with an unknown template lists the available ones", async () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-create2-"));
    fs.mkdirSync(path.join(tmp, "VRCTemplates", "World"), { recursive: true });
    process.env.UNITY_MCP_VCC_TEMPLATES = path.join(tmp, "VRCTemplates");
    try {
      const h = await setup();
      setVpmRunner(async (): Promise<VrcGetResult> => ({ code: 0, stdout: "", stderr: "" }));
      const res = await h.callTool("vpm_manage", {
        action: "create",
        project: path.join(tmp, "X"),
        template: "spaceship",
      });
      expect(res.isError).toBe(true);
      expect(textOf(res)).toContain("Available: World");
    } finally {
      delete process.env.UNITY_MCP_VCC_TEMPLATES;
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });
});

describe("unityEnvironment: a Unity that the server starts gets what Unity needs", () => {
  // What the MCP SDK hands on by default on Windows, and so do the apps built on it.
  const short = { APPDATA: "C:\\U\\Roaming", LOCALAPPDATA: "C:\\U\\Local", PATH: "C:\\Windows", SYSTEMDRIVE: "D:", SYSTEMROOT: "D:\\Win", TEMP: "C:\\T" };

  it("puts back the variables that an AI app has left out", () => {
    expect(unityEnvironment(short, "win32")).toEqual({
      ...short,
      ProgramData: "D:\\ProgramData",
      ALLUSERSPROFILE: "D:\\ProgramData",
      windir: "D:\\Win",
      ComSpec: "D:\\Win\\System32\\cmd.exe",
    });
    expect(unityEnvironment({}, "win32")).toMatchObject({ ProgramData: "C:\\ProgramData", windir: "C:\\Windows" });
  });

  it("changes nothing that is set, in whatever spelling", () => {
    const full = { ...short, PROGRAMDATA: "E:\\Data", AllUsersProfile: "E:\\Data", WINDIR: "D:\\Win", COMSPEC: "D:\\shell.exe" };
    expect(unityEnvironment(full, "win32")).toEqual(full);
  });

  it("leaves macOS and Linux alone", () => {
    expect(unityEnvironment({ HOME: "/home/a" }, "linux")).toEqual({ HOME: "/home/a" });
  });
});
