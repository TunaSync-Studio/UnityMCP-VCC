// ProjectPool keeps a selector's meaning for the server session: an editor
// that quits removes its registry entry, so without this a bare name like
// "Avatar" (or "fox_neo01") silently re-resolved to "Avatar2"
// ("fox_neo01_jacket") while the meant editor restarted.
import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { afterEach, beforeEach, describe, expect, it } from "vitest";
import type { Config } from "../src/config.js";
import { resolveProject } from "../src/discovery.js";
import { UnityMcpError } from "../src/errors.js";
import { registryFileName } from "../src/protocol.js";
import { ProjectPool } from "../src/unity/pool.js";

/** Higher than any process id: an editor that has crashed. */
const CRASHED = 0x7ffffffc;

function writeEntry(
  dir: string,
  name: string,
  projectPath: string,
  projectName: string,
  pid: number = process.pid,
): string {
  const file = path.join(dir, name);
  fs.writeFileSync(
    file,
    JSON.stringify({
      schemaVersion: 1,
      port: 47700,
      projectPath,
      projectName,
      pid,
      unityVersion: "2022.3.22f1",
      pluginVersion: "2.6.9",
      protocolV: 1,
      startedAt: new Date().toISOString(),
    }),
    "utf8",
  );
  return file;
}

function codeOf(fn: () => unknown): string {
  try {
    fn();
  } catch (e) {
    return (e as UnityMcpError).code;
  }
  return "no error";
}

