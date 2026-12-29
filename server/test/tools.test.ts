// End-to-end tool tests through a real MCP client over InMemoryTransport:
// snake_case -> camelCase wire mapping, the job flow (submit -> wait with
// progress; TIMEOUT reports the jobId without cancelling), eval run_as_job,
// health wake passthrough and find_recipe.

import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import { Client } from "@modelcontextprotocol/sdk/client/index.js";
import { InMemoryTransport } from "@modelcontextprotocol/sdk/inMemory.js";
import type { CallToolResult } from "@modelcontextprotocol/sdk/types.js";
import { loadConfig, type Config } from "../src/config.js";
import { createMcpServer } from "../src/mcp/server.js";
import { dialogWatch } from "../src/mcp/tools.js";
import { recipeTimeoutMs, withoutChatter } from "../src/recipeRun.js";
import { RecipeLibrary } from "../src/recipes.js";
import { ProjectPool } from "../src/unity/pool.js";
import { MockPlugin, MockPluginError, type MockPluginOptions } from "./mock-plugin.js";

function textOf(res: CallToolResult, i = 0): string {
  const c = res.content[i];
  if (!c || c.type !== "text") throw new Error(`expected text content at index ${i}`);
  return c.text;
}

function jsonOf(res: CallToolResult, i = 0): Record<string, unknown> {
  return JSON.parse(textOf(res, i)) as Record<string, unknown>;
}

interface Harness {
  tmp: string;
  mock: MockPlugin;
  mcp: Client;
  callTool: (
    name: string,
    args: Record<string, unknown>,
    onprogress?: (p: unknown) => void,
  ) => Promise<CallToolResult>;
  cleanup: () => Promise<void>;
}

async function setup(
  mockOpts?: Partial<MockPluginOptions>,
  recipesDir?: string,
  moreCfg?: Partial<Config>,
): Promise<Harness> {
  const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-tools-"));
  const mock = new MockPlugin({ registryDir: tmp, ...mockOpts });
  await mock.start();
  const cfg: Config = { projectSelector: undefined, registryDir: tmp, defaultTimeoutMs: 5000, ...moreCfg };
  const pool = new ProjectPool(cfg);
  const recipes = new RecipeLibrary(recipesDir ?? path.join(tmp, "no-recipes-here"));
  const server = createMcpServer({ pool, cfg, recipes });
  const mcp = new Client({ name: "tools-test", version: "0.0.0" });
  const [clientTransport, serverTransport] = InMemoryTransport.createLinkedPair();
  await Promise.all([server.connect(serverTransport), mcp.connect(clientTransport)]);
  const callTool: Harness["callTool"] = async (name, args, onprogress) => {
    const res = await mcp.callTool(
      { name, arguments: args },
      undefined,
      onprogress ? { onprogress } : {},
    );
    return res as CallToolResult;
  };
  const cleanup = async (): Promise<void> => {
    await mcp.close().catch(() => undefined);
    await server.close().catch(() => undefined);
    pool.disposeAll();
    await mock.stop();
    fs.rmSync(tmp, { recursive: true, force: true });
  };
  return { tmp, mock, mcp, callTool, cleanup };
}

/** Three recipes with args, without, and as a job, and a note. */
function recipesFixture(dir: string): string {
  const file = (name: string, kind: string, front: string, block: string): object => {
    fs.writeFileSync(
      path.join(dir, "cat", `${name}.md`),
      `---\nname: ${name}\ndescription: "${name}"\n${front}kind: ${kind}\n---\n${block}\n`,
      "utf8",
    );
    return { name, category: "cat", tags: [], description: name.replaceAll("_", " "), kind, path: `cat/${name}.md` };
  };
  fs.mkdirSync(path.join(dir, "cat"), { recursive: true });
  const paint =
    "params:\n" +
    '  - {name: target, type: string, required: true, desc: "Object, by name or path"}\n' +
    '  - {name: colour, type: float[], required: false, desc: "r,g,b (default white)"}\n';
  const index = [
    file("paint_cube", "recipe", paint, "```csharp\nvar t = args[\"target\"];\nreturn t;\n```"),
    { ...file("count_lights", "recipe", "", "```csharp\nreturn 3;\n```"), requires: ["ugui"] },
    { ...file("bake_slowly", "recipe", "", "```csharp\nreturn 1;\n```"), sync: "job" },
    file("paint_note", "doc", "", "```text\nUse the tool painter.\n```"),
    file("wait_a_bit", "recipe", "", "```csharp\nawait Task.Delay(1);\nreturn 1;\n```"),
  ];
  fs.writeFileSync(path.join(dir, "_index.json"), JSON.stringify(index), "utf8");
  return dir;
}

