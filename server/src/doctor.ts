// Read-only local diagnostics. This module never creates, edits, registers or
// deletes a Unity/VCC project and never prints registry authentication tokens.
import { config, type Config } from "./config.js";
import { isOpen, resolveScannedProject, scanRegistry, type DiscoveredProject } from "./discovery.js";
import { EDITORS_UNKNOWN, unreachableEditors, type OpenEditor } from "./openEditors.js";
import { RecipeLibrary } from "./recipes.js";
import { SERVER_BUILD_TS, SERVER_VERSION, packageOnDisk, pairingNote } from "./version.js";
import { defaultRunner, findVrcGet, listProjects } from "./vcc.js";

export type DoctorStatus = "pass" | "warn" | "fail";

export interface DoctorCheck {
  id: string;
  status: DoctorStatus;
  message: string;
  detail?: unknown;
}

export interface DoctorReport {
  ok: boolean;
  version: string;
  build: string;
  generatedAt: string;
  checks: DoctorCheck[];
  summary: { pass: number; warn: number; fail: number };
}

export interface DoctorOptions {
  verbose?: boolean;
}

export interface DoctorDeps {
  cfg: Config;
  nodeVersion: string;
  recipes: Pick<RecipeLibrary, "available" | "count" | "baseDir" | "unavailableMessage">;
  scan: (cfg: Config) => DiscoveredProject[];
  probeHealth: (port: number) => Promise<unknown>;
  /** The Unity editors on this PC that are not connected; asked when none is. */
  openEditors?: () => Promise<OpenEditor[] | null>;
  vccProjects: ReturnType<typeof listProjects>;
  vrcGetPath: string | null;
  /** "vrc-get 1.9.3"; null when it could not be asked. */
  vrcGetVersion?: string | null;
  now: () => Date;
}

/** package.json engines ">=20.19" - keep in lockstep. */
const NODE_MIN: readonly [number, number] = [20, 19];

function nodeSatisfiesMin(version: string): boolean {
  const [major, minor] = version
    .replace(/^v/, "")
    .split(".")
    .map((part) => Number(part));
  if (major === undefined || !Number.isFinite(major)) return false;
  if (major !== NODE_MIN[0]) return major > NODE_MIN[0];
  return minor !== undefined && Number.isFinite(minor) && minor >= NODE_MIN[1];
}

export function nodeWarning(version: string): string | undefined {
  if (nodeSatisfiesMin(version)) return undefined;
  return `Node ${version} is unsupported. Install Node ${NODE_MIN.join(".")} or newer and restart your AI client.`;
}

