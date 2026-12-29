// "No editor found" must say what the editors that are open are missing. The process list
// and the windows are given here; the project folders and consent records are real files.
import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import { Client } from "@modelcontextprotocol/sdk/client/index.js";
import { InMemoryTransport } from "@modelcontextprotocol/sdk/inMemory.js";
import type { CallToolResult } from "@modelcontextprotocol/sdk/types.js";
import { createMcpServer } from "../src/mcp/server.js";
import { editorScan, unreachableEditors } from "../src/openEditors.js";
import { registryFileName } from "../src/protocol.js";
import { RecipeLibrary } from "../src/recipes.js";
import { ProjectPool } from "../src/unity/pool.js";
import {
  hasProjectOpen,
  linuxEditorProject,
  parseProcessList,
  pickUnityEditorPid,
  type NativeDialog,
  type OsProcessLine,
} from "../src/vcc.js";

const real = { ...editorScan };
const env = { ...process.env };
let root = "";
let lines: OsProcessLine[] | null = [];
let dialogs: NativeDialog[] | null = [];

beforeEach(() => {
  root = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-open-"));
  process.env.LOCALAPPDATA = path.join(root, "local");
  process.env.UNITY_MCP_REGISTRY_DIR = path.join(root, "registry");
  lines = [];
  dialogs = [];
  editorScan.processes = async () => lines;
  editorScan.dialogs = async () => dialogs;
});

afterEach(() => {
  Object.assign(editorScan, real);
  for (const name of ["LOCALAPPDATA", "UNITY_MCP_REGISTRY_DIR"]) {
    if (env[name] === undefined) delete process.env[name];
    else process.env[name] = env[name];
  }
  fs.rmSync(root, { recursive: true, force: true });
});

const put = (file: string, text: string): void => {
  fs.mkdirSync(path.dirname(file), { recursive: true });
  fs.writeFileSync(file, text);
};

/** A project folder with an editor open on it. */
function open(name: string, o: { via?: "vcc" | "upm"; enabled?: boolean; disabled?: boolean } = {}): string {
  const dir = path.join(root, name);
  fs.mkdirSync(path.join(dir, "ProjectSettings"), { recursive: true });
  if (o.via === "vcc") put(path.join(dir, "Packages", "com.tunasync.unity-mcp", "package.json"), "{}");
  const dependencies = o.via === "upm" ? { "com.tunasync.unity-mcp": "https://example.com/x.git" } : {};
  put(path.join(dir, "Packages", "manifest.json"), JSON.stringify({ dependencies }));
  if (o.enabled !== undefined) {
    put(path.join(root, "local", "UnityMCP", "consent", registryFileName(dir)), JSON.stringify({ enabled: o.enabled }));
  }
  if (o.disabled === true) put(path.join(dir, "UnityMCP.disabled"), "");
  lines?.push({ pid: 100 + lines.length, cmd: `"C:\\Unity\\Editor\\Unity.exe" -projectPath "${dir}" -useHub` });
  return dir;
}

const missing = async (connected?: number[]): Promise<string[]> =>
  ((await unreachableEditors(connected)) ?? []).map((e) => e.missing);

