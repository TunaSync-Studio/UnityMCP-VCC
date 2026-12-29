// unity_editor launch and quit: a progress window is not a question, a question ends the
// wait at once, and both answers name it. The OS side is mocked, the clock is not real.
import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { Client } from "@modelcontextprotocol/sdk/client/index.js";
import { InMemoryTransport } from "@modelcontextprotocol/sdk/inMemory.js";
import type { CallToolResult } from "@modelcontextprotocol/sdk/types.js";
import type { Config } from "../src/config.js";
import type { NativeDialog } from "../src/vcc.js";

const editor = vi.hoisted(() => ({
  open: false,
  /** Open, but without Temp/UnityLockfile: at a question before the project is opened. */
  unlocked: false,
  registered: false,
  alive: true,
  /** The pid of an editor that Unity started itself, after 4242 has ended. */
  next: undefined as number | undefined,
  /** taskkill gets through. */
  reachable: true,
  /** The programs of this PC can be listed. */
  listed: true,
  verified: true,
  closes: 0,
  looks: 0,
  launches: 0,
  projectVersion: "2022.3.22f1" as string | null,
  editorVersion: "2022.3.22f1" as string | null,
  dialogs: (_look: number, _pid: number): NativeDialog[] | null => [],
}));

vi.mock("../src/vcc.js", async (importOriginal) => {
  const real = await importOriginal<typeof import("../src/vcc.js")>();
  return {
    ...real,
    resolveUnityExe: () => ({
      exe: "Unity.exe",
      source: "test",
      projectVersion: editor.projectVersion,
      editorVersion: editor.editorVersion,
    }),
    editorOpenOn: () =>
      editor.registered
        ? { open: true, source: "registry", pid: 4242 }
        : editor.open && !editor.unlocked
          ? { open: true, source: "lockfile" }
          : { open: false },
    registeredEditorOn: () => (editor.registered ? 4242 : undefined),
    launchUnity: () => {
      editor.launches += 1;
      editor.open = true;
      return { pid: 4242 };
    },
    findUnityPidByProject: async (project: string) => {
      if (!editor.listed) return null;
      if (!editor.open) return undefined;
      if (!editor.alive) return editor.next;
      const lines = real.parseProcessList(`4242 Unity -projectPath "${project}"`);
      return real.pickUnityEditorPid(lines, project);
    },
    isUnityPid: async () => (editor.listed ? editor.verified : null),
    closeProcessGracefully: async () => {
      editor.closes++;
      return { requested: editor.reachable, detail: "" };
    },
    killProcess: async () => {
      if (editor.reachable) editor.alive = false;
      return { requested: editor.reachable, detail: "" };
    },
    pidAlive: (pid: number) => (pid === 4242 ? editor.alive : pid === editor.next),
    describeNativeDialogs: async (pid: number) => editor.dialogs(++editor.looks, pid),
  };
});

const { createMcpServer } = await import("../src/mcp/server.js");
const { RecipeLibrary } = await import("../src/recipes.js");
const { ProjectPool } = await import("../src/unity/pool.js");
const { parseNativeDialogs } = await import("../src/vcc.js");

const CONSENT: NativeDialog = {
  title: "TunaSync Unity MCP",
  buttons: ["Enable", "Not now"],
  kind: "human-only",
};
const IMPORT: NativeDialog = { title: "Importing", buttons: ["Cancel"], kind: "progress" };
const UNSAVED: NativeDialog = {
  title: "Scene(s) Have Been Modified",
  buttons: ["Save", "Don't Save", "Cancel"],
  kind: "human-only",
};

