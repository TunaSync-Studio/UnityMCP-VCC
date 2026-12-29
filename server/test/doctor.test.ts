import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { describe, expect, it } from "vitest";
import { buildDoctorReport, doctorResult, nodeWarning, type DoctorDeps } from "../src/doctor.js";
import type { Config } from "../src/config.js";
import type { DiscoveredProject } from "../src/discovery.js";
import type { OpenEditor } from "../src/openEditors.js";
import { preferredPort } from "../src/protocol.js";
import { listProjects } from "../src/vcc.js";

const cfg: Config = {
  projectSelector: undefined,
  registryDir: "C:/private/registry",
  defaultTimeoutMs: 60_000,
};

function deps(overrides: Partial<DoctorDeps> = {}): DoctorDeps {
  return {
    cfg,
    nodeVersion: "v22.0.0",
    recipes: {
      available: true,
      count: 412,
      baseDir: "C:/private/recipes",
      unavailableMessage: () => "private path",
    },
    scan: () => [],
    probeHealth: async () => ({ status: "ok", projectName: "MyAvatar", pluginVersion: "2.5.0" }),
    vccProjects: { settingsPath: "C:/private/settings.json", projects: [] },
    vrcGetPath: null,
    now: () => new Date("2026-08-09T00:00:00.000Z"),
    ...overrides,
  };
}

function liveProject(): DiscoveredProject {
  return {
    file: "C:/private/registry/abc.json",
    mtimeMs: Date.now(),
    alive: true,
    entry: {
      schemaVersion: 1,
      protocolV: 1,
      port: 47700,
      projectPath: "C:/private/MyAvatar",
      projectName: "MyAvatar",
      pid: 123,
      unityVersion: "2022.3.22f1",
      pluginVersion: "2.5.0",
      startedAt: "2026-08-09T00:00:00Z",
      token: "must-not-leak",
    },
  };
}