describe("unreachableEditors", () => {
  it("lists a possible editor even if its project could not be verified for quit", async () => {
    lines = parseProcessList("123 /opt/Unity/Editor/Unity -projectPath /work/Fox -useHub", "linux");
    expect(await unreachableEditors()).toMatchObject([{ pid: 123, project: "/work/Fox" }]);
  });

  it("says for each editor what keeps it from connecting", async () => {
    open("NoPackage");
    open("NotAsked", { via: "vcc" });
    open("NotNow", { via: "upm", enabled: false });
    open("Marker", { via: "vcc", enabled: true, disabled: true });
    open("私のアバター", { via: "vcc", enabled: true });
    const said = await missing();
    expect(said[0]).toMatch(/not installed.*Manage Project.*ALCOM.*Package Manager.*Add package from git URL/);
    expect(said[0]).toMatch(/file:.*Add package from disk.*package.json/);
    expect(said[1]).toMatch(/not enabled for this project yet: .*Enable For This Project/);
    expect(said[1]).toMatch(/menu is missing.*Console.*file:/);
    expect(said[2]).toMatch(/the user chose so.*Enable For This Project/);
    expect(said[3]).toMatch(/UnityMCP\.disabled.*Creator Console.*Enable/);
    expect(said[4]).toMatch(/still starting or compiling/);
    expect(JSON.stringify(said)).not.toContain("NoPackage"); // doctor prints these texts
  });

  it("also points to a stop in the window when consent is on and there is no marker", async () => {
    open("Stopped", { via: "vcc", enabled: true });
    expect((await missing())[0]).toMatch(/stopped in its window.*Creator Console.*Enable/);
  });

  it("tells a question from an import", async () => {
    open("Busy", { via: "vcc", enabled: true });
    dialogs = [{ title: "Importing", buttons: ["Cancel"], kind: "progress" }];
    expect(await missing()).toEqual([expect.stringMatching(/importing: try again/)]);
    dialogs = [{ title: "Enter Safe Mode?", buttons: ["Enter Safe Mode", "Ignore", "Quit"], kind: "human-only" }];
    expect(await unreachableEditors()).toEqual([
      expect.objectContaining({ missing: expect.stringMatching(/waits for the user.*connects by itself/), dialogs }),
    ]);
  });

  it("does not claim that there is no dialog when that could not be read", async () => {
    open("Quiet", { via: "vcc", enabled: true });
    dialogs = null;
    expect(await missing()).toEqual([expect.stringMatching(/Check the editor for a dialog.*Console for script errors/)]);
  });

  it("knows the plugin's own question, and puts another one before it", async () => {
    open("Asked", { via: "vcc" });
    dialogs = [{ title: "TunaSync Unity MCP", buttons: ["有効にする", "今はしない"], kind: "human-only" }];
    expect(await missing()).toEqual([expect.stringMatching(/^Unity asks right now.*"Enable" \(有効にする\)/)]);
    dialogs = [{ title: "Unity is running as administrator.", buttons: ["A", "B"], kind: "human-only" }];
    expect(await missing()).toEqual([expect.stringMatching(/^Unity shows a dialog.*After that: not enabled/)]);
  });

  it("leaves out connected editors, batch runs and import workers", async () => {
    const dir = open("A");
    lines?.push({ pid: 7, cmd: `Unity.exe -batchmode -projectPath "${dir}"` });
    lines?.push({ pid: 8, cmd: `Unity.exe -adb2 -batchMode -name AssetImportWorker0 -projectPath "${dir}"` });
    expect(await missing()).toHaveLength(1);
    expect(await missing([100])).toEqual([]);
    lines = null;
    expect(await unreachableEditors()).toBeNull();
  });
});