describe("parseNativeDialogs", () => {
  it("knows a progress window by its bar or by Unity's counter, and puts it last", () => {
    const seen = parseNativeDialogs(
      JSON.stringify([
        { title: "Importing", buttons: ["Cancel"], text: "Assets/a.fbx", progress: true },
        { title: "Compiling Scripts (busy for 01:12)...", buttons: [], text: "", progress: false },
        { title: "Enter Safe Mode?", buttons: ["Enter Safe Mode", "Ignore", "Quit"], text: "x", progress: false },
        { title: "Build failed", buttons: ["OK"], text: "See the Console.", progress: false },
      ]),
    );
    expect(seen?.map((d) => [d.title.slice(0, 9), d.kind])).toEqual([
      ["Enter Saf", "human-only"],
      ["Build fai", "decision"],
      ["Importing", "progress"],
      ["Compiling", "progress"],
    ]);
  });

  it("takes one dialog without an array, and does not take a failed script for no dialog", () => {
    expect(parseNativeDialogs('\uFEFF{"title":"A","buttons":["OK"],"text":"b"}')).toHaveLength(1);
    expect(parseNativeDialogs("")).toBeNull();
    expect(parseNativeDialogs("[]")).toEqual([]);
  });
});

describe("unity_editor", () => {
  let tmp = "";
  let mcp: Client | null = null;
  let close: (() => Promise<void>) | null = null;

  beforeEach(async () => {
    Object.assign(editor, {
      open: false,
      unlocked: false,
      registered: false,
      alive: true,
      next: undefined,
      reachable: true,
      listed: true,
      verified: true,
      closes: 0,
      looks: 0,
      launches: 0,
      projectVersion: "2022.3.22f1",
      editorVersion: "2022.3.22f1",
      dialogs: () => [],
    });
    tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-editor-"));
    const cfg: Config = { projectSelector: undefined, registryDir: tmp, defaultTimeoutMs: 5000 };
    const pool = new ProjectPool(cfg);
    const server = createMcpServer({
      pool,
      cfg,
      recipes: new RecipeLibrary(path.join(tmp, "no-recipes")),
    });
    mcp = new Client({ name: "editor-test", version: "0.0.0" });
    const [a, b] = InMemoryTransport.createLinkedPair();
    await Promise.all([server.connect(b), mcp.connect(a)]);
    close = async () => {
      await mcp?.close().catch(() => undefined);
      await server.close().catch(() => undefined);
      pool.disposeAll();
    };
    vi.useFakeTimers({ toFake: ["setTimeout", "clearTimeout", "Date"] });
  });

  afterEach(async () => {
    vi.unstubAllGlobals();
    vi.useRealTimers();
    await close?.();
    fs.rmSync(tmp, { recursive: true, force: true });
  });

  /** Runs the call and says how long it took on the mocked clock. */
  const run = async (args: Record<string, unknown>): Promise<{ body: Record<string, unknown>; s: number }> => {
    const from = Date.now();
    let s = -1;
    const answer = mcp!
      .callTool({ name: "unity_editor", arguments: { project: tmp, ...args } }, undefined, { timeout: 900_000 })
      .then((res) => {
        s = (Date.now() - from) / 1000;
        return res as CallToolResult;
      });
    while (s < 0 && Date.now() - from < 600_000) await vi.advanceTimersByTimeAsync(500);
    const c = (await answer).content[0];
    return { body: JSON.parse(c?.type === "text" ? c.text : "{}") as Record<string, unknown>, s };
  };

  it.each(["projectVersion", "editorVersion"] as const)("requires consent when %s is unknown", async (version) => {
    editor[version] = null;
    const args = { action: "launch", project: tmp, editor_path: "Unity.exe", wait_ready: false };
    const refused = await mcp!.callTool({ name: "unity_editor", arguments: args }) as CallToolResult;
    expect(refused.isError).toBe(true);
    expect(refused.content[0]).toMatchObject({ text: expect.stringContaining("allow_version_change") });
    expect(editor.launches).toBe(0);
    expect((await run({ ...args, allow_version_change: true })).body.launched).toBe(true);
    expect(editor.launches).toBe(1);
  });

  it("launch stops waiting when a question is up, and names it", async () => {
    editor.dialogs = () => [CONSENT, IMPORT];
    const { body, s } = await run({ action: "launch" });
    expect(s).toBeLessThan(20);
    expect(body.ready).toBe(false);
    expect(body.blockingDialogs).toEqual([CONSENT]);
    expect(body.hint).toContain('"TunaSync Unity MCP" [Enable, Not now]');
  });

  it("launch does not take a progress window for a question", async () => {
    editor.dialogs = () => [IMPORT];
    const { body, s } = await run({ action: "launch", timeout_ms: 60_000 });
    expect(s).toBeGreaterThanOrEqual(60);
    expect(body.blockingDialogs).toBeUndefined();
    expect(body.hint).toMatch(/still starting: "Importing".*closes by itself/);
  });

  it("launch goes on when a window has closed by itself, until the bridge is there", async () => {
    editor.dialogs = (look) => {
      if (look === 3) editor.registered = true;
      return look === 1 ? [{ title: "Unity", buttons: [], kind: "human-only" }] : [];
    };
    const { body } = await run({ action: "launch" });
    expect(body).toMatchObject({ ready: true, bridgePid: 4242 });
    expect(body.hint).toBeUndefined();
  });

  it("launch says so when Unity has ended again", async () => {
    editor.alive = false;
    const { body, s } = await run({ action: "launch" });
    expect(s).toBeLessThan(20);
    expect(body).toMatchObject({ ready: false, exited: true });
    expect(body.hint).toMatch(/ended again.*Editor\.log/);
  });

  it("launch follows an editor that starts itself again", async () => {
    const asks: NativeDialog = { title: "Unity is running as administrator.", buttons: ["A", "B"], kind: "human-only" };
    editor.alive = false;
    editor.next = 5151;
    editor.dialogs = (_look, pid) => (pid === 5151 ? [asks] : []);
    const { body } = await run({ action: "launch" });
    expect(body).toMatchObject({ pid: 5151, ready: false, blockingDialogs: [asks] });
    expect(body.hint).toMatch(/must answer it.*this server runs as administrator/);
  });

  it("does not start a second editor beside one that has not locked the project yet, and can quit it", async () => {
    editor.unlocked = true;
    editor.open = true;
    expect((await run({ action: "launch" })).body).toMatchObject({ launched: false, alreadyRunning: true, pid: 4242 });
    expect((await run({ action: "quit", force: true })).body).toMatchObject({ closed: true, pid: 4242 });
    expect((await run({ action: "quit" })).body).toMatchObject({ closed: false, running: false });
  });

  it.each(["darwin", "linux"])("on %s an unverified editor prevents launch but gets no close or force", async (platform) => {
    vi.stubGlobal("process", Object.create(process, { platform: { value: platform } }));
    Object.assign(editor, { open: true, unlocked: true, verified: false });
    expect((await run({ action: "launch" })).body).toMatchObject({ launched: false, pid: 4242 });
    for (const registered of [false, true]) {
      editor.registered = registered;
      const { body } = await run({ action: "quit", force: true });
      expect(body).toMatchObject({ closed: false, pid: 4242 });
      expect(body.note).toMatch(/4242.*close/i);
      expect(body.running).toBeUndefined();
    }
    expect(editor.closes).toBe(0);
    expect(editor.alive).toBe(true);
    editor.verified = true;
    editor.dialogs = () => {
      editor.verified = false; // the PID no longer belongs to this project
      return [UNSAVED];
    };
    const { body } = await run({ action: "quit", force: true });
    expect(body).toMatchObject({ closed: false, pid: 4242 });
    expect(body.note).toMatch(/4242.*close/i);
    expect(editor.closes).toBe(1);
    expect(editor.alive).toBe(true);
  });

  it("on Windows preserves the crash report and trusts the OS scan only for graceful close", async () => {
    vi.stubGlobal("process", Object.create(process, { platform: { value: "win32" } }));
    Object.assign(editor, { open: true, registered: true, verified: false });
    const args = { action: "quit", project: "C:/work/Fox", force: true };
    const { body } = await run(args);
    expect(body).toMatchObject({ closed: false, running: false });
    expect(body.note).toMatch(/4242.*editor has crashed.*Nothing was quit/);
    expect(editor.closes).toBe(0);
    editor.registered = false;
    expect((await run(args)).body.closed).toBe(false);
    expect(editor.closes).toBe(1);
    expect(editor.alive).toBe(true);
  });

  it("two launches at the same time start one editor", async () => {
    const both = [0, 1].map(() => run({ action: "launch", wait_ready: false }));
    const bodies = (await Promise.all(both)).map((r) => r.body);
    expect(bodies.map((b) => b.launched)).toEqual([true, false]);
    expect(bodies[1]).toMatchObject({ alreadyRunning: true, pid: 4242 });
    expect(editor.launches).toBe(1);
    Object.assign(editor, { open: false, alive: false }); // it has ended: another one may start
    expect((await run({ action: "launch", wait_ready: false })).body.launched).toBe(true);
  });

  it("never escalates a scanned PID if the editor can no longer be verified", async () => {
    editor.open = true;
    editor.dialogs = () => {
      editor.listed = false;
      return [UNSAVED];
    };
    const { body } = await run({ action: "quit", force: true });
    expect(body.closed).toBe(false);
    expect(editor.alive).toBe(true);
  });

  it("quit names the question that keeps the editor open", async () => {
    editor.registered = true;
    editor.dialogs = () => [UNSAVED];
    const { body, s } = await run({ action: "quit" });
    expect(s).toBeLessThan(10);
    expect(body).toMatchObject({ closed: false, running: true, blockingDialogs: [UNSAVED] });
    expect(body.hint).toContain("\"Scene(s) Have Been Modified\" [Save, Don't Save, Cancel]");
  });

  it("quit does not wait for an editor that cannot be reached, and does not claim to have ended it", async () => {
    editor.registered = true;
    editor.reachable = false;
    const soft = await run({ action: "quit" });
    expect(soft.s).toBeLessThan(3);
    expect(soft.body).toMatchObject({ closed: false, running: true, graceRequested: false });
    expect(soft.body.hint).toMatch(/request to close it.*Ask the user to close it/);
    const { body } = await run({ action: "quit", force: true });
    expect(body).toMatchObject({ closed: false, running: true });
    expect(body.hint).toMatch(/request to end it/);
  });

  it("does not claim what could not be read, and ends nothing then", async () => {
    editor.dialogs = () => null;
    const launched = await run({ action: "launch", timeout_ms: 20_000 });
    expect(launched.body.hint).toMatch(/is a dialog open\?/);
    const asked = await run({ action: "quit" });
    expect(asked.body.hint).toMatch(/a dialog about unsaved scenes may be open/);
    editor.listed = false;
    editor.open = false;
    vi.setSystemTime(Date.now() + 120_000); // the launch above is long ago
    const unsure = await run({ action: "launch", wait_ready: false });
    expect(unsure.body).toMatchObject({ launched: true, note: expect.stringMatching(/could not be listed/) });
    for (const registered of [false, true]) {
      Object.assign(editor, { registered, alive: true });
      const { body } = await run({ action: "quit", force: true });
      expect(body).toMatchObject({ closed: false, note: expect.stringMatching(/could not be listed/) });
      expect(editor.alive).toBe(true);
    }
  });

  it("cancelling quit at the save prompt stops polling and prevents force", async () => {
    editor.registered = true;
    editor.dialogs = () => [UNSAVED];
    const cancel = new AbortController();
    const result = mcp!.callTool(
      { name: "unity_editor", arguments: { project: tmp, action: "quit", force: true, timeout_ms: 60_000 } },
      undefined, { signal: cancel.signal },
    ).catch(() => undefined);
    await vi.advanceTimersByTimeAsync(3_500);
    expect(editor.looks).toBe(1);
    cancel.abort();
    await vi.advanceTimersByTimeAsync(65_000);
    await result;
    expect(editor.alive).toBe(true);
    expect(editor.looks).toBe(1);
  });

  it("quit says that it is closed, and force ends the one that asks", async () => {
    editor.registered = true;
    editor.dialogs = () => [UNSAVED];
    expect((await run({ action: "quit", force: true })).body).toMatchObject({ closed: true, forced: true });
    expect((await run({ action: "quit" })).body).toMatchObject({ closed: true, forced: false });
  });
});
