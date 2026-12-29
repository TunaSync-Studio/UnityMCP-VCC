// Wave-1 coverage for the MCP completeness roadmap (2026-08-09 design doc):
// P1-1 vpm upgrade mapping, P1-2 derived-cache clean + editor liveness gate.
// The P0 items live plugin-side; their wire additions are exercised by the
// existing eval/tool tests plus Unity EditMode coverage.
import { afterEach, describe, expect, it, vi } from "vitest";
import { spawn } from "node:child_process";
import { once } from "node:events";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { windowsProgram } from "../src/config.js";
import {
  cleanDerivedLibrary,
  editorOpenOn,
  findUnityPidByProject,
  isAllowedNativeDialogButton,
  pickUnityEditorPid,
  readEditorRegistry,
  unityLockHeld,
  vpmActionSpec,
} from "../src/vcc.js";

describe("native dialog click guard", () => {
  it("permits only the exact affirmative OK label", () => {
    expect(isAllowedNativeDialogButton("OK")).toBe(true);
    expect(isAllowedNativeDialogButton("&OK")).toBe(true);
    expect(isAllowedNativeDialogButton("Cancel")).toBe(false);
    expect(isAllowedNativeDialogButton("Yes")).toBe(false);
    expect(isAllowedNativeDialogButton("Discard")).toBe(false);
    expect(isAllowedNativeDialogButton("ok")).toBe(false);
  });
});