describe("tools over MCP", () => {
  let h: Harness | null = null;
  let recipesDir: string;

  beforeEach(() => {
    recipesDir = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-recipes-"));
  });

  afterEach(async () => {
    if (h) await h.cleanup();
    h = null;
    fs.rmSync(recipesDir, { recursive: true, force: true });
  });

  const evals = (): unknown[] =>
    h?.mock.received.reqs.filter((r) => r.method === "eval.run").map((r) => r.params) ?? [];

  it("never edits or imports into another project for a blank selector", async () => {
    h = await setup({}, undefined, { projectSelector: "C:/P/Closed" });
    for (const project of ["", "  "]) {
      const edit = await h.callTool("execute_editor_command", { project, code: "return 1;" });
      const load = await h.callTool("asset_import", { project, path: "C:/A.unitypackage" });
      for (const result of [edit, load]) {
        expect(result.isError).toBe(true);
        expect(textOf(result)).toMatch(/PROJECT_NOT_FOUND/);
      }
    }
    expect(h.mock.received.reqs).toHaveLength(0);
  });

  it("a blank project counts as left out, as some AI programs send it", async () => {
    h = await setup({});
    const result = await h.callTool("execute_editor_command", { project: "", code: "return 1;" });
    expect(result.isError).toBeFalsy();
    expect(evals()).toHaveLength(1);
  });

  it("execute_editor_command runs a recipe by its name", async () => {
    h = await setup({ features: ["evalArgs"] }, recipesFixture(recipesDir));
    const args = { target: "Room/Cube", colour: [1, 0, 0] };
    await h.callTool("execute_editor_command", { recipe: "Paint_Cube", args });
    await h.callTool("execute_editor_command", { recipe: "cat/count_lights", allow_play_mode: true });
    await h.callTool("execute_editor_command", { code: "return args;", args: { any: 1 } });
    expect(evals()).toEqual([
      { code: 'var t = args["target"];\nreturn t;', args, captureLogs: true },
      { code: "return 3;", captureLogs: true, allowPlayMode: true },
      { code: "return args;", args: { any: 1 }, captureLogs: true },
    ]);
  });

  it("a recipe that takes long runs as a job, unless told otherwise", async () => {
    h = await setup({}, recipesFixture(recipesDir));
    expect(jsonOf(await h.callTool("execute_editor_command", { recipe: "bake_slowly" })).state).toBe("completed");
    await h.callTool("execute_editor_command", { recipe: "bake_slowly", run_as_job: false });
    expect(evals()).toEqual([
      { code: "return 1;", captureLogs: true, runAsJob: true },
      { code: "return 1;", captureLogs: true },
    ]);
  });

  it("an argument that is null counts as not given, but only for a recipe", async () => {
    h = await setup({ features: ["evalArgs"] }, recipesFixture(recipesDir));
    await h.callTool("execute_editor_command", { recipe: "paint_cube", args: { target: "A", colour: null } });
    await h.callTool("execute_editor_command", { code: "return args;", args: { any: null } });
    expect(evals().map((e) => (e as { args?: unknown }).args)).toEqual([{ target: "A" }, { any: null }]);
    const res = await h.callTool("execute_editor_command", { recipe: "paint_cube", args: { target: null } });
    expect(textOf(res)).toContain("needs 'target'");
  });

  it.each([
    ["a recipe that waits", { recipe: "wait_a_bit" }],
    ["a class of its own", { code: "class EditorCommand { static object Execute(JObject args) => 1; }", args: { a: 1 } }],
  ])("a plugin without args is not sent %s", async (_label, args) => {
    h = await setup({}, recipesFixture(recipesDir));
    const res = await h.callTool("execute_editor_command", args);
    expect(textOf(res)).toMatch(/^\[PLUGIN_UPDATE_REQUIRED\].*evalArgs.*Nothing was done\.$/);
    expect(evals()).toEqual([]);
  });

  it("the connection that carries a call is asked for the feature, also after a reload", async () => {
    h = await setup({ features: ["sceneBounds"] });
    await h.callTool("scene_query", { query: "Cube" });
    await h.mock.simulateReload({ resumeMs: 200, resumeHintMs: 100 });
    const res = await h.callTool("scene_query", { query: "Cube", bounds: true });
    expect(res.isError, textOf(res)).toBeFalsy();
    const methods = h.mock.received.reqs.map((r) => r.method).filter((m) => m !== "logs.get");
    expect(methods).toEqual(["scene.query", "scene.query"]);
  });

  it("a plugin without args gets them in front of the code", async () => {
    h = await setup({}, recipesFixture(recipesDir));
    const target = 'Déjà "vu"\\\n\u2028部屋';
    await h.callTool("execute_editor_command", { recipe: "paint_cube", args: { target } });
    const sent = evals()[0] as { code: string; args?: unknown };
    expect(sent.args).toBeUndefined();
    const parts = /^var args = Newtonsoft\.Json\.Linq\.JObject\.Parse\((".*")\); ([^]*)$/.exec(sent.code);
    expect(parts?.[2]).toBe('var t = args["target"];\nreturn t;');
    const literal = parts?.[1] ?? "";
    expect(literal).toMatch(/^[ -~]+$/);
    expect(JSON.parse(JSON.parse(literal) as string)).toEqual({ target });
  });

  it.each([
    ["no such recipe", { recipe: "paint_cubes" }, /no recipe is called 'paint_cubes'. Close to it: paint_cube/],
    ["a note", { recipe: "paint_note" }, /note without code[^]*Use the tool painter/],
    ["a missing arg", { recipe: "paint_cube" }, /needs 'target'[^]*target \(string, required\): Object, by name or path/],
    ["an arg it does not know", { recipe: "paint_cube", args: { target: "A", color: 1 } }, /knows no 'color'[^]*colour \(float\[\]\)/],
    ["args for a recipe without any", { recipe: "count_lights", args: { a: 1 } }, /knows no 'a'. It takes no args/],
    ["neither recipe nor code", {}, /either recipe or code/],
    ["both", { recipe: "count_lights", code: "return 1;" }, /either recipe or code/],
  ])("execute_editor_command says what is wrong before anything runs: %s", async (_label, args, text) => {
    h = await setup({ features: ["evalArgs"] }, recipesFixture(recipesDir));
    const res = await h.callTool("execute_editor_command", args);
    expect(res.isError).toBe(true);
    expect(textOf(res)).toMatch(/^\[INVALID_PARAMS\] nothing ran: /);
    expect(textOf(res)).toMatch(text);
    expect(evals()).toEqual([]);
  });

  it("refuses malformed asset labels before eval but keeps explicit and default lists", async () => {
    h = await setup({ features: ["evalArgs"] }, path.resolve("../recipes"));
    const set = (args: Record<string, unknown>) => h!.callTool("execute_editor_command", {
      recipe: "asset_label_set", args: { assetPath: "Assets/Hat.mat", ...args },
    });
    for (const labels of ["summer", null, {}, ["summer", 1]]) {
      const res = await set({ labels });
      expect(res.isError).toBe(true);
      expect(textOf(res)).toMatch(/labels.*array of strings/);
    }
    expect(evals()).toEqual([]);
    for (const args of [{}, { labels: [] }, { labels: ["summer"] }]) {
      await set(args);
      expect(evals().at(-1)).toMatchObject({ args: { assetPath: "Assets/Hat.mat", ...args } });
    }
  });

  it("a recipe that does not compile names the package it needs", async () => {
    const handlers = {
      "eval.run": () => {
        throw new MockPluginError("EVAL_COMPILE_ERROR", "CS0246");
      },
    };
    h = await setup({ handlers }, recipesFixture(recipesDir));
    expect(textOf(await h.callTool("execute_editor_command", { recipe: "count_lights" }))).toContain("needs ugui");
    expect(textOf(await h.callTool("execute_editor_command", { recipe: "bake_slowly", run_as_job: false }))).toBe(
      "[EVAL_COMPILE_ERROR] CS0246",
    );
  });

  it("find_recipe says which args a match takes, and what a note says", async () => {
    h = await setup({}, recipesFixture(recipesDir));
    const body = jsonOf(await h.callTool("find_recipe", { query: "paint" }));
    const results = body.results as Array<Record<string, unknown>>;
    expect(results.map((r) => [r.name, r.args, r.note])).toEqual([
      ["paint_cube", ["target (string, required): Object, by name or path", "colour (float[]): r,g,b (default white)"], undefined],
      ["paint_note", undefined, "Use the tool painter."],
    ]);
  });

  it("find_recipe says when nothing fits, and takes a category for a tag", async () => {
    h = await setup({}, recipesFixture(recipesDir));
    const find = async (args: object): Promise<Record<string, unknown>> => jsonOf(await h!.callTool("find_recipe", { ...args }));
    expect((await find({ query: "paint" })).note).toBeUndefined();
    expect((await find({ query: "build a house with rooms and paint" })).note).toMatch(/no recipe for it/);
    expect((await find({ query: "teleport" })).note).toMatch(/no recipe for it/);
    expect((await find({ query: "paint", tags: ["Cat"] })).totalMatches).toBe(2);
    expect((await find({ query: "paint", tags: ["dog"] })).totalMatches).toBe(0);
  });

  it("a recipe answers without what packages report of their work, code of one's own with everything", async () => {
    const say = (level: string, message: string): object => ({ level, message });
    const logs = [...Array.from({ length: 11 }, (_, i) => say("info", `step ${i}`)), say("warning", "careful")];
    h = await setup({ handlers: { "eval.run": () => ({ result: 1, logs }) } }, recipesFixture(recipesDir));
    const recipe = jsonOf(await h.callTool("execute_editor_command", { recipe: "count_lights" }));
    expect(recipe).toEqual({ result: 1, logs: [say("warning", "careful")], infoLogsLeftOut: 11 });
    expect(jsonOf(await h.callTool("execute_editor_command", { code: "return 1;" })).logs).toEqual(logs);
    expect(withoutChatter({ state: "completed", result: { result: 1, logs } })).toEqual({ state: "completed", result: recipe });
    expect(withoutChatter({ result: 1, logs: logs.slice(1) })).toEqual({ result: 1, logs: logs.slice(1) });
  });

  it("a call that ran out of time says what may still go on, and how to give it longer", async () => {
    const timeout = (detail?: unknown) => () => {
      throw new MockPluginError("TIMEOUT", "deadline exceeded on 'eval.run'", false, detail);
    };
    h = await setup({ handlers: { "eval.run": timeout() } });
    const run = async (): Promise<string> =>
      textOf(await h!.callTool("execute_editor_command", { code: "return 1;", timeout_ms: 5000 }));
    expect(await run()).toMatch(/\(the call had 5000 ms; [^]*timeout_ms[^]*run_as_job/);
    await h.cleanup();
    h = await setup({ handlers: { "eval.run": timeout({ started: false }) } });
    expect(await run()).not.toContain("the call had");
    expect(recipeTimeoutMs({ waitSeconds: 100 }, 60_000)).toBe(115_000);
    expect(recipeTimeoutMs({ waitSeconds: 5 }, 60_000)).toBe(60_000);
    expect(recipeTimeoutMs({}, 60_000)).toBe(60_000);
  });

  it("session_lease says whether this session has it", async () => {
    h = await setup({ handlers: { "lease.status": (p: unknown) => ({ holder: (p as { clientId: string }).clientId }) } });
    expect(jsonOf(await h.callTool("session_lease", { action: "status" })).mine).toBe(true);
    await h.cleanup();
    h = await setup();
    expect(jsonOf(await h.callTool("session_lease", { action: "status" })).mine).toBe(false);
  });

  it("execute_editor_command says which argument the failed code did not get", async () => {
    h = await setup({
      features: ["evalArgs"],
      handlers: {
        "eval.run": () => {
          throw new MockPluginError("EVAL_RUNTIME_ERROR", "ArgumentNullException: value");
        },
      },
    });
    const code = 'if ((bool)args["on"]) Do(args [ "name" ], args["on"]);';
    const some = await h.callTool("execute_editor_command", { code, args: { name: "Hat" } });
    expect(textOf(some)).toContain('value (the code reads args["on"], which was not given)');
    const all = await h.callTool("execute_editor_command", { code, args: { name: "Hat", on: true } });
    expect(textOf(all)).toBe("[EVAL_RUNTIME_ERROR] ArgumentNullException: value");
  });

  it("camera_capture and scene_query hand on the new parameters", async () => {
    h = await setup({ features: ["capturePosition", "sceneBounds"] });
    await h.callTool("camera_capture", { position: [0, 1.6, -2], look_at: [0, 1, 3], fov: 75 });
    await h.callTool("scene_query", { type: "Light", bounds: true });
    const sent = (method: string): unknown => h?.mock.received.reqs.find((r) => r.method === method)?.params;
    expect(sent("camera.capture")).toMatchObject({ view: "scene", position: [0, 1.6, -2], lookAt: [0, 1, 3], fov: 75 });
    expect(sent("scene.query")).toEqual({ query: "", type: "Light", limit: 50, bounds: true });
  });

  it.each([
    ["camera_capture", { position: [0, 1, 0], look_at: [0, 1, 3] }, "capturePosition"],
    ["scene_query", { type: "Light", bounds: true }, "sceneBounds"],
  ])("%s refuses what an older plugin would ignore", async (name, args, feature) => {
    h = await setup();
    const res = await h.callTool(name, args);
    expect(textOf(res)).toContain("PLUGIN_UPDATE_REQUIRED");
    expect(textOf(res)).toContain(feature);
    expect(textOf(res)).not.toContain("arm file");
    expect(h.mock.received.reqs.some((r) => ["camera.capture", "scene.query"].includes(r.method))).toBe(false);
  });

  it("get_editor_state maps snake_case args to camelCase wire params", async () => {
    h = await setup();
    const res = await h.callTool("get_editor_state", {
      sections: ["summary", "hierarchy"],
      max_bytes: 1234,
      hierarchy_depth: 2,
    });
    expect(res.isError).toBeFalsy();
    const req = h.mock.received.reqs.find((r) => r.method === "state.get");
    expect(req).toBeDefined();
    expect(req?.params).toEqual({
      sections: ["summary", "hierarchy"],
      maxBytes: 1234,
      hierarchyDepth: 2,
    });
    // default max_bytes applies when omitted
    await h.callTool("get_editor_state", {});
    const req2 = h.mock.received.reqs.filter((r) => r.method === "state.get")[1];
    expect(req2?.params).toEqual({ maxBytes: 30_000 });
  });

  it("scene_query passes query/type/under and defaults limit to 50", async () => {
    h = await setup();
    await h.callTool("scene_query", { query: "t:Light", type: "Light", under: "/Env", limit: 7 });
    await h.callTool("scene_query", { query: "Player" });
    const reqs = h.mock.received.reqs.filter((r) => r.method === "scene.query");
    expect(reqs[0]?.params).toEqual({ query: "t:Light", type: "Light", under: "/Env", limit: 7 });
    expect(reqs[1]?.params).toEqual({ query: "Player", limit: 50 });
  });

  const png = Buffer.from("89504e470d0a1a0a", "hex");

  it("camera_capture refuses non-PNG files even with overwrite and an older plugin", async () => {
    h = await setup({ projectPath: recipesDir });
    fs.writeFileSync(path.join(recipesDir, "short.png"), png.subarray(0, 7));
    fs.writeFileSync(path.join(recipesDir, "scene.png"), "original");
    for (const args of [
      { output_path: "Assets/Room.unity", overwrite: true },
      { output_path: "Assets/photo.png/../Room.unity" },
      { output_path: "short.png", overwrite: true },
      { output_path: "scene.png", overwrite: true },
    ]) {
      const result = await h.callTool("camera_capture", args);
      expect(result.isError).toBe(true);
      expect(textOf(result)).toMatch(/png/i);
    }
    expect(h.mock.received.reqs.some((r) => r.method === "camera.capture")).toBe(false);
  });

  it("camera_capture can repeat a PNG outside project assets and still accepts an automatic path", async () => {
    h = await setup({ projectPath: recipesDir });
    fs.mkdirSync(path.join(recipesDir, "Assets-old"));
    fs.writeFileSync(path.join(recipesDir, "Assets-old", "photo.PNG"), png);
    fs.writeFileSync(path.join(h.tmp, "photo.png"), png);
    for (const output_path of ["Assets-old/photo.PNG", path.join(h.tmp, "photo.png"), "", "Assets/new.png"]) {
      const result = await h.callTool("camera_capture", { output_path });
      expect(result.isError, textOf(result)).toBeFalsy();
    }
    expect(h.mock.received.reqs.filter((r) => r.method === "camera.capture")).toHaveLength(4);
  });

  it.each(["Assets", "Packages"])("camera_capture needs overwrite only to replace a project PNG in %s", async (dir) => {
    h = await setup({ projectPath: recipesDir });
    fs.mkdirSync(path.join(recipesDir, dir, "Art"), { recursive: true });
    const file = path.join(recipesDir, dir, "Art", "photo.png");
    fs.writeFileSync(file, png);
    for (const output_path of [file, `Temp/../${dir}/Art/photo.png`]) {
      const result = await h.callTool("camera_capture", { output_path });
      expect(result.isError).toBe(true);
      expect(textOf(result)).toContain("overwrite:true");
    }
    expect(h.mock.received.reqs.some((r) => r.method === "camera.capture")).toBe(false);
    await h.callTool("camera_capture", { output_path: file, overwrite: true });
    expect(h.mock.received.reqs.find((r) => r.method === "camera.capture")?.params)
      .toMatchObject({ outputPath: file, overwrite: true });
  });

  it("camera_capture maps output_path/focus_target and returns the PNG path as text", async () => {
    h = await setup();
    const res = await h.callTool("camera_capture", {
      view: "scene",
      width: 800,
      height: 600,
      output_path: "C:/Temp/out.png",
      focus_target: "Avatar",
    });
    const req = h.mock.received.reqs.find((r) => r.method === "camera.capture");
    expect(req?.params).toEqual({
      view: "scene",
      width: 800,
      height: 600,
      outputPath: "C:/Temp/out.png",
      focusTarget: "Avatar",
      preview: true,
    });
    // Mock replies with path C:/Temp/mock-capture.png; first content is the path.
    expect(textOf(res, 0)).toBe("C:/Temp/mock-capture.png");
    // The picture itself is no part of the text, where nobody could read it.
    expect(textOf(res, 1)).not.toContain("anBlZw==");
    expect(res.content[2]).toEqual({ type: "image", data: "anBlZw==", mimeType: "image/jpeg" });
  });

  it("camera_capture leaves the picture out for a model that cannot see (UNITY_MCP_IMAGES=0)", async () => {
    h = await setup(undefined, undefined, { images: loadConfig({ UNITY_MCP_IMAGES: " Off " }).images });
    const res = await h.callTool("camera_capture", {});
    expect(res.content.map((c) => c.type)).toEqual(["text", "text"]);
    expect(textOf(res, 0)).toBe("C:/Temp/mock-capture.png");
    expect(JSON.parse(textOf(res, 1))).toMatchObject({ path: textOf(res, 0) });
    expect(h.mock.received.reqs.find((r) => r.method === "camera.capture")?.params).toEqual({ view: "scene" });
    expect(loadConfig({}).images).toBe(true);
    expect(loadConfig({ UNITY_MCP_IMAGES: "1" }).images).toBe(true);
  });

  it("ndmf_bake_run runs the job flow with progress forwarded to MCP", async () => {
    h = await setup({
      jobBehaviors: {
        "ndmf.bake": { progressSteps: 3, stepDelayMs: 10, result: { baked: true } },
      },
    });
    const progressHits: unknown[] = [];
    const res = await h.callTool(
      "ndmf_bake_run",
      { avatar: "Assets/Avatar.prefab", output_dir: "Out", timeout_ms: 5000 },
      (p) => progressHits.push(p),
    );
    expect(res.isError).toBeFalsy();
    const body = jsonOf(res);
    expect(body.state).toBe("completed");
    expect((body.result as Record<string, unknown>).baked).toBe(true);

    const submit = h.mock.received.reqs.find((r) => r.method === "job.submit");
    expect(submit?.params).toEqual({
      method: "ndmf.bake",
      params: { avatarPath: "Assets/Avatar.prefab", outputDir: "Out" },
    });
    const wait = h.mock.received.reqs.find((r) => r.method === "job.wait");
    expect(wait).toBeDefined();
    expect((wait?.params as Record<string, unknown>).jobId).toBe(body.jobId);
    // Plugin progress frames were bridged into MCP progress notifications.
    expect(progressHits.length).toBeGreaterThanOrEqual(1);
  });

  it("job wait TIMEOUT reports the jobId and does NOT cancel implicitly", async () => {
    h = await setup({
      jobBehaviors: { "vrc.upload": { neverComplete: true } },
    });
    const res = await h.callTool("vrc_upload", {
      target: "avatar",
      object_name: "SampleAvatar",
      dry_run: true,
      timeout_ms: 250,
    });
    expect(res.isError).toBeFalsy();
    const body = jsonOf(res);
    expect(body.status).toBe("wait_timeout");
    expect(typeof body.jobId).toBe("string");
    expect(String(body.message)).toContain("NOT cancelled");

    const submit = h.mock.received.reqs.find((r) => r.method === "job.submit");
    expect(submit?.params).toEqual({
      method: "vrc.upload",
      params: { target: "avatar", objectName: "SampleAvatar", dryRun: true, confirm: false },
    });
    // No implicit job.cancel was sent.
    expect(h.mock.received.reqs.some((r) => r.method === "job.cancel")).toBe(false);
  });

  it("keeps the warning for a cancelled eval without listing stale progress", async () => {
    const message = "Cancelled while its code was running. Code that waits goes on by itself and can still change the project. Look at the project before you run it again.";
    const job = { jobId: "job-1", state: "cancelled", method: "eval.run", phase: "execute", message };
    const reply = { cancelled: true, state: job.state, message };
    h = await setup({
      handlers: {
        "job.cancel": () => reply,
        "job.status": () => [
          job,
          { ...job, jobId: "job-2", phase: "compile", message: "compiling" },
          { ...job, jobId: "job-3", state: "completed", message: "executing" },
        ],
      },
    });
    expect(jsonOf(await h.callTool("job_cancel", { job_id: job.jobId }))).toEqual(reply);
    const jobs = jsonOf(await h.callTool("job_status", {})).jobs as Record<string, unknown>[];
    expect(jobs[0]).toEqual(job);
    expect(jobs[1]?.message).toBeUndefined();
    expect(jobs[2]?.message).toBeUndefined();
  });

  it("a job that keeps Unity busy to the end of the wait is reported as running", async () => {
    h = await setup({
      handlers: {
        "job.wait": () => {
          throw new MockPluginError("BUSY_MODAL", "editor main thread unresponsive for 9000 ms", true, {
            modalCount: 0,
          });
        },
      },
    });
    const res = await h.callTool("ndmf_bake_run", { avatar: "A", timeout_ms: 100 });
    const body = jsonOf(res);
    expect(body.status).toBe("wait_timeout");
    expect(typeof body.jobId).toBe("string");
  });

  it("a wait for a job ends when Unity shows a dialog for the user", async () => {
    const everyMs = dialogWatch.everyMs;
    dialogWatch.everyMs = 20;
    try {
      const dialog = { title: "Copyright ownership agreement", buttons: ["OK", "Cancel"], kind: "human-only" };
      const bar = { title: "Building", buttons: ["Cancel"], kind: "progress" };
      let looks = 0;
      h = await setup({
        jobBehaviors: { "ndmf.bake": { neverComplete: true } },
        handlers: {
          "sys.modal": () => {
            looks += 1;
            if (looks < 3) return { modal: bar, modalCount: 1, modals: [bar] };
            return { modal: bar, modalCount: 2, modals: [bar, dialog] };
          },
        },
      });
      const res = await h.callTool("ndmf_bake_run", { avatar: "A", timeout_ms: 10_000 });
      expect(res.isError).toBeFalsy();
      const body = jsonOf(res);
      expect(body.status).toBe("waiting_for_user");
      expect(body.dialog).toEqual(dialog);
      expect(typeof body.jobId).toBe("string");
      expect(looks).toBe(4);
      expect(h.mock.received.reqs.some((r) => r.method === "job.cancel")).toBe(false);
    } finally {
      dialogWatch.everyMs = everyMs;
    }
  });

  it("a job that Unity never took is not said to be running", async () => {
    h = await setup({
      handlers: {
        "job.submit": () => {
          throw new MockPluginError("TIMEOUT", "deadline exceeded on 'job.submit' before any of it ran", true, {
            started: false,
          });
        },
      },
    });
    const res = await h.callTool("ndmf_bake_run", { avatar: "A", timeout_ms: 500 });
    expect(res.isError).toBe(true);
    expect(textOf(res)).toContain("before any of it ran");
    expect(textOf(res)).not.toContain("may have taken the job");
  });

  it("vrc_upload hands ai_usage to a plugin that knows it", async () => {
    h = await setup({ features: ["vrcWorldAiUsage"] });
    const res = await h.callTool("vrc_upload", {
      target: "world",
      ai_usage: ["code", "other"],
      ai_usage_details: "helper scripts",
      dry_run: true,
      timeout_ms: 2_000,
    });
    expect(res.isError ?? false, textOf(res)).toBe(false);
    const submit = h.mock.received.reqs.find((r) => r.method === "job.submit");
    expect(submit?.params).toEqual({
      method: "vrc.upload",
      params: {
        target: "world",
        aiUsage: ["code", "other"],
        aiUsageDetails: "helper scripts",
        dryRun: true,
        confirm: false,
      },
    });
  });

  it("vrc_upload refuses ai_usage when the plugin would ignore it, even in a dry run", async () => {
    h = await setup();
    const res = await h.callTool("vrc_upload", {
      target: "world",
      ai_usage: ["none"],
      dry_run: true,
      timeout_ms: 2_000,
    });
    expect(res.isError).toBe(true);
    const body = jsonOf(res, 1) as { error: { code: string; detail: { requiredFeature: string } } };
    expect(body.error.code).toBe("PLUGIN_UPDATE_REQUIRED");
    expect(body.error.detail.requiredFeature).toBe("vrcWorldAiUsage");
    expect(h.mock.received.reqs.some((r) => r.method === "job.submit")).toBe(false);
  });

  it.each([
    ["none next to another choice", { target: "world", ai_usage: ["none", "code"] }],
    ["details for none", { target: "world", ai_usage: ["none"], ai_usage_details: "x" }],
    ["details alone", { target: "world", ai_usage_details: "x" }],
    ["an avatar", { target: "avatar", ai_usage: ["code"] }],
    ["an empty list", { target: "world", ai_usage: [] }],
    ["an unknown value", { target: "world", ai_usage: ["ai_code"] }],
    ["too long details", { target: "world", ai_usage: ["code"], ai_usage_details: "x".repeat(513) }],
  ])("vrc_upload refuses what VRChat would not accept as AI usage: %s", async (_label, args) => {
    h = await setup({ features: ["vrcWorldAiUsage"] });
    const res = await h.callTool("vrc_upload", { ...args, dry_run: true, timeout_ms: 2_000 });
    expect(res.isError).toBe(true);
    expect(h.mock.received.reqs.some((r) => r.method === "job.submit")).toBe(false);
  });

  it("a job.wait that fails for another reason still hands back the jobId", async () => {
    // The WAIT died (reload / dropped connection), not necessarily the job:
    // without the id the caller's only option was to submit it again.
    h = await setup({
      handlers: {
        "job.wait": () => {
          throw new MockPluginError("DOMAIN_RELOAD", "domain reload", true);
        },
      },
    });
    const res = await h.callTool("vrc_upload", { target: "avatar", dry_run: true, timeout_ms: 2_000 });
    expect(res.isError).toBe(true);
    expect(textOf(res)).toContain("[DOMAIN_RELOAD]");
    expect(textOf(res)).toContain('job_status {"job_id":"job-1","project":"C:/Test/MockProject"}');
    const body = jsonOf(res, 1) as { error: { detail: { jobId: string }; retryable: boolean } };
    expect(body.error.detail.jobId).toBe("job-1");
    expect(body.error.retryable, "submitting again would run the job twice").toBe(false);
  });

  it("a wait that a script reload ends goes on afterwards, and tells how the job ended", async () => {
    let waits = 0;
    h = await setup({
      handlers: {
        "job.wait": () => {
          waits += 1;
          if (waits === 1) throw new MockPluginError("DOMAIN_RELOAD", "domain reload", true);
          const error = { code: "JOB_NOT_RESUMABLE", message: "ended by the script reload", retryable: false };
          return { jobId: "job-1", state: "failed", error };
        },
      },
    });
    const res = await h.callTool("ndmf_bake_run", { avatar: "A", timeout_ms: 5_000 });
    expect(res.isError).toBe(true);
    expect(textOf(res)).toContain("[JOB_NOT_RESUMABLE] ended by the script reload");
    expect(waits).toBe(2);
  });

  it("an older plugin that has lost the job over the reload: the caller still gets the jobId", async () => {
    let waits = 0;
    h = await setup({
      handlers: {
        "job.wait": () => {
          waits += 1;
          throw new MockPluginError(waits === 1 ? "DOMAIN_RELOAD" : "JOB_NOT_FOUND", "gone", true);
        },
      },
    });
    const res = await h.callTool("ndmf_bake_run", { avatar: "A", timeout_ms: 5_000 });
    expect(textOf(res)).toMatch(/^\[DOMAIN_RELOAD\].*job job-1 was already submitted/);
  });

  it("a job that a reload may have ended is not reported as running when Unity stays busy", async () => {
    let waits = 0;
    h = await setup({
      handlers: {
        "job.wait": () => {
          waits += 1;
          if (waits === 1) throw new MockPluginError("DOMAIN_RELOAD", "domain reload", true);
          throw new MockPluginError("BUSY_MODAL", "editor main thread unresponsive", true, { modalCount: 0 });
        },
      },
    });
    const res = await h.callTool("ndmf_bake_run", { avatar: "A", timeout_ms: 1_500 });
    expect(waits).toBeGreaterThan(1);
    expect(textOf(res)).toMatch(/^\[DOMAIN_RELOAD\].*job job-1 was already submitted/);
  });

  it("asset_import does not offer an import for repeating that a script reload interrupted", async () => {
    h = await setup({
      handlers: {
        "asset.importPackage": () => {
          throw new MockPluginError("DOMAIN_RELOAD", "domain reload", true);
        },
      },
    });
    const res = await h.callTool("asset_import", { path: "C:/x.unitypackage" });
    expect(res.isError).toBe(true);
    expect(textOf(res)).toMatch(/^\[DOMAIN_RELOAD\].*If the import had started.*booth_unitypackage_import/);
    expect(h.mock.received.reqs.filter((r) => r.method === "asset.importPackage")).toHaveLength(1);
    expect((jsonOf(res, 1).error as { retryable: boolean }).retryable).toBe(false);
  });

  it("a lost job.submit reply points at job_status: the job may be running", async () => {
    h = await setup({
      handlers: {
        "job.submit": () => {
          throw new MockPluginError("DOMAIN_RELOAD", "domain reload", true);
        },
      },
    });
    const res = await h.callTool("vrc_upload", { target: "avatar", dry_run: true, timeout_ms: 2_000 });
    expect(res.isError).toBe(true);
    expect(textOf(res)).toContain("job_status without job_id");
  });

  it("execute_editor_command run_as_job submits then waits for the eval job", async () => {
    h = await setup();
    const res = await h.callTool("execute_editor_command", {
      code: "return 42;",
      run_as_job: true,
      timeout_ms: 5000,
    });
    expect(res.isError).toBeFalsy();
    const body = jsonOf(res);
    expect(body.state).toBe("completed");
    expect((body.result as Record<string, unknown>).result).toBe("mock-eval");

    const evalReq = h.mock.received.reqs.find((r) => r.method === "eval.run");
    expect((evalReq?.params as Record<string, unknown>).runAsJob).toBe(true);
    expect(h.mock.received.reqs.some((r) => r.method === "job.wait")).toBe(true);
  });

  it("checks the full JSON depth before sending eval, including on a ready connection", async () => {
    h = await setup({ features: ["evalArgs"] });
    const run = (levels: number) => {
      let deep: unknown = 0;
      for (let i = 0; i < levels; i++) deep = i % 2 ? [deep] : { deep };
      return h!.callTool("execute_editor_command", {
        code: "return args.Count;", args: { deep, text: "[".repeat(100) },
      });
    };
    expect((await run(60)).isError).toBeFalsy(); // envelope, payload, params, args + 60 levels
    for (const levels of [61, 70]) {
      const res = await run(levels);
      expect(textOf(res)).toMatch(/INVALID_PARAMS.*nothing ran.*64/i);
      expect(jsonOf(res, 1).error).toMatchObject({ detail: { started: false } });
    }
    expect(evals()).toHaveLength(1);
  });

  it("execute_editor_command without run_as_job stays inline", async () => {
    h = await setup();
    const res = await h.callTool("execute_editor_command", { code: "return 1;" });
    const body = jsonOf(res);
    expect(body.result).toBe("mock-eval");
    const evalReq = h.mock.received.reqs.find((r) => r.method === "eval.run");
    expect((evalReq?.params as Record<string, unknown>).runAsJob).toBeUndefined();
    expect(h.mock.received.reqs.some((r) => r.method === "job.wait")).toBe(false);
  });

  it("unity_health_check wake:true passes through to editor.wake; verbose adds registry+sysInfo", async () => {
    h = await setup();
    const res = await h.callTool("unity_health_check", { wake: true });
    const body = jsonOf(res);
    expect(body.status).toBe("ok");
    expect(body.wake).toBe("ok");
    expect(body.registry).toBeUndefined();
    expect(h.mock.received.reqs.some((r) => r.method === "editor.wake")).toBe(true);

    const verbose = jsonOf(await h.callTool("unity_health_check", { verbose: true }));
    expect(verbose.registry).toBeDefined();
    expect(verbose.sysInfo).toBeDefined();
    expect(verbose.wake).toBeUndefined();
  });

  it("unity_health_check says when the window did not come to the front", async () => {
    let answer: unknown = { woke: true, foreground: false };
    h = await setup({ handlers: { "editor.wake": () => answer } });
    expect(jsonOf(await h.callTool("unity_health_check", { wake: true })).wake).toMatch(/behind the others/);
    answer = { woke: false, reason: "no window" };
    expect(jsonOf(await h.callTool("unity_health_check", { wake: true })).wake).toBe("not possible: no window");
  });

  // F-21 regression: sys.status answers on the plugin's transport thread, so
  // a frozen main thread still returns it - the verdict must come from
  // lastTickAgoMs (same 3000 ms threshold as the plugin's BUSY_MODAL
  // watchdog), not from the mere success of the probe.
  it("unity_health_check reports a stalled main thread as unresponsive", async () => {
    h = await setup({
      handlers: {
        "sys.status": () => ({
          compiling: false,
          playMode: false,
          lastTickAgoMs: 45361,
          jobs: { running: 0 },
          lease: {},
        }),
        "sys.info": () => {
          throw new MockPluginError("BUSY_MODAL", "editor main thread unresponsive", true);
        },
      },
    });
    const all = jsonOf(await h.callTool("unity_health_check", { verbose: true }));
    expect(all.status).toBe("unresponsive");
    expect(all.registry).toBeDefined();
    const body = jsonOf(await h.callTool("unity_health_check", {}));
    expect(body.status).toBe("unresponsive");
    expect(String(body.detail)).toContain("45361 ms");
    expect(String(body.detail)).toContain("3000 ms");
    const sys = body.sysStatus as Record<string, unknown>;
    expect(sys.lastTickAgoMs).toBe(45361);
    expect((body.server as Record<string, unknown>).version).toBeDefined();
  });

  it("unity_health_check wait:compile_idle waits until a silent main thread answers", async () => {
    let looks = 0;
    h = await setup({
      handlers: {
        "sys.status": () => {
          looks += 1;
          return { compiling: looks === 1, lastTickAgoMs: looks < 4 ? 3000 + looks * 500 : 12 };
        },
      },
    });
    const body = jsonOf(await h.callTool("unity_health_check", { wait: "compile_idle", timeout_s: 10 }));
    expect(body.status).toBe("ok");
    expect(body.waitedForCompile).toBe(true);
    expect(looks).toBe(4);
  });

  it("unity_health_check wait:compile_idle waits for play mode to begin", async () => {
    let looks = 0;
    h = await setup({
      handlers: { "sys.status": () => ({ playMode: (looks += 1) < 3 ? "changing" : "play", lastTickAgoMs: 12 }) },
    });
    const now = jsonOf(await h.callTool("unity_health_check", {}));
    expect(now.status).toBe("ok");
    const body = jsonOf(await h.callTool("unity_health_check", { wait: "compile_idle", timeout_s: 10 }));
    expect([body.status, looks]).toEqual(["ok", 3]);
    looks = -1000;
    const late = jsonOf(await h.callTool("unity_health_check", { wait: "compile_idle", timeout_s: 0.2 }));
    expect(late.status).toBe("changing_play_mode");
  });

  it("unity_health_check wait:compile_idle does not wait for a dialog", async () => {
    const dialog = { title: "Save scene?", buttons: ["Save", "Cancel"], kind: "human-only" };
    h = await setup({
      handlers: {
        "sys.status": () => ({ compiling: false, lastTickAgoMs: 45361 }),
        "sys.modal": () => ({ modal: dialog, modalCount: 1, modals: [dialog] }),
      },
    });
    const body = jsonOf(await h.callTool("unity_health_check", { wait: "compile_idle", timeout_s: 10 }));
    expect(body.status).toBe("unresponsive");
    expect(body.modal).toEqual(dialog);
    expect(body.waitedForCompile).toBeUndefined();
  });

  it("unity_health_check uses the full error count when Unity caps diagnostics", async () => {
    h = await setup({
      handlers: {
        "sys.status": () => ({ compiling: false, scriptsFailed: true, lastTickAgoMs: 12 }),
        "sys.compile.status": () => ({
          diagnostics: [{ severity: "error", text: "Broken.cs" }], errors: 215, warnings: 200, truncated: true,
        }),
      },
    });
    expect(jsonOf(await h.callTool("unity_health_check", {}))).toMatchObject({
      compileErrorCount: 215, compileErrors: ["Broken.cs"], diagnosticsTruncated: true,
    });
  });

  it("unity_health_check names the scripts that do not compile", async () => {
    const error = (n: number): Record<string, unknown> =>
      ({ file: `Assets/A${n}.cs`, line: n, col: 1, severity: "error", csCode: "CS0246", text: `Assets/A${n}.cs(${n},1): error CS0246` });
    let diagnostics = [{ ...error(0), severity: "warning", text: "only a warning" }, ...[1, 2, 3, 4, 5, 6].map(error)];
    h = await setup({
      handlers: {
        "sys.status": () => ({ compiling: false, scriptsFailed: true, lastTickAgoMs: 12 }),
        "sys.compile.status": () => ({ compiling: false, diagnostics }),
      },
    });
    const body = jsonOf(await h.callTool("unity_health_check", { wait: "compile_idle", timeout_s: 10 }));
    expect(body.status).toBe("compile_errors");
    expect(body.detail).toMatch(/do not compile[^]*script_switch_off/);
    expect(body.compileErrorCount).toBe(6);
    expect(body.compileErrors).toEqual([1, 2, 3, 4, 5].map((n) => error(n).text));

    // Without waiting, the question is only whether Unity is there.
    expect(jsonOf(await h.callTool("unity_health_check", {}))).toMatchObject({ status: "ok", compileErrorCount: 6 });

    diagnostics = [];
    const nameless = jsonOf(await h.callTool("unity_health_check", { wait: "compile_idle", timeout_s: 10 }));
    expect(nameless.detail).toContain("RequestScriptCompilation");
    expect(nameless.compileErrors).toBeUndefined();
  });

  it("a tool whose answer did not come in time says what to do next", async () => {
    h = await setup({ handlers: { "lease.status": () => new Promise(() => {}) } }, undefined, { defaultTimeoutMs: 300 });
    const text = textOf(await h.callTool("session_lease", { action: "status" }));
    expect(text).toMatch(/\[TIMEOUT\] request timed out[^]*unity_health_check \{wait:"compile_idle"\}/);
  });

  it("vrc_avatar_audit passes avatar/checks through", async () => {
    h = await setup();
    await h.callTool("vrc_avatar_audit", { avatar: "SampleAvatar", checks: ["physbones", "poly"] });
    const req = h.mock.received.reqs.find((r) => r.method === "vrc.avatarAudit");
    expect(req?.params).toEqual({ avatar: "SampleAvatar", checks: ["physbones", "poly"] });
  });

  it("find_recipe returns the full body for an exact name and a clear message when unbuilt", async () => {
    const recipesDir = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-recfix-"));
    try {
      fs.mkdirSync(path.join(recipesDir, "cat"), { recursive: true });
      fs.writeFileSync(
        path.join(recipesDir, "_index.json"),
        JSON.stringify([
          {
            name: "spin_cube",
            category: "cat",
            tags: ["demo"],
            description: "Spin a cube",
            path: "cat/spin_cube.md",
          },
        ]),
        "utf8",
      );
      fs.writeFileSync(path.join(recipesDir, "cat", "spin_cube.md"), "# spin_cube\nBody.\n", "utf8");

      h = await setup({}, recipesDir);
      const exact = await h.callTool("find_recipe", { query: "spin_cube" });
      expect(textOf(exact)).toBe("# spin_cube\nBody.\n");

      const ranked = jsonOf(await h.callTool("find_recipe", { query: "cube", names_only: true }));
      expect(ranked.totalMatches).toBe(1);

      // names_only wins over the exact-name body (was: full markdown anyway).
      const exactNames = jsonOf(
        await h.callTool("find_recipe", { query: "spin_cube", names_only: true }),
      );
      const results = exactNames.results as Array<Record<string, unknown>>;
      expect(results.map((r) => r.name)).toEqual(["spin_cube"]);
      expect(results[0]?.body).toBeUndefined();
      await h.cleanup();
      h = null;

      // Second harness with a recipes dir that has no index.
      h = await setup();
      const missing = jsonOf(await h.callTool("find_recipe", { query: "anything" }));
      expect(missing.available).toBe(false);
      expect(String(missing.message)).toContain("not built yet");
    } finally {
      fs.rmSync(recipesDir, { recursive: true, force: true });
    }
  });

  it("lists all 19 tools", async () => {
    h = await setup();
    const listed = await h.mcp.listTools();
    const names = listed.tools.map((t) => t.name).sort();
    expect(names).toEqual(
      [
        "asset_import",
        "camera_capture",
        "execute_editor_command",
        "find_recipe",
        "get_editor_state",
        "get_logs",
        "job_cancel",
        "job_status",
        "ndmf_bake_run",
        "native_dialog",
        "scene_query",
        "session_lease",
        "unity_editor",
        "unity_health_check",
        "vcc_project",
        "vpm_manage",
        "vrc_avatar_audit",
        "vrc_menu",
        "vrc_upload",
      ].sort(),
    );
    expect(names).toHaveLength(19);
  });

  it("exposes recipes as recipe:// resources", async () => {
    const recipesDir = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-recres-"));
    try {
      fs.mkdirSync(path.join(recipesDir, "cat"), { recursive: true });
      fs.writeFileSync(
        path.join(recipesDir, "_index.json"),
        JSON.stringify([
          {
            name: "spin_cube",
            category: "cat",
            tags: [],
            description: "Spin a cube",
            path: "cat/spin_cube.md",
          },
        ]),
        "utf8",
      );
      fs.writeFileSync(path.join(recipesDir, "cat", "spin_cube.md"), "# spin\n", "utf8");
      h = await setup({}, recipesDir);
      const templates = await h.mcp.listResourceTemplates();
      expect(templates.resourceTemplates.some((t) => t.uriTemplate.startsWith("recipe://"))).toBe(
        true,
      );
      const list = await h.mcp.listResources();
      const uri = list.resources.find((r) => r.name === "spin_cube")?.uri;
      expect(uri).toBe("recipe://cat/spin_cube");
      const read = await h.mcp.readResource({ uri: uri ?? "" });
      const first = read.contents[0];
      expect(first && "text" in first ? first.text : "").toBe("# spin\n");
    } finally {
      fs.rmSync(recipesDir, { recursive: true, force: true });
    }
  });
});
