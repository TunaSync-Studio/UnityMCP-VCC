import { describe, expect, it } from "vitest";
import { buildDoctorReport, type DoctorDeps } from "../src/doctor.js";
import type { Config } from "../src/config.js";
import type { DiscoveredProject } from "../src/discovery.js";
import type { OpenEditor } from "../src/openEditors.js";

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
    probeHealth: async () => ({ status: "ok", pluginVersion: "2.5.0" }),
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
  it("treats missing optional Unity, VCC and vrc-get as warnings", async () => {
    const report = await buildDoctorReport(deps());
    expect(report.ok).toBe(true);
    expect(report.summary.fail).toBe(0);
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
    const report = await buildDoctorReport(deps({ scan: () => [blocked], openEditors }));
    const unity = report.checks.find((check) => check.id === "unity");
    expect(unity?.status).toBe("fail");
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
});
