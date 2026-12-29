import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { registerInVcc } from "../src/vcc.js";

// Use real files, with a writable namespace to interleave a second writer.
vi.mock("node:fs", async (load) => ({ ...await load<typeof import("node:fs")>() }));

let tmp: string;
let settings: string;
const read = () => JSON.parse(fs.readFileSync(settings, "utf8"));

beforeEach(() => {
  tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-register-"));
  settings = path.join(tmp, "settings.json");
  fs.writeFileSync(settings, '{"userProjects":["X"]}');
});

afterEach(() => {
  vi.restoreAllMocks();
  fs.rmSync(tmp, { recursive: true, force: true });
});

it("keeps both registrations when one writer finishes while the other is staging", () => {
  const copy = fs.copyFileSync;
  const renames = vi.spyOn(fs, "renameSync");
  let competing: boolean | undefined;
  vi.spyOn(fs, "copyFileSync").mockImplementationOnce((...args) => {
    copy(...args);
    competing = registerInVcc("B", settings).registered;
  });
  expect(registerInVcc("A", settings).registered).toBe(true);
  expect(competing).toBe(true);
  expect(read().userProjects).toEqual(["A", "B", "X"]);
  expect(new Set(renames.mock.calls.map(([from]) => from)).size).toBe(2);
  expect(fs.readdirSync(tmp).sort()).toEqual(["settings.json", "settings.json.bak-unity-mcp"]);
});

it("ignores a previous writer's leftover file and retries with all of VCC's changes", () => {
  const stale = settings + ".tmp-unity-mcp";
  fs.writeFileSync(stale, "interrupted");
  const write = fs.writeFileSync;
  vi.spyOn(fs, "writeFileSync").mockImplementationOnce((...args) => {
    write(...args);
    write(settings, '{"userProjects":["external"],"extra":123}');
  });
  expect(registerInVcc("C", settings).registered).toBe(true);
  expect(read()).toEqual({ userProjects: ["C", "external"], extra: 123 });
  expect(fs.readFileSync(stale, "utf8")).toBe("interrupted");
});

it("retries against VCC's new settings even when both versions have a BOM", () => {
  const write = fs.writeFileSync;
  write(settings, '\uFEFF{"userProjects":["X"]}');
  const latest = '\uFEFF{"userProjects":["新規","X"],"extra":123}';
  vi.spyOn(fs, "writeFileSync").mockImplementationOnce((...args) => {
    write(...args);
    write(settings, latest);
  });
  expect(registerInVcc("A", settings).registered).toBe(true);
  expect(read()).toEqual({ userProjects: ["A", "新規", "X"], extra: 123 });
  expect(fs.readFileSync(settings + ".bak-unity-mcp", "utf8")).toBe(latest);
});

it("stops after three conflicting writes and says how to add the existing project", () => {
  const write = fs.writeFileSync;
  let changes = 0;
  vi.spyOn(fs, "writeFileSync").mockImplementation((...args) => {
    write(...args);
    write(settings, JSON.stringify({ userProjects: ["X"], changes: ++changes }));
  });
  const result = registerInVcc("D", settings);
  expect(result.registered).toBe(false);
  expect(result.reason).toMatch(/add this project in VCC \(Add Existing Project\)/i);
  expect(changes).toBe(3);
  expect(read()).toEqual({ userProjects: ["X"], changes: 3 });
  expect(fs.readdirSync(tmp).sort()).toEqual(["settings.json", "settings.json.bak-unity-mcp"]);
});