export async function buildDoctorReport(
  deps: DoctorDeps,
  options: DoctorOptions = {},
): Promise<DoctorReport> {
  const checks: DoctorCheck[] = [];
  // Verbose output enumerates the same private projects as vcc_project.
  const verbose = options.verbose === true && !deps.cfg.stream?.enabled;
  if (options.verbose && !verbose) {
    checks.push({ id: "stream", status: "warn", message: "Streaming mode hides --verbose details." });
  }

  const warningForNode = nodeWarning(deps.nodeVersion);
  const nodeMin = `${NODE_MIN[0]}.${NODE_MIN[1]}`;
  checks.push({
    id: "node",
    status: warningForNode ? "fail" : "pass",
    message: warningForNode ?? `Node ${deps.nodeVersion} satisfies the >=${nodeMin} requirement.`,
  });

  checks.push({
    id: "server",
    status: "pass",
    message: `tunasync-unity-mcp v${SERVER_VERSION} (${SERVER_BUILD_TS}).`,
  });

  if (deps.recipes.available && deps.recipes.count > 0) {
    checks.push({
      id: "recipes",
      status: "pass",
      message: `${deps.recipes.count} public recipes are available.`,
      ...(verbose ? { detail: { directory: deps.recipes.baseDir } } : {}),
    });
  } else {
    checks.push({
      id: "recipes",
      status: "fail",
      message: verbose
        ? deps.recipes.unavailableMessage()
        : "The bundled public recipe library is missing or unreadable.",
    });
  }

  const discovered = deps.scan(deps.cfg);
  const selector = deps.cfg.projectSelector?.trim();
  let selectedResponsive: boolean | undefined;
  const live = discovered.filter((project) => project.alive);
  const stale = discovered.filter((project) => !project.alive);
  const found = discovered.some(isOpen) || deps.openEditors === undefined ? [] : await deps.openEditors();
  const unreachable = found ?? [];
  const missing =
    found === null
      ? [`${EDITORS_UNKNOWN}.`]
      : [...new Set(unreachable.map((editor) => `Unity is open but not connected: ${editor.missing}.`))];
  if (discovered.length === 0) {
    checks.push({
      id: "unity",
      status: "warn",
      message:
        missing.length > 0
          ? missing.join(" ")
          : "No Unity MCP registry entry was found. Open an enabled Unity project to use editor tools.",
      ...(verbose
        ? { detail: { registryDirectory: deps.cfg.registryDir, openEditors: unreachable } }
        : {}),
    });
  } else {
    const unidentified = {
      responsive: null,
      unresolved: true,
      error: "Cannot tell which Unity editor answered on this port. Wait a moment and run doctor again.",
    };
    const taken = "Another editor is using this port. This editor may be reloading. Run doctor again in a moment.";
    const open = discovered.filter(isOpen);
    const replies = new Map<number, Promise<unknown>>();
    const probe = async ({ entry }: DiscoveredProject) => {
      const { port, projectName } = entry;
      try {
        // A reloading editor leaves its entry behind. Compare every entry
        // on the port with the same reply, even if the listener changes.
        if (!replies.has(port)) replies.set(port, deps.probeHealth(port));
        const health = ((await replies.get(port)) ?? {}) as Record<string, unknown>;
        const name = health.projectName;
        if (typeof name !== "string" || !name.trim() || !projectName.trim()) return unidentified;
        if (name !== projectName) return { responsive: false, unresolved: true, error: taken };
        const named = open.filter((p) => p.entry.port === port && p.entry.projectName === name);
        if (named.length > 1) return unidentified;
        return {
          responsive: health.status === "ok",
          ...(typeof health.pluginVersion === "string" ? { pluginVersion: health.pluginVersion } : {}),
        };
      } catch (error) {
        if (deps.cfg.stream?.enabled) return { responsive: false };
        return { responsive: false, error: error instanceof Error ? error.message : String(error) };
      }
    };
    const liveChecks = live.map(async (project) => ({
      pid: project.entry.pid,
      unityVersion: project.entry.unityVersion,
      pluginVersion: project.entry.pluginVersion,
      ...(await probe(project)),
      ...(verbose ? { name: project.entry.projectName, projectPath: project.entry.projectPath } : {}),
    }));
    // A blocked main thread can still have a working health endpoint.
    const staleChecks = stale.map(async (project) => ({
      pid: project.entry.pid,
      reason: project.reason,
      ...(isOpen(project) ? { health: await probe(project) } : {}),
      ...(verbose ? { name: project.entry.projectName, projectPath: project.entry.projectPath } : {}),
    }));
    const probes = await Promise.all(liveChecks);
    const staleDetail = await Promise.all(staleChecks);
    if (selector) {
      try {
        const selected = resolveScannedProject(deps.cfg, discovered, selector);
        // A port can be shared during reload. Only this live entry's own reply counts.
        const index = live.findIndex((project) => project.entry === selected);
        selectedResponsive = probes[index]?.responsive === true;
      } catch {
        // A missing or ambiguous selection can name private projects in the error.
      }
    }
    const broken = probes.filter((probe) => !probe.responsive);
    const blocked = stale.some((project) => project.reason === "unresponsive");
    const fail = broken.length > 0 || blocked;
    const notes = [
      ...new Set(
        probes.map((probe, i) =>
          "unresolved" in probe
            ? null
            : pairingNote(probe.pluginVersion, SERVER_VERSION, packageOnDisk(live[i]!.entry.projectPath)),
        ),
      ),
    ].filter((note) => note !== null);
    checks.push({
      id: "unity",
      status: fail ? "fail" : live.length > 0 && notes.length === 0 ? "pass" : "warn",
      message: [
        fail
          ? blocked
            ? "A Unity editor is open but has not reacted for minutes: a dialog waits for the user, or a long " +
              "import or command runs."
            : broken.find((probe) => "unresolved" in probe)?.error ?? "A Unity editor is open but does not answer."
          : live.length > 0
            ? `${live.length} Unity editor${live.length === 1 ? " is" : "s are"} responsive.`
            : "Registry entries exist, but no connectable Unity editor is currently available.",
        ...missing,
        ...notes,
      ].join(" "),
      detail: { live: probes, stale: staleDetail, ...(verbose && unreachable.length > 0 ? { openEditors: unreachable } : {}) },
    });
  }

  if (selector) {
    checks.push({
      id: "project",
      status: selectedResponsive ? "pass" : "warn",
      message: selectedResponsive === undefined
        ? "UNITY_MCP_PROJECT does not select one open project. Open it, set its full path or remove the filter. " +
          "Restart the client after changing settings."
        : selectedResponsive
          ? "UNITY_MCP_PROJECT selects a responsive editor."
          : "Cannot confirm a response from the selected editor. Check Unity for dialogs and run doctor again.",
      ...(verbose ? { detail: { project: selector } } : {}),
    });
  }

  const vcc = deps.vccProjects.projects;
  const warning = deps.vccProjects.warning;
  const existing = vcc.filter((project) => project.exists);
  checks.push({
    id: "vcc",
    status: !warning && existing.length > 0 ? "pass" : "warn",
    message: warning
      ? `VCC: ${warning}. Editor MCP tools still work without VCC.`
      : vcc.length > 0
        ? `VCC lists ${vcc.length} project${vcc.length === 1 ? "" : "s"}. Found ${existing.length} on disk.`
        : "No VCC projects were found. Editor MCP tools still work without VCC.",
    detail: verbose
      ? {
          projects: vcc.map((project) => ({
            name: project.name,
            exists: project.exists,
            unityVersion: project.unityVersion,
            hasVpmManifest: project.hasVpmManifest,
            path: project.path,
          })),
          settingsPath: deps.vccProjects.settingsPath,
        }
      : warning ? undefined : {
          known: vcc.length,
          existing: existing.length,
          withVpmManifest: vcc.filter((project) => project.hasVpmManifest).length,
        },
  });

  checks.push({
    id: "vrc-get",
    status: deps.vrcGetPath !== null ? "pass" : "warn",
    message:
      deps.vrcGetPath !== null
        ? `${deps.vrcGetVersion ?? "vrc-get"} is available for VPM write operations.`
        : "vrc-get is not on PATH; read-only VCC inspection still works.",
    ...(verbose && deps.vrcGetPath !== null ? { detail: { executable: deps.vrcGetPath } } : {}),
  });

  const summary = { pass: 0, warn: 0, fail: 0 };
  for (const check of checks) summary[check.status]++;
  return {
    ok: summary.fail === 0,
    version: SERVER_VERSION,
    build: SERVER_BUILD_TS,
    generatedAt: deps.now().toISOString(),
    checks,
    summary,
  };
}