describe("the list of Unity processes", () => {
  it("a flattened ps path can prevent a second launch but never authorizes a signal", () => {
    for (const platform of ["linux", "darwin"] as const) {
      const parsed = parseProcessList("123 /opt/Unity/Editor/Unity -projectPath /work/Fox Copy -useHub", platform);
      expect(pickUnityEditorPid(parsed, "/work/Fox")).toBe(123);
      expect(hasProjectOpen(parsed, 123, "/work/Fox")).toBe(false);
    }
  });

  it("uses intact Linux arguments, including spaces, and excludes workers and unrelated programs", () => {
    const cmd = "/opt/Unity/Editor/Unity\0-projectPath\0/work/Fox Copy\0-useHub\0";
    const parsed = [{ pid: 123, cmd, posixProject: linuxEditorProject(cmd) }];
    expect(hasProjectOpen(parsed, 123, "/work/Fox Copy")).toBe(true);
    expect(hasProjectOpen(parsed, 123, "/work/fox copy")).toBe(false);
    expect(hasProjectOpen(parsed, 123, "/work/Fox")).toBe(false);
    for (const bad of [cmd + "-batchmode\0", cmd + "-projectPath\0/b\0", "node\0" + cmd, cmd.slice(0, -1)]) {
      expect(linuxEditorProject(bad)).toBeNull();
    }
  });

  it("finds a project whose folder has a Japanese name, and an editor that hides its command line", () => {
    const text = '\uFEFF4120\t"C:\\Unity\\Unity.exe" -projectPath "C:\\VRChat\\私のアバター"\r\n77\t\r\n\r\n';
    const parsed = parseProcessList(text, "win32");
    expect(pickUnityEditorPid(parsed, "C:/VRChat/私のアバター")).toBe(4120);
    expect(parsed.map((p) => p.pid)).toEqual([4120, 77]);
    expect(parseProcessList("  12 /usr/bin/node x\n  13 /opt/Unity/Unity -projectPath /p\n", "linux")).toEqual([
      { pid: 13, cmd: "/opt/Unity/Unity -projectPath /p", posixProject: null },
    ]);
  });

  it("tells the editor of a project from another one that has got its process id", () => {
    const a = path.join(root, "A");
    const at = (cmd: string): boolean => hasProjectOpen([{ pid: 5, cmd }], 5, a);
    expect(at(`Unity.exe -projectPath "${a}" -useHub`)).toBe(true);
    expect(at(`Unity.exe -batchmode -projectPath "${a}"`)).toBe(true);
    expect(at(`Unity.exe -projectPath "${path.join(root, "B")}"`)).toBe(false);
    expect(at(`Unity.exe -batchMode -name AssetImportWorker0 -projectPath "${path.join(root, "B")}"`)).toBe(false);
    // Not said, not readable, or only known to that process: it may be the one.
    for (const cmd of ["Unity.exe", "", "Unity.exe -projectPath ."]) expect(at(cmd)).toBe(true);
    expect(hasProjectOpen([{ pid: 6, cmd: "Unity.exe" }], 5, a)).toBe(false);
  });
});

describe("the tools", () => {
  it("unity_health_check lists the editors that are open, the others point to it", async () => {
    const dir = open("MyAvatar", { via: "vcc" });
    const cfg = { projectSelector: undefined, registryDir: path.join(root, "registry"), defaultTimeoutMs: 5000 };
    const pool = new ProjectPool(cfg);
    const server = createMcpServer({ pool, cfg, recipes: new RecipeLibrary(path.join(root, "none")) });
    const mcp = new Client({ name: "open-editors-test", version: "0.0.0" });
    const [a, b] = InMemoryTransport.createLinkedPair();
    await Promise.all([server.connect(b), mcp.connect(a)]);
    const text = async (name: string, args: Record<string, unknown> = {}): Promise<string> => {
      const c = ((await mcp.callTool({ name, arguments: args })) as CallToolResult).content[0];
      return c?.type === "text" ? c.text : "";
    };
    try {
      const body = JSON.parse(await text("unity_health_check")) as Record<string, unknown>;
      expect(body.status).toBe("no_unity");
      expect(body.openEditors).toEqual([
        { pid: 100, project: dir.replaceAll("\\", "/"), missing: expect.stringContaining("not enabled") as unknown },
      ]);
      const status = JSON.parse(await text("unity_editor", { action: "status" })) as Record<string, unknown>;
      expect(status).toEqual({ editors: [], openEditors: body.openEditors });
      const named = await text("unity_editor", { action: "status", project: "MyAvatar" });
      expect(named).toMatch(/INVALID_PARAMS.*full path/);
      expect(await text("scene_query", { query: "x" })).toMatch(/PROJECT_NOT_FOUND[^]*unity_health_check/);
      expect(body.detail).toMatch(/^no Unity Editor is connected\. Unity is open, but not connected/);
      const crashed = { schemaVersion: 1, port: 47700, projectPath: "C:/Test/OldRoom", projectName: "OldRoom", pid: 999_999_999 };
      put(path.join(cfg.registryDir, "0000000a.json"), JSON.stringify(crashed));
      expect(await text("unity_health_check")).toMatch(/had OldRoom open is not running any more[^]*Another Unity is open/);
      lines = [];
      expect(await text("unity_health_check")).toContain("No Unity editor is open on this PC");
      lines = null;
      expect(await text("unity_health_check")).toMatch(/no_unity[^]*could not be listed/);
      expect(await text("unity_editor", { action: "status" })).toContain("could not be listed");
    } finally {
      await mcp.close().catch(() => undefined);
      await server.close().catch(() => undefined);
      pool.disposeAll();
    }
  });
});