describe("ProjectPool selector meaning", () => {
  let tmp: string;
  let pool: ProjectPool;

  beforeEach(() => {
    tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-pool-"));
    const cfg: Config = { projectSelector: undefined, registryDir: tmp, defaultTimeoutMs: 5000 };
    pool = new ProjectPool(cfg);
  });

  afterEach(() => {
    pool.disposeAll();
    fs.rmSync(tmp, { recursive: true, force: true });
  });

  it("a blank selector cannot bypass a closed default or bind to the only open editor", () => {
    const cfg = { registryDir: tmp, projectSelector: "C:/Projects/Wanted", defaultTimeoutMs: 5000 };
    pool = new ProjectPool(cfg);
    writeEntry(tmp, "other.json", "C:/Projects/Other", "Other");
    expect(codeOf(() => pool.resolve())).toBe("PROJECT_NOT_FOUND");
    for (const sel of ["", " \t", "\u3000"]) {
      expect(codeOf(() => pool.resolve(sel))).toBe("PROJECT_NOT_FOUND");
      expect(codeOf(() => resolveProject(cfg, sel))).toBe("PROJECT_NOT_FOUND");
    }
    expect(pool.resolve("Other").entry.projectName).toBe("Other");
  });

  it("a bare name keeps meaning its project while that editor restarts", () => {
    const a = writeEntry(tmp, "a.json", "C:/VRChat/fox_neo01", "fox_neo01");
    writeEntry(tmp, "b.json", "C:/VRChat/fox_neo01_jacket", "fox_neo01_jacket");
    expect(pool.resolve("fox_neo01").entry.projectName).toBe("fox_neo01");
    fs.rmSync(a); // the editor quit: its registry entry is gone
    const err = (() => {
      try {
        pool.resolve("fox_neo01");
      } catch (e) {
        return e as UnityMcpError;
      }
      return null;
    })();
    expect(err?.code).toBe("PROJECT_NOT_FOUND");
    expect(err?.message).toContain("C:/VRChat/fox_neo01");
    // The other project is still reachable by its own name.
    expect(pool.resolve("fox_neo01_jacket").entry.projectName).toBe("fox_neo01_jacket");
    // The editor comes back: the selector resolves to it again.
    writeEntry(tmp, "a.json", "C:/VRChat/fox_neo01", "fox_neo01");
    expect(pool.resolve("FOX_NEO01").entry.projectName).toBe("fox_neo01");
  });

  it("never guesses or pins a project when a registry file cannot be read", () => {
    writeEntry(tmp, "b.json", "C:/P/Avatar2", "Avatar2");
    const name = registryFileName("C:/P/Avatar");
    const file = path.join(tmp, name);
    fs.mkdirSync(file); // fails readFileSync even on a machine that ignores file permissions
    expect(codeOf(() => pool.resolve("Avatar"))).toBe("PROJECT_AMBIGUOUS");
    expect(codeOf(() => pool.resolve())).toBe("PROJECT_AMBIGUOUS");
    expect(pool.resolve("C:/P/Avatar2").entry.projectName).toBe("Avatar2");
    fs.rmdirSync(file);
    writeEntry(tmp, name, "C:/P/Avatar", "Avatar");
    expect(pool.resolve("Avatar").entry.projectName).toBe("Avatar");
  });

  it("a damaged registry file, as a crash of the PC can leave, blocks nothing", () => {
    writeEntry(tmp, "b.json", "C:/P/Avatar2", "Avatar2");
    fs.writeFileSync(path.join(tmp, registryFileName("C:/P/Avatar")), "");
    expect(pool.resolve("Avatar").entry.projectName).toBe("Avatar2");
    expect(pool.resolve().entry.projectName).toBe("Avatar2");
  });

  it("checks for an unreadable rival even for a remembered fragment", () => {
    writeEntry(tmp, "b.json", "C:/P/Avatar2", "Avatar2");
    expect(pool.resolve("Avatar").entry.projectName).toBe("Avatar2");
    fs.mkdirSync(path.join(tmp, registryFileName("C:/P/Avatar")));
    expect(codeOf(() => pool.resolve("Avatar"))).toBe("PROJECT_AMBIGUOUS");
  });

  it("a fragment keeps meaning the project it first matched", () => {
    const a = writeEntry(tmp, "a.json", "C:/VRChat/fox_neo01", "fox_neo01");
    expect(pool.resolve("fox").entry.projectName).toBe("fox_neo01");
    fs.rmSync(a);
    writeEntry(tmp, "b.json", "C:/VRChat/fox_neo01_jacket", "fox_neo01_jacket");
    expect(codeOf(() => pool.resolve("fox"))).toBe("PROJECT_NOT_FOUND");
  });

  it("a fragment is asked about once a project of exactly that name opens", () => {
    writeEntry(tmp, "a.json", "C:/VRChat/Avatar2", "Avatar2");
    expect(pool.resolve("Avatar").entry.projectName).toBe("Avatar2"); // the only one there was
    const b = writeEntry(tmp, "b.json", "C:/VRChat/Avatar", "Avatar");
    expect(codeOf(() => pool.resolve("Avatar"))).toBe("PROJECT_AMBIGUOUS");
    expect(pool.resolve("C:/VRChat/Avatar").entry.projectName).toBe("Avatar");
    expect(pool.resolve("C:/VRChat/Avatar2").entry.projectName).toBe("Avatar2");
    fs.rmSync(b); // closed: what was meant for it must not run in Avatar2
    expect(codeOf(() => pool.resolve("Avatar"))).toBe("PROJECT_AMBIGUOUS");
    expect(pool.resolve("C:/VRChat/Avatar2").entry.projectName).toBe("Avatar2");
  });

  it("a fragment is asked about as well when the project of that name has crashed at once", () => {
    writeEntry(tmp, "a.json", "C:/VRChat/Avatar2", "Avatar2");
    expect(pool.resolve("Avatar").entry.projectName).toBe("Avatar2");
    writeEntry(tmp, "b.json", "C:/VRChat/Avatar", "Avatar", CRASHED);
    expect(codeOf(() => pool.resolve("Avatar"))).toBe("PROJECT_AMBIGUOUS");
  });

  it("the ids of the log messages go on when a project gets a new client", () => {
    writeEntry(tmp, "a.json", "C:/P/One", "One");
    const first = pool.resolve("One");
    first.logs.push({ level: "error", message: "before the restart" });
    const { lastId } = first.logs;
    first.client.dispose();
    const second = pool.resolve("One");
    expect(second.client).not.toBe(first.client);
    expect(second.logs.query()).toEqual([]);
    second.logs.push({ level: "error", message: "after it" });
    expect(second.logs.query({ sinceId: lastId }).map((e) => e.message)).toEqual(["after it"]);
  });

  it("no selector is not remembered: it follows the single running editor", () => {
    const a = writeEntry(tmp, "a.json", "C:/P/One", "One");
    expect(pool.resolve().entry.projectName).toBe("One");
    fs.rmSync(a);
    writeEntry(tmp, "b.json", "C:/P/Two", "Two");
    expect(pool.resolve().entry.projectName).toBe("Two");
  });
});