describe("programs of Windows", () => {
  it("are started by their full path, never from the current folder", () => {
    for (const name of ["powershell", "tasklist", "taskkill"] as const) {
      expect(path.win32.isAbsolute(windowsProgram(name))).toBe(true);
      if (process.platform === "win32") expect(fs.existsSync(windowsProgram(name))).toBe(true);
    }
    for (const file of ["vcc.ts", "discovery.ts"]) {
      const source = fs.readFileSync(path.join(import.meta.dirname, "../src", file), "utf8");
      expect(source).not.toMatch(/spawn(Sync)?\(\s*"(powershell|tasklist|taskkill)|\["tasklist"/);
    }
  });
});

describe("vpm upgrade spec (P1-1)", () => {
  it("upgrades everything in the project without a package", () => {
    const s = vpmActionSpec("upgrade", { project: "C:/proj" });
    expect(s.args).toEqual(["upgrade", "--project", "C:/proj", "-y"]);
    expect(s.write).toBe(true);
    expect(s.json).toBe(false);
  });

  it("upgrades a single package to an explicit version", () => {
    const s = vpmActionSpec("upgrade", {
      project: "C:/proj",
      package: "com.x.y",
      version: "1.2.3",
    });
    expect(s.args).toEqual(["upgrade", "--project", "C:/proj", "com.x.y", "1.2.3", "-y"]);
  });

  it("requires a project", () => {
    expect(() => vpmActionSpec("upgrade", {})).toThrow(/project/);
  });

  it("refuses a version or prerelease without a package: every package would be upgraded", () => {
    for (const extra of [{ version: "1.2.3" }, { prerelease: true }]) {
      expect(() => vpmActionSpec("upgrade", { project: "C:/proj", ...extra })).toThrow(
        /need 'package'/,
      );
    }
  });
});

describe("derived library clean (P1-2)", () => {
  it("removes Bee and ScriptAssemblies but never PackageCache", async () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-clean-"));
    try {
      for (const d of ["Bee", "ScriptAssemblies", "PackageCache"]) {
        fs.mkdirSync(path.join(tmp, "Library", d), { recursive: true });
        fs.writeFileSync(path.join(tmp, "Library", d, "x.bin"), "x");
      }
      const out = await cleanDerivedLibrary(tmp);
      expect(out.cleaned.sort()).toEqual(["Library/Bee", "Library/ScriptAssemblies"]);
      expect(fs.existsSync(path.join(tmp, "Library", "PackageCache"))).toBe(true);
      expect(fs.existsSync(path.join(tmp, "Library", "Bee"))).toBe(false);
      expect(fs.existsSync(path.join(tmp, "Library", "ScriptAssemblies"))).toBe(false);
    } finally {
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("reports absent targets instead of failing", async () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-clean2-"));
    try {
      const out = await cleanDerivedLibrary(tmp);
      expect(out.cleaned).toEqual([]);
      expect(out.absent.sort()).toEqual(["Library/Bee", "Library/ScriptAssemblies"]);
    } finally {
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });
});

describe("editor liveness gate (P1-2)", () => {
  const saved = process.env.UNITY_MCP_REGISTRY_DIR;
  afterEach(() => {
    if (saved === undefined) delete process.env.UNITY_MCP_REGISTRY_DIR;
    else process.env.UNITY_MCP_REGISTRY_DIR = saved;
  });

  it("stops cleanup when Unity starts between folder removals", async () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-clean-start-"));
    try {
      process.env.UNITY_MCP_REGISTRY_DIR = tmp;
      const bee = path.join(tmp, "Library", "Bee");
      const scripts = path.join(tmp, "Library", "ScriptAssemblies");
      fs.mkdirSync(bee, { recursive: true });
      fs.mkdirSync(scripts);
      fs.writeFileSync(path.join(scripts, "keep.dll"), "live");
      const remove = fs.promises.rm;
      const removals = vi.spyOn(fs.promises, "rm").mockImplementationOnce(async (target, options) => {
        await remove(target, options);
        fs.writeFileSync(path.join(tmp, "live.json"), JSON.stringify({ projectPath: tmp, pid: process.pid }));
      });
      expect(await cleanDerivedLibrary(tmp)).toMatchObject({ cleaned: ["Library/Bee"], skipped: true });
      expect(removals).toHaveBeenCalledTimes(1);
      expect(removals).toHaveBeenCalledWith(bee, { recursive: true, force: true, maxRetries: 10, retryDelay: 250 });
      expect(fs.readFileSync(path.join(scripts, "keep.dll"), "utf8")).toBe("live");
    } finally {
      vi.restoreAllMocks();
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("leaves a locked cache at its original path so the next cleanup can find it", async () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-clean-lock-"));
    try {
      process.env.UNITY_MCP_REGISTRY_DIR = tmp;
      const bee = path.join(tmp, "Library", "Bee");
      fs.mkdirSync(bee, { recursive: true });
      vi.spyOn(fs.promises, "rm").mockRejectedValueOnce(new Error("locked"));
      await expect(cleanDerivedLibrary(tmp)).rejects.toThrow("locked");
      expect(fs.readdirSync(path.dirname(bee))).toEqual(["Bee"]);
      expect((await cleanDerivedLibrary(tmp)).cleaned).toEqual(["Library/Bee"]);
    } finally {
      vi.restoreAllMocks();
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("flags a live pid, ignores dead pids and corrupt entries, matches paths loosely", () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-reg-"));
    try {
      process.env.UNITY_MCP_REGISTRY_DIR = tmp;
      fs.writeFileSync(path.join(tmp, "corrupt.json"), "{nope");
      fs.writeFileSync(
        path.join(tmp, "dead.json"),
        JSON.stringify({ projectPath: "C:/proj", pid: 999_999_999 }),
      );
      expect(editorOpenOn("C:/proj").open).toBe(false);

      fs.writeFileSync(
        path.join(tmp, "live.json"),
        JSON.stringify({ projectPath: "c:\\PROJ\\", pid: process.pid }),
      );
      const res = editorOpenOn("C:/proj");
      expect(res.open).toBe(true);
      expect(res.pid).toBe(process.pid);
    } finally {
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("answers closed when the registry directory does not exist", () => {
    process.env.UNITY_MCP_REGISTRY_DIR = path.join(os.tmpdir(), "unitymcp-no-such-dir");
    expect(editorOpenOn("C:/proj").open).toBe(false);
  });
});

describe("UnityLockfile stage (F-1, 2.6.1)", () => {
  const saved = process.env.UNITY_MCP_REGISTRY_DIR;
  afterEach(() => {
    if (saved === undefined) delete process.env.UNITY_MCP_REGISTRY_DIR;
    else process.env.UNITY_MCP_REGISTRY_DIR = saved;
  });

  it.skipIf(process.platform === "win32")("reports open via Temp/UnityLockfile when the registry has no entry (Safe Mode case)", () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-lock-"));
    try {
      const proj = path.join(tmp, "Proj");
      fs.mkdirSync(path.join(proj, "Temp"), { recursive: true });
      fs.writeFileSync(path.join(proj, "Temp", "UnityLockfile"), "");
      process.env.UNITY_MCP_REGISTRY_DIR = path.join(tmp, "no-registry");
      expect(unityLockHeld(proj)).toBe(true);
      const res = editorOpenOn(proj);
      expect(res.open).toBe(true);
      expect(res.source).toBe("lockfile");
      expect(res.pid).toBeUndefined();
    } finally {
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it.skipIf(process.platform !== "win32")("tells a held lock from one that a crash left behind", async () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-lock4-"));
    const lock = path.join(tmp, "Temp", "UnityLockfile");
    fs.mkdirSync(path.dirname(lock));
    fs.writeFileSync(lock, "");
    expect(unityLockHeld(tmp)).toBe(false);
    const unity = spawn(windowsProgram("powershell"), [
      "-NoProfile",
      "-Command",
      `$f = [IO.File]::Open('${lock}', 'Open', 'ReadWrite', 'None'); 'held'; Start-Sleep 60`,
    ]);
    try {
      await once(unity.stdout, "data");
      expect(unityLockHeld(tmp)).toBe(true);
      expect(editorOpenOn(tmp)).toEqual({ open: true, source: "lockfile" });
    } finally {
      unity.kill();
      await once(unity, "close");
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("prefers the registry answer (with pid) when both signals exist", () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-lock2-"));
    try {
      const proj = path.join(tmp, "Proj");
      fs.mkdirSync(path.join(proj, "Temp"), { recursive: true });
      fs.writeFileSync(path.join(proj, "Temp", "UnityLockfile"), "");
      const reg = path.join(tmp, "registry");
      fs.mkdirSync(reg);
      fs.writeFileSync(
        path.join(reg, "live.json"),
        JSON.stringify({ projectPath: proj, pid: process.pid }),
      );
      process.env.UNITY_MCP_REGISTRY_DIR = reg;
      const res = editorOpenOn(proj);
      expect(res.open).toBe(true);
      expect(res.source).toBe("registry");
      expect(res.pid).toBe(process.pid);
    } finally {
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("stays closed when neither registry nor lockfile exists", () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-lock3-"));
    try {
      const proj = path.join(tmp, "Proj");
      fs.mkdirSync(proj, { recursive: true });
      process.env.UNITY_MCP_REGISTRY_DIR = path.join(tmp, "no-registry");
      expect(unityLockHeld(proj)).toBe(false);
      expect(editorOpenOn(proj).open).toBe(false);
    } finally {
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("OS scan returns undefined for a project no Unity process has open", async () => {
    expect(await findUnityPidByProject("Z:/no/such/unitymcp-f1-project")).toBeUndefined();
  });
});

describe("OS-scan editor pick (F-7, 2.6.3)", () => {
  // Shape observed in the field: the editor plus two AssetImportWorkers,
  // all Unity.exe, all with the same -projectPath (slash style varies).
  const FIELD = [
    { pid: 91_748, cmd: '"C:\\U\\Unity.exe"  -projectPath "C:\\Projects\\Avatar Project"' },
    {
      pid: 69_912,
      cmd: '"C:\\U\\Unity.exe" -adb2 -batchMode -name AssetImportWorker0 -projectPath "C:/Projects/Avatar Project"',
    },
    {
      pid: 90_632,
      cmd: '"C:\\U\\Unity.exe" -adb2 -batchMode -name AssetImportWorker1 -projectPath "C:/Projects/Avatar Project"',
    },
  ];

  it("picks the interactive editor, never an AssetImportWorker", () => {
    expect(pickUnityEditorPid(FIELD, "C:\\Projects\\Avatar Project")).toBe(91_748);
    expect(pickUnityEditorPid(FIELD, "C:/Projects/Avatar Project")).toBe(91_748);
  });

  it("does not match a path-prefix sibling project", () => {
    const lines = [
      { pid: 11, cmd: 'Unity.exe -projectPath "C:\\proj\\avatar_v01_jacket"' },
      { pid: 22, cmd: 'Unity.exe -projectPath "C:\\proj\\avatar_v01"' },
    ];
    expect(pickUnityEditorPid(lines, "C:/proj/avatar_v01")).toBe(22);
    expect(
      pickUnityEditorPid([lines[0] as { pid: number; cmd: string }], "C:/proj/avatar_v01"),
    ).toBeUndefined();
  });

  it("returns nothing when several interactive editors match (ambiguous)", () => {
    const lines = [
      { pid: 1, cmd: 'Unity.exe -projectPath "C:\\proj\\a"' },
      { pid: 2, cmd: 'Unity.exe -projectPath "C:\\proj\\a"' },
    ];
    expect(pickUnityEditorPid(lines, "C:/proj/a")).toBeUndefined();
  });

  it("handles unquoted -projectPath values", () => {
    const lines = [{ pid: 7, cmd: "Unity.exe -projectPath C:/proj/nospace -other x" }];
    expect(pickUnityEditorPid(lines, "C:\\proj\\nospace")).toBe(7);
    // Unity Hub quotes a path with a space, but not one with a full-width space.
    const wide = [{ pid: 8, cmd: "Unity.exe -projectPath C:\\VRChat\\私の\u3000アバター -useHub" }];
    expect(pickUnityEditorPid(wide, "C:/VRChat/私の\u3000アバター")).toBe(8);
  });
});

describe("editor registry reads (P1-3)", () => {
  const savedReg = process.env.UNITY_MCP_REGISTRY_DIR;
  afterEach(() => {
    if (savedReg === undefined) delete process.env.UNITY_MCP_REGISTRY_DIR;
    else process.env.UNITY_MCP_REGISTRY_DIR = savedReg;
  });

  it("lists registry entries with liveness and skips corrupt files", () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "unitymcp-reg2-"));
    try {
      process.env.UNITY_MCP_REGISTRY_DIR = tmp;
      fs.writeFileSync(path.join(tmp, "corrupt.json"), "{nope");
      fs.writeFileSync(
        path.join(tmp, "live.json"),
        JSON.stringify({ projectPath: "C:/a", projectName: "a", pid: process.pid, port: 47701 }),
      );
      fs.writeFileSync(
        path.join(tmp, "dead.json"),
        JSON.stringify({ projectPath: "C:/b", pid: 999_999_999 }),
      );
      const entries = readEditorRegistry();
      expect(entries).toHaveLength(2);
      const live = entries.find((e) => e.projectPath === "C:/a");
      const dead = entries.find((e) => e.projectPath === "C:/b");
      expect(live?.alive).toBe(true);
      expect(live?.port).toBe(47701);
      expect(dead?.alive).toBe(false);
    } finally {
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });
});