export async function probeUnityHealth(port: number): Promise<unknown> {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), 1_500);
  try {
    const response = await fetch(`http://127.0.0.1:${port}/`, { signal: controller.signal });
    if (!response.ok) throw new Error(`HTTP ${response.status}`);
    return await response.json();
  } finally {
    clearTimeout(timer);
  }
}

async function askVrcGetVersion(): Promise<string | null> {
  try {
    return (await defaultRunner(["--version"], 5_000)).stdout.trim() || null;
  } catch {
    return null;
  }
}

export function doctorResult(report: DoctorReport): string {
  if (!report.ok) return "needs attention";
  if (report.summary.warn > 0) return "checks completed with warnings - review [WARN] above";
  return "all checks passed";
}

export async function runDoctorCli(args: string[]): Promise<number> {
  const json = args.includes("--json");
  const verbose = args.includes("--verbose");
  const vrcGetPath = findVrcGet();
  const report = await buildDoctorReport(
    {
      cfg: config,
      nodeVersion: process.version,
      recipes: new RecipeLibrary(config.recipesDir),
      scan: scanRegistry,
      probeHealth: probeUnityHealth,
      openEditors: unreachableEditors,
      vccProjects: listProjects(),
      vrcGetPath,
      vrcGetVersion: vrcGetPath !== null ? await askVrcGetVersion() : null,
      now: () => new Date(),
    },
    { verbose },
  );

  if (json) {
    process.stdout.write(JSON.stringify(report, null, 2) + "\n");
  } else {
    process.stdout.write(`TunaSync Unity MCP doctor v${report.version}\n`);
    for (const check of report.checks) {
      const marker = check.status === "pass" ? "PASS" : check.status === "warn" ? "WARN" : "FAIL";
      process.stdout.write(`[${marker}] ${check.id}: ${check.message}\n`);
      if (check.detail !== undefined && (verbose || check.id === "unity" || check.id === "vcc")) {
        process.stdout.write(JSON.stringify(check.detail, null, 2) + "\n");
      }
    }
    process.stdout.write(
      `Result: ${doctorResult(report)} ` +
        `(${report.summary.pass} pass, ${report.summary.warn} warn, ${report.summary.fail} fail)\n`,
    );
  }
  return report.ok ? 0 : 1;
}