describe("doctor", () => {
  it("distinguishes missing or unreadable VCC settings from an empty list", async () => {
    const tmp = fs.mkdtempSync(path.join(os.tmpdir(), "private-vcc-"));
    const settings = path.join(tmp, "settings.json");
    const check = async (file: string) => {
      const report = await buildDoctorReport(deps({ vccProjects: listProjects(file) }));
      expect(report.ok).toBe(true);
      return report.checks.find((c) => c.id === "vcc")!;
    };
    try {
      const missing = await check(settings);
      const unreadable = await check(tmp); // a directory, not a file
      fs.writeFileSync(settings, "{");
      const broken = await check(settings);
      for (const vcc of [missing, unreadable, broken]) {
        expect(vcc.status).toBe("warn");
        expect(vcc.message).toContain("unknown");
        expect(vcc).not.toHaveProperty("detail.known");
        expect(JSON.stringify(vcc)).not.toMatch(/No VCC projects|private-vcc-/);
      }
      expect(missing.message).toContain("UNITY_MCP_VCC_SETTINGS");
      expect(unreadable.message).toContain("permissions");
      expect(broken.message).toContain("could not be parsed");
      fs.writeFileSync(settings, '{"userProjects":[]}');
      const empty = await check(settings);
      expect(empty.message).toContain("No VCC projects");
      expect(empty.detail).toMatchObject({ known: 0 });
    } finally {
      fs.rmSync(tmp, { recursive: true, force: true });
    }
  });

  it("treats missing optional Unity, VCC and vrc-get as warnings", async () => {
    const report = await buildDoctorReport(deps());
    expect(report.ok).toBe(true);
    expect(report.summary.fail).toBe(0);
    expect(doctorResult(report)).toContain("warnings");
    expect(doctorResult(report)).not.toContain("ready");
    expect(report.checks.find((check) => check.id === "unity")?.status).toBe("warn");
  });

  it("says what an open editor is missing, without naming its project", async () => {
    const openEditors = async (): Promise<OpenEditor[]> => [
      { pid: 9, project: "C:/private/MyAvatar", missing: "not enabled for this project yet" },
    ];
    const unity = async (verbose: boolean): Promise<string> =>
      JSON.stringify((await buildDoctorReport(deps({ openEditors }), { verbose })).checks.find((c) => c.id === "unity"));
    expect(await unity(false)).toContain("Unity is open but not connected: not enabled for this project yet.");
    expect(await unity(false)).not.toContain("MyAvatar");
    expect(await unity(true)).toContain("C:/private/MyAvatar");
    const unread = await buildDoctorReport(deps({ openEditors: async () => null }));
    expect(unread.checks.find((c) => c.id === "unity")?.message).toContain("could not be listed");
  });

  it("names the vrc-get version when it can be asked", async () => {
    const message = async (vrcGetVersion: string | null): Promise<string | undefined> =>
      (await buildDoctorReport(deps({ vrcGetPath: "C:/x/vrc-get.exe", vrcGetVersion }))).checks.find(
        (c) => c.id === "vrc-get",
      )?.message;
    expect(await message("vrc-get 1.9.3")).toContain("vrc-get 1.9.3 is available");
    expect(await message(null)).toContain("vrc-get is available");
  });

  it("checks the engines floor (>=20.19), not just the major", async () => {
    const status = async (nodeVersion: string): Promise<string | undefined> =>
      (await buildDoctorReport(deps({ nodeVersion }))).checks.find((c) => c.id === "node")?.status;
    expect(nodeWarning("v20.18.3")).toMatch(/unsupported.*20\.19.*restart/);
    expect(nodeWarning("v20.19.0")).toBeUndefined();
    expect(await status("v20.18.3")).toBe("fail");
    expect(await status("v20.19.0")).toBe("pass");
    expect(await status("v21.0.0")).toBe("pass");
    expect(await status("v24.1.0")).toBe("pass");
  });

  it("fails an unsupported Node runtime", async () => {
    const report = await buildDoctorReport(deps({ nodeVersion: "v18.20.0" }));
    expect(report.ok).toBe(false);
    expect(report.checks.find((check) => check.id === "node")?.status).toBe("fail");
  });

  it("checks the default selector even when a different editor answers", async () => {
    const check = async (projectSelector: string, scan = () => [liveProject()]) => {
      const report = await buildDoctorReport(deps({ cfg: { ...cfg, projectSelector }, scan }));
      const project = report.checks.find((c) => c.id === "project");
      expect(JSON.stringify(project)).not.toMatch(/MyAvatar|private|間違い/);
      return project?.status;
    };
    expect(await check("MyAvatar")).toBe("pass");
    expect(await check("C:/private/間違い")).toBe("warn");
    expect(await check("MyAvatar", () => [])).toBe("warn");
    expect(await check("MyAvatar", () => [liveProject(), liveProject()])).toBe("warn");
    const blank = await buildDoctorReport(deps({ cfg: { ...cfg, projectSelector: "  " } }));
    expect(blank.checks.some((c) => c.id === "project")).toBe(false);
  });

  it("never credits a missing or closed project for a healthy sibling", async () => {
    const sibling = liveProject();
    Object.assign(sibling.entry, { projectPath: "C:/private/MyAvatar2", projectName: "MyAvatar2", pid: 456 });
    const closed: DiscoveredProject = { ...liveProject(), alive: false, reason: "pid_dead" };
    for (const projectSelector of ["MyAvatar", "C:/private/MyAvatar"]) {
      const report = await buildDoctorReport(deps({
        cfg: { ...cfg, projectSelector },
        scan: () => projectSelector === "MyAvatar" ? [closed, sibling] : [sibling],
        probeHealth: async () => ({ status: "ok", projectName: "MyAvatar2" }),
      }));
      expect(report.checks.find((c) => c.id === "project")?.status).toBe("warn");
      expect(JSON.stringify(report)).not.toContain("MyAvatar");
    }
  });

  it("probes live Unity and omits token and paths by default", async () => {
    const project = liveProject();
    const report = await buildDoctorReport(deps({ scan: () => [project] }));
    expect(report.ok).toBe(true);
    const json = JSON.stringify(report);
    expect(json).not.toContain("MyAvatar");
    expect(json).not.toContain("must-not-leak");
    expect(json).not.toContain("C:/private/MyAvatar");
    expect(json).not.toContain("C:/private/registry");
  });

  it("asks each port once and credits only the editor that answered during a reload", async () => {
    const a = liveProject();
    const b = liveProject();
    Object.assign(a.entry, { projectPath: "C:/P/Avatar", projectName: "Avatar" });
    Object.assign(b.entry, { projectPath: "C:/P/Fox39", projectName: "Fox39", pid: 456 });
    a.entry.port = preferredPort(a.entry.projectPath);
    b.entry.port = preferredPort(b.entry.projectPath);
    expect(a.entry.port).toBe(b.entry.port);
    const copy = liveProject();
    Object.assign(copy.entry, { projectPath: "C:/Copy/Fox39", projectName: "Fox39", pid: 789, port: b.entry.port + 1 });
    const ports: number[] = [];
    const report = await buildDoctorReport(deps({
      cfg: { ...cfg, projectSelector: a.entry.projectPath },
      scan: () => [a, copy, b],
      probeHealth: async (port) => {
        ports.push(port);
        return { status: "ok", projectName: "Fox39", pluginVersion: port === b.entry.port ? "2.7.0" : "2.6.10" };
      },
    }));
    expect(ports.sort()).toEqual([a.entry.port, copy.entry.port]);
    expect(report.checks.find((c) => c.id === "project")?.status).toBe("warn");
    const unity = report.checks.find((c) => c.id === "unity");
    expect(unity?.status).toBe("fail");
    expect(unity?.message).toMatch(/another.*port.*reload.*again/i);
    expect(JSON.stringify(unity)).not.toMatch(/Avatar|Fox39|must-not-leak/);
    expect(unity?.detail).toMatchObject({ live: [
      { pid: 123, responsive: false, pluginVersion: "2.5.0", error: expect.stringMatching(/port.*reload/i) },
      { pid: 789, responsive: true, pluginVersion: "2.6.10" },
      { pid: 456, responsive: true, pluginVersion: "2.7.0" },
    ] });
  });

  it("cannot tell which copy answered when both have the same name and port", async () => {
    const copy = liveProject();
    Object.assign(copy.entry, { projectPath: "C:/Copy/MyAvatar", pid: 456 });
    let probes = 0;
    const report = await buildDoctorReport(deps({
      cfg: { ...cfg, projectSelector: copy.entry.projectPath },
      scan: () => [liveProject(), copy],
      probeHealth: async () => {
        probes++;
        return { status: "ok", projectName: "MyAvatar" };
      },
    }));
    expect(probes).toBe(1);
    expect(report.checks.find((c) => c.id === "project")?.status).toBe("warn");
    const unity = report.checks.find((c) => c.id === "unity");
    expect(unity?.message).toMatch(/cannot tell.*again/i);
    expect(unity?.detail).toMatchObject({ live: [
      { responsive: null, unresolved: true },
      { responsive: null, unresolved: true },
    ] });
    expect(JSON.stringify(unity)).not.toContain("MyAvatar");
  });

  it("cannot identify an unnamed reply even with a single entry", async () => {
    for (const projectName of [undefined, "", "  "]) {
      const report = await buildDoctorReport(deps({
        scan: () => [liveProject()],
        probeHealth: async () => ({ status: "ok", projectName }),
      }));
      const unity = report.checks.find((c) => c.id === "unity");
      expect(unity?.message).toMatch(/cannot tell.*again/i);
      expect(unity?.detail).toMatchObject({ live: [{ responsive: null, unresolved: true }] });
    }
  });

  it("rejects health from a different editor on a single registered port", async () => {
    const report = await buildDoctorReport(deps({
      scan: () => [liveProject()],
      probeHealth: async () => ({ status: "ok", projectName: "AnotherProject" }),
    }));
    expect(report.ok).toBe(false);
    expect(JSON.stringify(report)).not.toContain("AnotherProject");
  });

  it("fails when a live registry entry does not answer health", async () => {
    const report = await buildDoctorReport(
      deps({
        scan: () => [liveProject()],
        probeHealth: async () => {
          throw new Error("connection refused");
        },
      }),
    );
    expect(report.ok).toBe(false);
    expect(report.checks.find((check) => check.id === "unity")?.status).toBe("fail");
  });

  it("says that a blocked editor is open, and what may block it", async () => {
    const blocked: DiscoveredProject = { ...liveProject(), alive: false, reason: "unresponsive" };
    const openEditors = async (): Promise<OpenEditor[]> => {
      throw new Error("not asked: this editor is known");
    };
    const ports: number[] = [];
    const report = await buildDoctorReport(deps({
      cfg: { ...cfg, projectSelector: "MyAvatar" },
      scan: () => [blocked],
      openEditors,
      probeHealth: async (port) => {
        ports.push(port);
        return { status: "ok", projectName: "MyAvatar" };
      },
    }));
    // The transport can answer even while the main thread is blocked.
    expect(ports).toEqual([blocked.entry.port]);
    expect(report.checks.find((c) => c.id === "project")?.status).toBe("warn");
    const unity = report.checks.find((check) => check.id === "unity");
    expect(unity?.status).toBe("fail");
    expect(unity?.detail).toMatchObject({ stale: [{ reason: "unresponsive", health: { responsive: true } }] });
    expect(unity?.message).toMatch(/open but has not reacted for minutes: a dialog/);
  });

  it("includes absolute paths only in verbose mode", async () => {
    const report = await buildDoctorReport(
      deps({ scan: () => [liveProject()] }),
      { verbose: true },
    );
    expect(JSON.stringify(report)).toContain("C:/private/MyAvatar");
    expect(JSON.stringify(report)).not.toContain("must-not-leak");
  });

  it("does not list private names or paths on a stream, even with --verbose", async () => {
    const report = await buildDoctorReport(deps({
      cfg: { ...cfg, projectSelector: "MyAvatar", stream: { enabled: true, masks: [] } },
      scan: () => [liveProject()],
      probeHealth: async () => { throw new Error("C:/private/MyAvatar failed"); },
    }), { verbose: true });
    expect(report.checks.find((c) => c.id === "unity")?.status).toBe("fail");
    expect(JSON.stringify(report)).not.toMatch(/MyAvatar|private|must-not-leak/);
    expect(report.checks.some((c) => c.id === "stream")).toBe(true);
  });
});
