// VCC / VPM layer (v2.4.0) - operates BEFORE any Unity Editor is running.
//
// Two dependency tiers, by design:
//   - Reads (vcc_project) parse the VCC settings file and each project's
//     files directly - zero external dependencies.
//   - Writes (vpm_manage) shell out to `vrc-get` (the open-source VPM CLI,
//     also the engine inside ALCOM). Without vrc-get on PATH the write tool
//     fails with VRC_GET_NOT_FOUND and install instructions - we do not
//     reimplement dependency resolution.
//
// Everything here is plain filesystem/process work: no TCP, no plugin.
import { execFile, spawn } from "node:child_process";
import { randomUUID } from "node:crypto";
import * as fs from "node:fs";
import * as os from "node:os";
import * as path from "node:path";
import { z } from "zod";
import { editorAlive, pidAlive } from "./discovery.js";
import { MAX_TIMEOUT_MS, localDataDir, windowsProgram } from "./config.js";

export interface VccProjectEntry {
  path: string;
  name: string;
  exists: boolean;
  unityVersion: string | null;
  hasVpmManifest: boolean;
}

export interface VccProjectInfo extends VccProjectEntry {
  packages: Array<{ name: string; locked: string | null; dependencies?: Record<string, string> }>;
  packagesWarning?: string;
  legacyAssetsFolders: string[];
}

export function vccSettingsPath(): string {
  const override = process.env.UNITY_MCP_VCC_SETTINGS;
  if (override && override.length > 0) return override;
  const localAppData =
    process.env.LOCALAPPDATA && process.env.LOCALAPPDATA.length > 0
      ? process.env.LOCALAPPDATA
      : path.join(os.homedir(), "AppData", "Local");
  return path.join(localAppData, "VRChatCreatorCompanion", "settings.json");
}

function entryFor(projectPath: string): VccProjectEntry {
  const exists = fs.existsSync(path.join(projectPath, "ProjectSettings"));
  return {
    path: projectPath.replaceAll("\\", "/"),
    name: path.basename(projectPath),
    exists,
    unityVersion: exists ? projectEditorVersion(projectPath) : null,
    hasVpmManifest: fs.existsSync(path.join(projectPath, "Packages", "vpm-manifest.json")),
  };
}

/**
 * List the projects VCC knows about (settings.json userProjects). When that
 * list could not be read, `warning` says why: "no projects" would be wrong.
 */
export function listProjects(settingsFile: string = vccSettingsPath()): {
  settingsPath: string;
  projects: VccProjectEntry[];
  warning?: string;
} {
  const unknown = (reason: string): ReturnType<typeof listProjects> => ({
    settingsPath: settingsFile,
    projects: [],
    warning: `the project list is unknown: ${reason}`,
  });
  let raw: string;
  try {
    raw = fs.readFileSync(settingsFile, "utf8");
  } catch (err) {
    if ((err as NodeJS.ErrnoException).code !== "ENOENT") {
      return unknown("could not read settings.json. Check the file and its permissions");
    }
    return unknown(
      "VCC's settings.json was not found there. VCC keeps it in that place on Windows; " +
        "set UNITY_MCP_VCC_SETTINGS if yours is elsewhere (a VCC beta keeps it next to the program)",
    );
  }
  try {
    const { userProjects } = JSON.parse(raw.replace(/^\uFEFF/, "")) as { userProjects?: string[] };
    if (!Array.isArray(userProjects)) return unknown("settings.json has no userProjects");
    return { settingsPath: settingsFile, projects: userProjects.map(entryFor) };
  } catch {
    // VCC can briefly expose a partial file while rewriting settings.json.
    // Reads stay non-fatal and, critically, never overwrite that file.
    return unknown("settings.json could not be parsed (VCC may be writing it; try again)");
  }
}

// A new template may declare dependencies without locking anything yet.
const nonblank = z.string().regex(/\S/);
const vpmManifest = z.object({
  locked: z.record(nonblank, z.object({
    version: nonblank.optional(),
    dependencies: z.record(nonblank, nonblank).optional(),
  })).optional(),
});

/** Detailed info for one project - direct file reads, no vrc-get needed. */
export function projectInfo(projectPath: string): VccProjectInfo {
  const entry = entryFor(projectPath);
  let packages: VccProjectInfo["packages"] = [];
  let packagesWarning: string | undefined;
  try {
    const raw = fs.readFileSync(path.join(projectPath, "Packages", "vpm-manifest.json"), "utf8");
    entry.hasVpmManifest = true;
    const manifest = vpmManifest.parse(JSON.parse(raw.replace(/^\uFEFF/, "")));
    packages = Object.entries(manifest.locked ?? {})
      .map(([name, v]) => ({ name, locked: v.version ?? null, dependencies: v.dependencies }))
      .sort((a, b) => a.name.localeCompare(b.name));
  } catch (err) {
    const code = (err as NodeJS.ErrnoException).code;
    if (entry.hasVpmManifest || code !== "ENOENT") {
      const why = err instanceof SyntaxError ? "invalid JSON"
        : err instanceof z.ZodError ? "invalid package data"
        : code === "EISDIR" ? "expected a file, found a folder"
        : code === "EACCES" || code === "EPERM" ? "access denied"
        : code ?? "file error";
      packagesWarning = `Could not read the package list (${why}). Check Packages/vpm-manifest.json and try again.`;
    }
  }
  const legacyAssetsFolders: string[] = [];
  for (const probe of ["UnityMCPPlugin", "VRCSDK", "UdonSharp"]) {
    if (fs.existsSync(path.join(projectPath, "Assets", probe))) legacyAssetsFolders.push(probe);
  }
  return { ...entry, packages, packagesWarning, legacyAssetsFolders };
}

// ---- project creation (VCC templates) ---------------------------------------

export function templatesDir(): string {
  const override = process.env.UNITY_MCP_VCC_TEMPLATES;
  if (override && override.length > 0) return override;
  return path.join(path.dirname(vccSettingsPath()), "VRCTemplates");
}

/** Unity version of new projects unless the caller names another: VRChat's stable SDK (December 2026). */
export const STABLE_UNITY = "2022.3";

export interface VccTemplate {
  name: string;
  /** The Unity version a project made from it has. */
  unityVersion: string | null;
}

export function listTemplates(dir: string = templatesDir()): VccTemplate[] {
  try {
    return fs
      .readdirSync(dir, { withFileTypes: true })
      .filter((e) => e.isDirectory())
      .map((e) => ({ name: e.name, unityVersion: projectEditorVersion(path.join(dir, e.name)) }))
      .sort((a, b) => (a.name < b.name ? -1 : 1));
  } catch {
    return [];
  }
}

/**
 * Case-insensitive template lookup; throws with the available list. The Unity
 * version is checked because VCC can give a familiar name to a newer template:
 * VCC 2.5 brings Unity 6 ones next to those for 2022.3.
 */
export function resolveTemplate(name: string, unity: string = STABLE_UNITY): VccTemplate {
  const all = listTemplates();
  const hit = all.find((t) => t.name.toLowerCase() === name.toLowerCase());
  if (hit && (hit.unityVersion ?? unity).startsWith(unity)) return hit;
  const available = all.map((t) => `${t.name} (Unity ${t.unityVersion ?? "version unknown"})`);
  throw new Error(
    (hit
      ? `template '${hit.name}' makes a Unity ${hit.unityVersion} project, not ${unity}: choose ` +
        "another template, or pass 'unity' if the user wants that version. "
      : `template '${name}' not found. `) +
      `Available: ${available.length > 0 ? available.join(", ") : "(none - is VCC installed?)"}`,
  );
}

export interface CreateProjectResult {
  projectPath: string;
  template: string;
  unityVersion: string | null;
  copiedFiles: number;
}

/**
 * Copies a VCC template to a NEW directory. Refuses to touch an existing
 * one - creation never overwrites.
 */
export function createProject(template: VccTemplate, projectPath: string): CreateProjectResult {
  const source = path.join(templatesDir(), template.name);
  // The destination need not exist yet. Its nearest existing parent may be a junction.
  let ancestor = path.resolve(projectPath);
  while (path.dirname(ancestor) !== ancestor && !fs.lstatSync(ancestor, { throwIfNoEntry: false })) {
    ancestor = path.dirname(ancestor);
  }
  const relative = path.relative(fs.realpathSync.native(source), fs.realpathSync.native(ancestor));
  if (!path.isAbsolute(relative) && relative !== ".." && !relative.startsWith(".." + path.sep)) {
    throw new Error("Choose a new project folder outside the template.");
  }
  const entries = fs.readdirSync(source);
  fs.mkdirSync(path.dirname(projectPath), { recursive: true });
  try {
    fs.mkdirSync(projectPath);
  } catch (err) {
    if ((err as NodeJS.ErrnoException).code !== "EEXIST") throw err;
    throw new Error(`destination already exists: ${projectPath} (creation never overwrites)`);
  }
  try {
    // Node 26 applies errorOnExist even to the directory we just reserved.
    for (const name of entries) {
      fs.cpSync(path.join(source, name), path.join(projectPath, name), {
        recursive: true, force: false, errorOnExist: true,
      });
    }
  } catch (err) {
    throw new Error(`Copy failed: ${(err as Error).message}. Check the partial project at ${projectPath}.`);
  }
  let copied = 0;
  const walk = (p: string): void => {
    for (const e of fs.readdirSync(p, { withFileTypes: true })) {
      if (e.isDirectory()) walk(path.join(p, e.name));
      else copied++;
    }
  };
  walk(projectPath);
  return {
    projectPath: projectPath.replaceAll("\\", "/"),
    template: template.name,
    unityVersion: template.unityVersion,
    copiedFiles: copied,
  };
}

export interface RegisterResult {
  registered: boolean;
  reason?: string;
}

/**
 * Appends the project to VCC's settings.json userProjects (with a .bak).
 * Best-effort: if VCC is running it may rewrite the file on exit and drop
 * this entry - opening the project from VCC once re-registers it.
 */
export function registerInVcc(
  projectPath: string,
  settingsFile: string = vccSettingsPath(),
): RegisterResult {
  const tmp = settingsFile + ".tmp-unity-mcp-" + randomUUID();
  const winPath = projectPath.replaceAll("/", "\\");
  const failed = (why: string): RegisterResult => ({
    registered: false, reason: why + " Add this project in VCC (Add Existing Project).",
  });
  let staged = false;
  try {
    let raw = fs.readFileSync(settingsFile, "utf8");
    for (let attempt = 0; attempt < 3; attempt++) {
      // Keep the original text, BOM included, for the comparison below.
      const parsed = JSON.parse(raw.replace(/^\uFEFF/, "")) as { userProjects?: string[] } & Record<string, unknown>;
      const list = parsed.userProjects;
      // Writing a new list would leave VCC with this one project.
      if (!Array.isArray(list)) return failed("VCC's settings.json has no project list (userProjects).");
      if (list.some((p) => p.toLowerCase() === winPath.toLowerCase())) {
        return { registered: true, reason: "already registered" };
      }
      list.unshift(winPath);
      fs.copyFileSync(settingsFile, settingsFile + ".bak-unity-mcp");
      // L-10: stage the full file next to settings.json. VCC may have edited it meanwhile.
      staged = true;
      fs.writeFileSync(tmp, JSON.stringify(parsed, null, 2));
      const latest = fs.readFileSync(settingsFile, "utf8");
      if (latest === raw) {
        fs.renameSync(tmp, settingsFile);
        staged = false;
        return { registered: true };
      }
      raw = latest;
    }
    return failed("VCC settings kept changing.");
  } catch (err) {
    return failed("Could not update settings.json. " + (err as Error).message);
  } finally {
    if (staged) {
      try { fs.unlinkSync(tmp); } catch { /* A leftover file is private to this call. */ }
    }
  }
}

// ---- vrc-get ----------------------------------------------------------------

export interface VrcGetResult {
  code: number;
  stdout: string;
  stderr: string;
}

export type VrcGetRunner = (args: string[], timeoutMs: number) => Promise<VrcGetResult>;

export const VRC_GET_INSTALL_HINT =
  "vrc-get not found on PATH. On Windows, run winget install anatawa12.vrc-get in a terminal. " +
  "For Scoop (requires the xrtools bucket) and other options see " +
  "https://github.com/vrc-get/vrc-get#installation\n" +
  "Retry. If still not found, restart the AI client to reload PATH. " +
  "Read-only project inspection (vcc_project) works without it.";

let cachedVrcGet: string | undefined;

/**
 * Locate vrc-get on PATH. A hit is cached per process; a miss is NOT, so the
 * install hint's "install it, then retry" works without restarting the MCP
 * server (the scan is a handful of access() calls).
 */
export function findVrcGet(): string | null {
  if (cachedVrcGet !== undefined) return cachedVrcGet;
  // L-1 (audit): .cmd/.bat cannot be started by execFile (no shell) - finding
  // one produced an EINVAL that read like a generic crash. Real installs ship
  // vrc-get.exe (or an extensionless binary elsewhere); only accept those.
  const exts = process.platform === "win32" ? [".exe"] : [""];
  for (const dir of (process.env.PATH ?? "").split(path.delimiter)) {
    if (!dir) continue;
    for (const ext of exts) {
      const candidate = path.join(dir, `vrc-get${ext}`);
      try {
        fs.accessSync(candidate, fs.constants.X_OK);
        cachedVrcGet = candidate;
        return candidate;
      } catch {
        // keep looking
      }
    }
  }
  return null;
}

/** For tests. */
export function resetVrcGetCache(): void {
  cachedVrcGet = undefined;
}

export const defaultRunner: VrcGetRunner = (args, timeoutMs) =>
  new Promise((resolve, reject) => {
    const exe = findVrcGet();
    if (exe === null) {
      reject(new Error(VRC_GET_INSTALL_HINT));
      return;
    }
    execFile(
      exe,
      args,
      { timeout: Math.min(timeoutMs, MAX_TIMEOUT_MS), windowsHide: true, maxBuffer: 8 * 1024 * 1024 },
      (err, stdout, stderr) => {
        if (err) {
          // Non-zero exit lands here with a numeric err.code - that is a
          // normal tool answer, not a transport failure. Timeout kills are
          // identified so the tool layer can answer retryable:true (F-23);
          // other string codes (ENOENT) reject as genuine spawn failures.
          const e = err as NodeJS.ErrnoException & { killed?: boolean };
          if (typeof e.code === "number") {
            resolve({ code: e.code, stdout: String(stdout), stderr: String(stderr) });
          } else if (e.code === "ERR_CHILD_PROCESS_STDIO_MAXBUFFER") {
            // M-6 (kimi audit): execFile ALSO sets killed=true on a maxBuffer
            // kill, so this deterministic failure used to masquerade as a
            // retryable timeout. Rerunning cannot help - say what happened.
            reject(
              new Error(
                "vrc-get output exceeded the 8 MiB buffer - deterministic failure, not a timeout",
              ),
            );
          } else if (e.killed === true) {
            reject(new VrcGetTimeoutError(timeoutMs));
          } else {
            reject(err);
          }
          return;
        }
        resolve({ code: 0, stdout: String(stdout), stderr: String(stderr) });
      },
    );
  });

/** Timeout kill of a vrc-get invocation (F-23: retryable, unlike a crash). */
export class VrcGetTimeoutError extends Error {
  readonly timeoutMs: number;
  constructor(timeoutMs: number) {
    super(`vrc-get timed out after ${timeoutMs} ms and was killed`);
    this.name = "VrcGetTimeoutError";
    this.timeoutMs = timeoutMs;
  }
}

export interface VpmActionSpec {
  args: string[];
  /** true = stdout is JSON (parse before returning). */
  json: boolean;
  write: boolean;
}

/**
 * L-2 (audit): a leading "-" would be parsed by vrc-get as a FLAG, not a
 * value (argument injection through package/version/project). Reject rather
 * than insert "--": vrc-get's own flag parsing varies per subcommand. Every
 * caller-supplied value that reaches a vrc-get argv goes through this. A blank
 * value is refused as well: an upgrade without a package upgrades everything.
 */
export function rejectFlagLike(action: string, label: string, v: string): string {
  if (v.trim() === "") throw new Error(`vpm_manage ${action}: '${label}' is empty`);
  if (v.startsWith("-")) {
    throw new Error(`vpm_manage ${action}: '${label}' may not start with '-' (got '${v}')`);
  }
  return v;
}

/**
 * Unity version (major.minor) an exact VRChat SDK version is made for, from
 * the package list VCC and vrc-get keep; null when it is not known.
 */
function sdkUnityVersion(id: string, version: string): string | null {
  if (!/^com\.vrchat\.(base|avatars|worlds)$/.test(id)) return null;
  try {
    const list = path.join(path.dirname(vccSettingsPath()), "Repos", "vrc-official.json");
    const { repo } = JSON.parse(fs.readFileSync(list, "utf8")) as {
      repo: { packages: Record<string, { versions: Record<string, { unity?: string }> }> };
    };
    return repo.packages[id]?.versions[version]?.unity ?? null;
  } catch {
    return null;
  }
}

/**
 * Maps a vpm_manage action to a vrc-get invocation. Throws on unknown
 * actions or missing required params - the tool layer converts that to
 * INVALID_PARAMS. `unity`: version of the project when it does not exist yet.
 */
export function vpmActionSpec(
  action: string,
  opts: {
    project?: string;
    package?: string;
    version?: string;
    prerelease?: boolean;
    unity?: string | null;
  },
): VpmActionSpec {
  const noFlag = (label: string, v: string): string => rejectFlagLike(action, label, v);
  const project = opts.project;
  const needProject = (): string => {
    if (!project) throw new Error(`vpm_manage ${action}: 'project' is required`);
    return noFlag("project", project);
  };
  const needPackage = (): string => {
    if (opts.package === undefined) throw new Error(`vpm_manage ${action}: 'package' is required`);
    return opts.package;
  };
  if (opts.package !== undefined) noFlag("package", opts.package);
  if (opts.version !== undefined) noFlag("version", opts.version);
  const prerelease = opts.prerelease === true ? ["--prerelease"] : [];
  /** The named version. vrc-get only asks before it installs an SDK for another Unity, and -y says yes. */
  const wantedVersion = (): string[] => {
    if (!opts.version) return [];
    const needs = sdkUnityVersion(needPackage(), opts.version);
    const has = opts.unity ?? projectEditorVersion(needProject());
    if (needs !== null && has !== null && !has.startsWith(`${needs}.`)) {
      throw new Error(
        `vpm_manage ${action}: ${opts.package} ${opts.version} is the SDK for Unity ${needs}, ` +
          `this project is Unity ${has}`,
      );
    }
    return [opts.version];
  };
  switch (action) {
    case "repos":
      return { args: ["repo", "list"], json: false, write: false };
    case "search":
      return { args: ["search", needPackage()], json: false, write: false };
    case "outdated":
      return {
        args: ["outdated", "--project", needProject(), "--json-format", "1"],
        json: true,
        write: false,
      };
    case "add": {
      const target = ["--project", needProject(), needPackage()];
      return {
        args: ["install", "-y", ...prerelease, ...target, ...wantedVersion()],
        json: false,
        write: true,
      };
    }
    case "remove":
      return {
        args: ["remove", "-y", "--project", needProject(), needPackage()],
        json: false,
        write: true,
      };
    case "resolve":
      return { args: ["resolve", "--project", needProject()], json: false, write: true };
    case "update_repos":
      return { args: ["update"], json: false, write: true };
    case "upgrade": {
      // P1-1. No package = upgrade everything in the project. `-y` also
      // waives vrc-get's conflict confirmation, so the caller MUST surface
      // stdout/stderr verbatim - a liltoon-style conflict warning sailing
      // through silently is exactly the failure mode this note guards.
      const a = ["upgrade", ...prerelease, "--project", needProject()];
      if (opts.package) {
        a.push(needPackage(), ...wantedVersion());
      } else if (opts.version !== undefined || opts.prerelease === true) {
        throw new Error(
          "vpm_manage upgrade: 'version' and 'prerelease' need 'package' " +
            "(without a package every package is upgraded)",
        );
      }
      a.push("-y");
      return { args: a, json: false, write: true };
    }
    default:
      throw new Error(
        `vpm_manage: unknown action '${action}' ` +
          "(repos|search|outdated|add|remove|resolve|upgrade|update_repos)",
      );
  }
}

// ---- P1-2: derived-cache hygiene after package writes ----------------------

function registryDir(): string {
  const override = process.env.UNITY_MCP_REGISTRY_DIR;
  if (override && override.length > 0) return override;
  // Same folder as config.registryDir and the plugin (see localDataDir()).
  return path.join(localDataDir(), "UnityMCP", "registry");
}

function samePath(a: string, b: string): boolean {
  const norm = (p: string): string => p.replaceAll("\\", "/").replace(/\/+$/, "").toLowerCase();
  return norm(a) === norm(b);
}

/**
 * Unity's own per-project lock: `<project>/Temp/UnityLockfile` exists while an
 * editor or a batch run has the project open - independent of whether our
 * plugin compiled. A crash leaves the file behind. On Windows a running Unity
 * keeps it open for itself alone (measured: EBUSY), so a file that can be
 * opened is such a left-over. Elsewhere the file itself has to do, which errs in
 * the safe direction for every caller (refuse to clean / to double-launch).
 */
export function unityLockHeld(projectPath: string): boolean {
  const lock = path.join(projectPath, "Temp", "UnityLockfile");
  if (process.platform !== "win32") return fs.existsSync(lock);
  try {
    fs.closeSync(fs.openSync(lock, "r+"));
    return false;
  } catch (err) {
    const code = (err as NodeJS.ErrnoException).code;
    return code !== "ENOENT" && code !== "ENOTDIR";
  }
}

export interface OsProcessLine {
  pid: number;
  cmd: string;
  /** ps drops argument boundaries. Only use an independently verified path for POSIX signals. */
  posixProject?: string | null;
}

function samePosixProject(opened: string | null, wanted: string): boolean {
  return opened !== null && opened.replace(/\/+$/, "") === wanted.replace(/\/+$/, "");
}

/** Linux /proc/<pid>/cmdline, with the original argument boundaries. */
export function linuxEditorProject(cmdline: string): string | null {
  if (!cmdline.endsWith("\0") || cmdline.includes("\uFFFD")) return null;
  const argv = cmdline.split("\0");
  if (path.posix.basename(argv[0] ?? "") !== "Unity") return null;
  const flags = argv.map((s) => s.toLowerCase());
  const i = flags.indexOf("-projectpath");
  if (i < 1 || i !== flags.lastIndexOf("-projectpath") ||
      flags.some((s) => s === "-batchmode" || s.startsWith("assetimportworker"))) return null;
  const project = argv[i + 1];
  return project?.startsWith("/") ? project : null;
}

/**
 * F-7: pick THE interactive editor for a project from raw process lines.
 * - AssetImportWorkers run as Unity.exe with the SAME -projectPath (plus
 *   -batchMode -name AssetImportWorkerN); quitting one reports fake success
 *   and force-killing one mid-import is the exact Library corruption this
 *   fallback warns about. Batch processes are never the interactive editor.
 * - The -projectPath VALUE is extracted and compared with samePath() -
 *   substring matching grabbed `fox_neo01_jacket` when asked for
 *   `fox_neo01` (three such prefix pairs existed on the field machine).
 * - More than one surviving candidate = ambiguity; return nothing rather
 *   than quit/kill a coin-flip pick.
 */
export function pickUnityEditorPid(
  lines: readonly OsProcessLine[],
  projectPath: string,
): number | undefined {
  const hits: number[] = [];
  for (const { pid, cmd } of lines) {
    if (!Number.isFinite(pid) || pid <= 0) continue;
    const value = editorProjectOf(cmd);
    if (value && samePath(value, projectPath)) hits.push(pid);
  }
  return hits.length === 1 ? hits[0] : undefined;
}

/**
 * The project of an editor with windows, from its command line. null: it does not say
 * (or cannot be read: Unity runs as administrator and this server does not).
 * undefined: a batch run or an AssetImportWorker, not an editor somebody works in.
 */
export function editorProjectOf(cmd: string): string | null | undefined {
  const lower = cmd.toLowerCase();
  if (lower.includes("-batchmode") || lower.includes("assetimportworker")) return undefined;
  return projectArgument(cmd);
}

function projectArgument(cmd: string): string | null {
  // Not \s: a folder name can have a full-width space, for which Unity Hub writes no quotes.
  const m = /-projectpath[ \t]+(?:"([^"]*)"|([^ \t"]+))/i.exec(cmd);
  return m?.[1] || m?.[2] || null;
}

export interface NativeDialog {
  title: string;
  buttons: string[];
  text?: string;
  /** The plugin's words for it (ModalProbe): "progress" closes by itself, the others wait for somebody. */
  kind?: "progress" | "human-only" | "decision";
}

export interface NativeDialogClickResult {
  clicked: boolean;
  pid: number;
  title: string;
  button: string;
  dialogMatches: number;
  buttonMatches: number;
  reason?: string;
}

// The window's own flag. IsWindowVisible also asks the desktop behind it, and that is
// hidden in a session without a screen (ssh, a service): no dialog was ever seen there.
const SHOWN_CS = `[DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i);
  public static bool Shown(IntPtr h){ return (GetWindowLongW(h, -16) & 0x10000000) != 0; }`;

// F-15: BUSY_MODAL can only name a dialog once the PLUGIN is loaded. A modal
// that blocks Unity *during startup* - the New Input System backend prompt on
// a world project, a Safe Mode question, an upgrade confirm - therefore hits
// the one window where nothing can name it: launch waits for a bridge that
// will never register and times out with a guess ("a consent dialog, Safe Mode
// prompt or long import may be in the way"). The server can see it from the OS
// side, so it should say which. Detection only - never presses a button.
const DIALOG_PROBE_PS = `
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$ErrorActionPreference = 'Stop'
Add-Type @"
using System; using System.Text; using System.Runtime.InteropServices;
public class McpDlg {
  public delegate bool E(IntPtr h, IntPtr l);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern bool EnumWindows(E cb, IntPtr l);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern bool EnumChildWindows(IntPtr p, E cb, IntPtr l);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  ${SHOWN_CS}
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, StringBuilder l, uint f, uint t, out IntPtr r);
  public static string C(IntPtr h){ var sb=new StringBuilder(256); GetClassNameW(h,sb,256); return sb.ToString(); }
  public static string T(IntPtr h){ var sb=new StringBuilder(512); GetWindowTextW(h,sb,512); return sb.ToString(); }
  public static string Body(IntPtr h){ var sb=new StringBuilder(4096); IntPtr r; SendMessageTimeoutW(h, 13, (IntPtr)4096, sb, 2, 2000, out r); return sb.ToString(); }
}
"@
$target = __PID__
$out = New-Object System.Collections.ArrayList
$null = [McpDlg]::EnumWindows({ param($h,$l)
  $p = 0; [void][McpDlg]::GetWindowThreadProcessId($h, [ref]$p)
  if ($p -ne $target) { return $true }
  if (-not [McpDlg]::Shown($h)) { return $true }
  if ([McpDlg]::C($h) -ne '#32770') { return $true }
  $btns = New-Object System.Collections.ArrayList
  $bars = New-Object System.Collections.ArrayList
  # Collected in a shared list: a plain "$body = ..." inside the nested
  # callback would write a different scope and the text would always be empty.
  $texts = New-Object System.Collections.ArrayList
  $null = [McpDlg]::EnumChildWindows($h, { param($c,$m)
    $cls = [McpDlg]::C($c)
    if ($cls -match 'Button') { $null = $btns.Add((([McpDlg]::T($c)) -replace '&','')) }
    elseif ($cls -eq 'msctls_progress32') { $null = $bars.Add(1) }
    elseif ($cls -match 'Edit|Static') { $t = [McpDlg]::Body($c); if ($t.Trim().Length -gt 0) { $null = $texts.Add($t) } }
    return $true }, [IntPtr]::Zero)
  $null = $out.Add([pscustomobject]@{ title = [McpDlg]::T($h); buttons = @($btns); text = (@($texts) -join "\`n"); progress = ($bars.Count -gt 0) })
  return $true }, [IntPtr]::Zero)
ConvertTo-Json @($out) -Depth 4 -Compress
`;

// The write-side counterpart to DIALOG_PROBE_PS is deliberately narrow:
// one exact #32770 title, one exact visible OK button, one exact Unity pid.
// Values arrive through environment variables rather than interpolation so a
// title can never become PowerShell source. The caller performs the same
// checks before this script, and the script repeats them at the OS boundary.
const DIALOG_CLICK_PS = `
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$ErrorActionPreference = 'Stop'
Add-Type @"
using System; using System.Text; using System.Runtime.InteropServices;
public class McpDlgClick {
  public delegate bool E(IntPtr h, IntPtr l);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern bool EnumWindows(E cb, IntPtr l);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern bool EnumChildWindows(IntPtr p, E cb, IntPtr l);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  ${SHOWN_CS}
  [DllImport("user32.dll", SetLastError=true)] public static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r);
  [DllImport("user32.dll", CharSet=CharSet.Unicode, EntryPoint="SendMessageTimeoutW")] public static extern IntPtr SendTextW(IntPtr h, uint m, IntPtr w, StringBuilder l, uint f, uint t, out IntPtr r);
  public static string C(IntPtr h){ var sb=new StringBuilder(256); GetClassNameW(h,sb,256); return sb.ToString(); }
  public static string T(IntPtr h){ var sb=new StringBuilder(512); GetWindowTextW(h,sb,512); return sb.ToString(); }
  public static string Body(IntPtr h){ var sb=new StringBuilder(4096); IntPtr r; SendTextW(h, 13, (IntPtr)4096, sb, 2, 2000, out r); return sb.ToString(); }
}
"@
$target = [int]$env:UNITY_MCP_DIALOG_PID
$expectedTitle = $env:UNITY_MCP_DIALOG_TITLE
$expectedButton = $env:UNITY_MCP_DIALOG_BUTTON
$refuseTitle = $env:UNITY_MCP_DIALOG_REFUSE_TITLE
$refuseText = $env:UNITY_MCP_DIALOG_REFUSE_TEXT
$dialogs = New-Object System.Collections.ArrayList
$null = [McpDlgClick]::EnumWindows({ param($h,$l)
  $p = 0; [void][McpDlgClick]::GetWindowThreadProcessId($h, [ref]$p)
  if ($p -ne $target -or -not [McpDlgClick]::Shown($h)) { return $true }
  if ([McpDlgClick]::C($h) -cne '#32770' -or [McpDlgClick]::T($h) -cne $expectedTitle) { return $true }
  $buttons = New-Object System.Collections.ArrayList
  $allButtons = New-Object System.Collections.ArrayList
  $texts = New-Object System.Collections.ArrayList
  $null = [McpDlgClick]::EnumChildWindows($h, { param($c,$m)
    $cls = [McpDlgClick]::C($c)
    if ($cls -match 'Button') {
      $label = (([McpDlgClick]::T($c)) -replace '&','').Trim()
      $null = $allButtons.Add($label)
      if ($label -ceq $expectedButton) { $null = $buttons.Add([int64]$c) }
    } elseif ($cls -match 'Edit|Static') {
      $t = [McpDlgClick]::Body($c); if ($t.Trim().Length -gt 0) { $null = $texts.Add($t) }
    }
    return $true }, [IntPtr]::Zero)
  $null = $dialogs.Add([pscustomobject]@{ handle = [int64]$h; buttons = @($buttons); allButtons = @($allButtons); text = (@($texts) -join "\`n") })
  return $true }, [IntPtr]::Zero)
$dialogCount = $dialogs.Count
$buttonCount = if ($dialogCount -eq 1) { @($dialogs[0].buttons).Count } else { 0 }
if ($dialogCount -ne 1) {
  [pscustomobject]@{ clicked=$false; dialogMatches=$dialogCount; buttonMatches=$buttonCount; reason='expected exactly one matching dialog' } | ConvertTo-Json -Compress
  exit 0
}
if ($buttonCount -ne 1) {
  [pscustomobject]@{ clicked=$false; dialogMatches=$dialogCount; buttonMatches=$buttonCount; reason='expected exactly one matching button' } | ConvertTo-Json -Compress
  exit 0
}
# Re-check at the OS boundary, right before the click, so a dialog swapped in
# after the server's own check is still refused. Same rules as
# nativeDialogClickRefusal(); missing patterns fail closed.
$d = $dialogs[0]
$refusal = $null
if (-not $refuseTitle -or -not $refuseText) { $refusal = 'human-only dialog: refusal rules missing' }
elseif (@($d.allButtons).Count -ne 1) { $refusal = 'human-only dialog: it offers more than one choice' }
elseif ($expectedTitle -match $refuseTitle) { $refusal = 'human-only dialog: title looks like an agreement, consent or account prompt' }
elseif ([string]::IsNullOrWhiteSpace($d.text)) { $refusal = 'human-only dialog: its text cannot be read, so it cannot be ruled out as an agreement' }
elseif ($d.text -match $refuseText) { $refusal = 'human-only dialog: text looks like an agreement, certification or account prompt' }
if ($refusal) {
  [pscustomobject]@{ clicked=$false; dialogMatches=$dialogCount; buttonMatches=$buttonCount; reason=$refusal } | ConvertTo-Json -Compress
  exit 0
}
$result = [IntPtr]::Zero
$sent = [McpDlgClick]::SendMessageTimeoutW([IntPtr]$dialogs[0].buttons[0], 0x00F5, [IntPtr]::Zero, [IntPtr]::Zero, 2, 3000, [ref]$result)
$clicked = $sent -ne [IntPtr]::Zero
[pscustomobject]@{ clicked=$clicked; dialogMatches=$dialogCount; buttonMatches=$buttonCount; reason=$(if ($clicked) { $null } else { 'BM_CLICK timed out or failed' }) } | ConvertTo-Json -Compress
`;

/** Only the exact affirmative button used by this guarded tool is allowed. */
export function isAllowedNativeDialogButton(button: string): boolean {
  return button.replaceAll("&", "").trim() === "OK";
}

// Dialogs that record a person's own decision (copyright certification, terms,
// consent, sign-in/account prompts) are human-only: the AI never answers them,
// whatever confirm says. Kept as plain pattern text so the same rules run
// both here and inside DIALOG_CLICK_PS (.NET regex, case-insensitive there too).
// Japanese terms too: many editor tools in this ecosystem show Japanese
// prompts. Keep in sync with ModalProbe.HumanOnlyTitle (C#).
const ACCOUNT_PROMPT =
  "(?<![a-z])(?:account|(?:log|sign)[\\s‐‑-]*(?:in|out))(?![a-z])" +
  "|アカウント|ログイン|ログアウト|サインイン|サインアウト";
export const NATIVE_DIALOG_REFUSE_TITLE =
  "copyright|agree|terms|consent|certif|ownership|licen[cs]e|eula|privacy|rights" +
  "|同意|規約|著作権|権利|ライセンス|使用許諾|利用許諾|プライバシー|承諾|宣誓|" + ACCOUNT_PROMPT;
export const NATIVE_DIALOG_REFUSE_TEXT =
  "certify|by clicking|agree|terms of|copyright|necessary rights|consent|ownership" +
  "|同意|規約|著作権|権利|ライセンス|使用許諾|利用許諾|承諾|宣誓|保証します|" + ACCOUNT_PROMPT;

/**
 * Why native_dialog must not click this dialog, or undefined when it may.
 * Fail closed: only a single-button notice whose text could be read and does
 * not look like an agreement is ever clickable. An OK/Cancel decision such as
 * VRChat's "Copyright ownership agreement" is refused even when its body text
 * cannot be read, and so is any notice whose text cannot be read.
 */
export function nativeDialogClickRefusal(d: {
  title: string;
  buttons: string[];
  text?: string;
}): string | undefined {
  if (d.buttons.length !== 1) {
    return "human-only dialog: it offers more than one choice";
  }
  if (new RegExp(NATIVE_DIALOG_REFUSE_TITLE, "i").test(d.title)) {
    return "human-only dialog: title looks like an agreement, consent or account prompt";
  }
  if (!d.text || d.text.trim().length === 0) {
    return "human-only dialog: its text cannot be read, so it cannot be ruled out as an agreement";
  }
  if (new RegExp(NATIVE_DIALOG_REFUSE_TEXT, "i").test(d.text)) {
    return "human-only dialog: text looks like an agreement, certification or account prompt";
  }
  return undefined;
}

/**
 * Click one exact native dialog button owned by one Unity process. This is an
 * editorless OS operation so it still works while Unity's main thread is held
 * by the modal loop. It never guesses a title/button and never clicks a
 * negative or destructive choice.
 */
export async function clickNativeDialogButton(
  pid: number,
  title: string,
  button: string,
): Promise<NativeDialogClickResult> {
  const base = { pid, title, button, dialogMatches: 0, buttonMatches: 0 };
  if (process.platform !== "win32") {
    return { ...base, clicked: false, reason: "native dialog clicking is Windows-only" };
  }
  if (!Number.isInteger(pid) || pid <= 0) {
    return { ...base, clicked: false, reason: "pid must be a positive integer" };
  }
  if (title.length === 0 || title.length > 256) {
    return { ...base, clicked: false, reason: "title must contain 1..256 characters" };
  }
  if (!isAllowedNativeDialogButton(button)) {
    return { ...base, clicked: false, reason: "only the exact OK button is allowed" };
  }
  const stdout = await runPowerShell(DIALOG_CLICK_PS, {
    UNITY_MCP_DIALOG_PID: String(pid),
    UNITY_MCP_DIALOG_TITLE: title,
    UNITY_MCP_DIALOG_BUTTON: button,
    UNITY_MCP_DIALOG_REFUSE_TITLE: NATIVE_DIALOG_REFUSE_TITLE,
    UNITY_MCP_DIALOG_REFUSE_TEXT: NATIVE_DIALOG_REFUSE_TEXT,
  });
  if (stdout === null) return { ...base, clicked: false, reason: "dialog click helper failed" };
  try {
    const parsed = JSON.parse(stdout.trim().replace(/^\uFEFF/, "")) as {
      clicked?: unknown;
      dialogMatches?: unknown;
      buttonMatches?: unknown;
      reason?: unknown;
    };
    return {
      ...base,
      clicked: parsed.clicked === true,
      dialogMatches:
        typeof parsed.dialogMatches === "number" ? parsed.dialogMatches : 0,
      buttonMatches:
        typeof parsed.buttonMatches === "number" ? parsed.buttonMatches : 0,
      ...(typeof parsed.reason === "string" && parsed.reason.length > 0
        ? { reason: parsed.reason }
        : {}),
    };
  } catch {
    return { ...base, clicked: false, reason: "dialog click helper returned invalid data" };
  }
}

/** What a script printed; null when it failed. The server goes on meanwhile. */
function runPowerShell(script: string, env: Record<string, string> = {}): Promise<string | null> {
  return new Promise<string | null>((resolve) => {
    execFile(
      windowsProgram("powershell"),
      ["-NoProfile", "-NonInteractive", "-Command", script],
      { encoding: "utf8", timeout: 20_000, windowsHide: true, env: { ...process.env, ...env } },
      (err, stdout) => resolve(err ? null : stdout),
    );
  }).catch(() => null); // Windows can also refuse the spawn before there is a callback.
}

/**
 * Visible standard dialogs owned by a pid, read from the OS (no plugin
 * needed), the ones that wait for somebody first. null when they could not be
 * read, which off Windows is always so: not the same as "no dialog".
 */
export async function describeNativeDialogs(pid: number): Promise<NativeDialog[] | null> {
  if (process.platform !== "win32") return null;
  const stdout = await runPowerShell(DIALOG_PROBE_PS.replace("__PID__", String(pid)));
  return stdout === null ? null : parseNativeDialogs(stdout);
}

/** Unity counts in the title of a window that shows how far it is. Same rule as ModalProbe.BusyCounter. */
const BUSY_COUNTER = /\(busy for [0-9:]+s?\)/;

/** What DIALOG_PROBE_PS printed ("[]" for no dialog); null when it is not that. */
export function parseNativeDialogs(stdout: string): NativeDialog[] | null {
  let parsed: unknown;
  try {
    parsed = JSON.parse(stdout.trim().replace(/^\uFEFF/, ""));
  } catch {
    return null;
  }
  const out: NativeDialog[] = [];
  for (const d of Array.isArray(parsed) ? (parsed as unknown[]) : [parsed]) {
    if (typeof d !== "object" || d === null) continue;
    const o = d as { title?: unknown; buttons?: unknown; text?: unknown; progress?: unknown };
    if (typeof o.title !== "string" || o.title.length === 0) continue;
    const body = typeof o.text === "string" ? o.text.trim() : "";
    const dialog: NativeDialog = {
      title: o.title,
      buttons: Array.isArray(o.buttons) ? o.buttons.filter((b): b is string => typeof b === "string") : [],
      ...(body.length > 0 ? { text: body.slice(0, 1000) } : {}),
    };
    dialog.kind =
      o.progress === true || BUSY_COUNTER.test(o.title)
        ? "progress"
        : nativeDialogClickRefusal(dialog) !== undefined
          ? "human-only"
          : "decision";
    out.push(dialog);
  }
  return [...out.filter((d) => d.kind !== "progress"), ...out.filter((d) => d.kind === "progress")];
}

/**
 * Wait for an editor process, but not for a question it asks: that stays up until
 * somebody answers it. A question counts once it was seen twice, so that a window
 * which closes by itself does not end the wait.
 */
export async function waitForEditor(o: {
  signal?: AbortSignal;
  done: () => boolean;
  /** The editor has ended. Believed after 10 s: Unity also ends to start itself again. */
  gone?: () => Promise<boolean>;
  deadline: number;
  /** When to look for a question first. A look starts a PowerShell, so not all the time. */
  lookAfterMs: number;
  dialogs: () => Promise<NativeDialog[] | null>;
  sleep: (ms: number) => Promise<void>;
}): Promise<{ done: boolean; gone?: boolean; dialogs: NativeDialog[] | null }> {
  let look = Date.now() + o.lookAfterMs;
  let before: string[] = [];
  let goneAt: number | undefined;
  while (!o.done()) {
    o.signal?.throwIfAborted();
    const now = Date.now();
    if ((await o.gone?.()) !== true) goneAt = undefined;
    else if (now - (goneAt ??= now) >= 10_000) return { done: false, gone: true, dialogs: [] };
    const last = now >= o.deadline;
    if (last || now >= look) {
      const dialogs = await o.dialogs();
      const asked = (dialogs ?? []).filter((d) => d.kind !== "progress").map((d) => d.title);
      if (last || asked.some((title) => before.includes(title))) {
        return o.done() ? { done: true, dialogs: [] } : { done: false, dialogs };
      }
      before = asked;
      look = Date.now() + (asked.length > 0 ? 3_000 : 10_000);
    }
    await o.sleep(1_000);
  }
  return { done: true, dialogs: [] };
}

const PROCESS_LIST_OPTIONS = {
  encoding: "utf8",
  timeout: 15_000,
  windowsHide: true,
  maxBuffer: 8 * 1024 * 1024,
} as const;

/** The program that lists the processes, one "<pid> <command line>" per line. */
function processList(): [string, string[]] {
  if (process.platform !== "win32") return ["ps", ["-axo", "pid=,command="]];
  // Without UTF-8, a project folder with a Japanese name comes back garbled and matches nothing.
  const script =
    "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; $ErrorActionPreference = 'Stop'; " +
    "Get-CimInstance Win32_Process -Filter \"Name='Unity.exe'\" | " +
    'ForEach-Object { "$($_.ProcessId)`t$($_.CommandLine)" }';
  return [windowsProgram("powershell"), ["-NoProfile", "-NonInteractive", "-Command", script]];
}

/** The lines of processList() that are about Unity. */
export function parseProcessList(stdout: string, platform: NodeJS.Platform = process.platform): OsProcessLine[] {
  const out: OsProcessLine[] = [];
  for (const line of stdout.replace(/^\uFEFF/, "").split(/\r?\n/)) {
    const m = /^\s*(\d+)[ \t]+(.*)$/.exec(line);
    if (m?.[1] === undefined || m[2] === undefined) continue;
    if (platform !== "win32" && !m[2].toLowerCase().includes("unity")) continue;
    out.push({ pid: Number.parseInt(m[1], 10), cmd: m[2], ...(platform === "win32" ? {} : { posixProject: null }) });
  }
  return out;
}

/** null when the list could not be read. */
export async function unityProcesses(projectPath?: string): Promise<OsProcessLine[] | null> {
  const lines = await new Promise<OsProcessLine[] | null>((resolve) => {
    execFile(...processList(), PROCESS_LIST_OPTIONS, (err, stdout) =>
      resolve(err ? null : parseProcessList(stdout)),
    );
  }).catch(() => null); // The OS can also refuse to start the listing command synchronously.
  // Only a request to signal the editor needs proof. It may be starting up without a lock yet.
  if (lines === null || process.platform === "win32" || !projectPath) return lines;
  if (process.platform === "linux") {
    await Promise.all(lines.map(async (line) => {
      try {
        line.posixProject = linuxEditorProject(await fs.promises.readFile(`/proc/${line.pid}/cmdline`, "utf8"));
      } catch {
        // The process ended or its arguments are private. Never fall back to ps.
      }
    }));
  } else if (process.platform === "darwin" && unityLockHeld(projectPath)) {
    // macOS has no /proc. Ask which Unity actually holds this project's lock.
    const lock = path.join(projectPath, "Temp", "UnityLockfile");
    const owners = await new Promise<string[]>((resolve) => {
      execFile("/usr/sbin/lsof", ["-nP", "-a", "-c", "/^Unity$/", "-t", "--", lock],
        PROCESS_LIST_OPTIONS, (err, stdout) => resolve(err ? [] : stdout.trim().split(/\s+/)));
    }).catch((): string[] => []);
    for (const line of lines) {
      if (owners.includes(String(line.pid)) && editorProjectOf(line.cmd) !== undefined) line.posixProject = projectPath;
    }
  }
  return lines;
}

/**
 * OS-level fallback: pid of THE running interactive Unity editor whose
 * -projectPath equals this project (exact samePath match; batch/import-worker
 * processes excluded - F-7). Covers editors the registry cannot see - Safe
 * Mode or a failed plugin compile, exactly the states quit/cleanup exist for.
 * undefined: there is none (or no single one); null: that could not be found out.
 */
export async function findUnityPidByProject(projectPath: string): Promise<number | null | undefined> {
  const lines = await unityProcesses();
  return lines === null ? null : pickUnityEditorPid(lines, projectPath);
}

/**
 * The pid of the live editor in the discovery registry that has this project
 * open: one whose plugin has loaded.
 */
export function registeredEditorOn(projectPath: string): number | undefined {
  let entries: string[] = [];
  try {
    entries = fs.readdirSync(registryDir());
  } catch {
    return undefined; // no registry dir yet
  }
  for (const name of entries) {
    if (!name.endsWith(".json")) continue;
    try {
      const file = path.join(registryDir(), name);
      const parsed = JSON.parse(fs.readFileSync(file, "utf8")) as {
        projectPath?: string;
        pid?: number;
      };
      if (!parsed.projectPath || typeof parsed.pid !== "number") continue;
      if (!samePath(parsed.projectPath, projectPath)) continue;
      // An elevated or other user's editor (EPERM) counts as alive.
      if (editorAlive(parsed.pid, fs.statSync(file).mtimeMs)) return parsed.pid;
      // the entry of an editor that is gone: not an open editor
    } catch {
      // unreadable/corrupt entry - resilience over strictness (2.5.0 rule)
    }
  }
  return undefined;
}

/**
 * Is a Unity editor open on this project? Two-stage (F-1):
 *   1. discovery registry with pid liveness - gives the pid, but only sees
 *      editors where the plugin loaded;
 *   2. Temp/UnityLockfile - Unity's own truth, catches Safe-Mode/compile-fail
 *      editors the registry misses (the state that once let clean_library
 *      delete Library/Bee under a live editor).
 * Deleting Library folders under a running editor is how projects get
 * corrupted, so the cleaner refuses while this returns open:true.
 */
export function editorOpenOn(projectPath: string): {
  open: boolean;
  pid?: number;
  source?: "registry" | "lockfile";
} {
  const pid = registeredEditorOn(projectPath);
  if (pid !== undefined) return { open: true, pid, source: "registry" };
  return unityLockHeld(projectPath) ? { open: true, source: "lockfile" } : { open: false };
}

// ---- P1-3: Unity editor lifecycle (editorless layer) -----------------------

export interface EditorRegistryEntry {
  projectPath: string;
  projectName?: string;
  pid: number;
  port?: number;
  alive: boolean;
}

/** Discovery-registry entries with pid liveness resolved (stale entries kept, flagged dead). */
export function readEditorRegistry(): EditorRegistryEntry[] {
  let names: string[];
  try {
    names = fs.readdirSync(registryDir());
  } catch {
    return [];
  }
  const out: EditorRegistryEntry[] = [];
  for (const name of names) {
    if (!name.endsWith(".json")) continue;
    try {
      const file = path.join(registryDir(), name);
      const parsed = JSON.parse(fs.readFileSync(file, "utf8")) as {
        projectPath?: string;
        projectName?: string;
        pid?: number;
        port?: number;
      };
      if (!parsed.projectPath || typeof parsed.pid !== "number") continue;
      const alive = editorAlive(parsed.pid, fs.statSync(file).mtimeMs);
      out.push({
        projectPath: parsed.projectPath,
        projectName: parsed.projectName,
        pid: parsed.pid,
        port: typeof parsed.port === "number" ? parsed.port : undefined,
        alive,
      });
    } catch {
      // corrupt entry: skip (resilience over strictness)
    }
  }
  return out;
}

/** m_EditorVersion from ProjectSettings/ProjectVersion.txt, or null. */
export function projectEditorVersion(projectPath: string): string | null {
  try {
    const t = fs.readFileSync(
      path.join(projectPath, "ProjectSettings", "ProjectVersion.txt"),
      "utf8",
    );
    return /m_EditorVersion:\s*(\S+)/.exec(t)?.[1] ?? null;
  } catch {
    return null;
  }
}

/**
 * Version of an installed editor, from the header of a data file every
 * Windows editor has - the folder can have any name - else from the path (the
 * Hub names the folder after the version).
 */
export function editorVersionOf(exe: string): string | null {
  const version = /\d{4,}\.\d+\.\d+[abfp]\d+(?:c\d+)?/;
  try {
    const file = fs.openSync(
      path.join(path.dirname(exe), "Data", "Resources", "unity_builtin_extra"),
      "r",
    );
    try {
      const head = Buffer.alloc(96);
      fs.readSync(file, head, 0, head.length, 0);
      const hit = version.exec(head.toString("latin1"));
      if (hit) return hit[0];
    } finally {
      fs.closeSync(file);
    }
  } catch {
    // another layout (macOS, Linux)
  }
  return version.exec(exe)?.[0] ?? null;
}

export interface ResolvedEditor {
  exe: string | null;
  source: "editor_path" | "vcc" | "hub" | "none";
  /** m_EditorVersion of the project. */
  projectVersion: string | null;
  /** Version of `exe`. */
  editorVersion: string | null;
}

/**
 * Locate the Unity.exe for a project: explicit editor_path > an editor VCC
 * knows > the Unity Hub install path. Only an explicit path can have another
 * version than the project; the caller decides about that.
 */
export function resolveUnityExe(projectPath: string, explicit?: string): ResolvedEditor {
  const projectVersion = projectEditorVersion(projectPath);
  const found = (exe: string, source: ResolvedEditor["source"]): ResolvedEditor => ({
    exe,
    source,
    projectVersion,
    editorVersion: editorVersionOf(exe),
  });
  if (explicit) {
    // L-5 (audit): editor_path used to accept ANY existing executable - this
    // tool would then spawn it. Constrain to a Unity editor binary by name.
    const base = path.basename(explicit).toLowerCase();
    const isUnity = base === "unity.exe" || base === "unity";
    return isUnity && fs.existsSync(explicit)
      ? found(explicit, "editor_path")
      : { exe: null, source: "editor_path", projectVersion, editorVersion: null };
  }
  if (projectVersion !== null) {
    for (const exe of vccEditors()) {
      if (fs.existsSync(exe) && editorVersionOf(exe) === projectVersion) return found(exe, "vcc");
    }
    const programFiles = process.env.ProgramFiles ?? "C:/Program Files";
    const hub = path.join(programFiles, "Unity", "Hub", "Editor", projectVersion, "Editor", "Unity.exe");
    if (fs.existsSync(hub)) return found(hub, "hub");
  }
  return { exe: null, source: "none", projectVersion, editorVersion: null };
}

/** Every Unity.exe path in VCC's settings; newer versions fill preferredUnityEditors only. */
function vccEditors(): string[] {
  try {
    const raw = fs.readFileSync(vccSettingsPath(), "utf8");
    const settings = JSON.parse(raw.replace(/^\uFEFF/, "")) as Record<string, unknown>;
    const listed = Array.isArray(settings.unityEditors) ? settings.unityEditors : [];
    return [
      ...listed.map((e) => (e as { path?: unknown } | null)?.path ?? e),
      ...Object.values(settings.preferredUnityEditors ?? {}),
      settings.pathToUnityExe,
    ].filter((p): p is string => typeof p === "string" && p.length > 0);
  } catch {
    return []; // no readable VCC settings
  }
}

/**
 * The variables for a Unity that this server starts. Many AI apps give an MCP
 * server only a short list of them, without ProgramData - and without that one
 * Unity's package manager ends at once, so Unity stops at "Unity Package
 * Manager Error" before the project is open. Windows sets these for every
 * program; what is missing is put back, what is set stays as it is.
 */
export function unityEnvironment(
  env: NodeJS.ProcessEnv = process.env,
  platform: NodeJS.Platform = process.platform,
): NodeJS.ProcessEnv {
  if (platform !== "win32") return env;
  const value = (name: string): string | undefined =>
    Object.entries(env).find(([key, v]) => v && key.toLowerCase() === name.toLowerCase())?.[1];
  const drive = value("SystemDrive") ?? "C:";
  const windows = value("SystemRoot") ?? `${drive}\\Windows`;
  const usual = {
    ProgramData: `${drive}\\ProgramData`,
    ALLUSERSPROFILE: `${drive}\\ProgramData`,
    windir: windows,
    ComSpec: `${windows}\\System32\\cmd.exe`,
  };
  return { ...env, ...Object.fromEntries(Object.entries(usual).filter(([name]) => !value(name))) };
}

/**
 * Spawn a detached editor with -projectPath (argv array keeps spaced paths
 * intact). Deliberately NEVER -openfile: it left Unity at 0 s CPU and
 * unresponsive for 18 minutes in the 2026-08-09 field session - open scenes
 * after startup via EditorSceneManager instead.
 */
export function launchUnity(projectPath: string, exe: string): { pid: number } {
  const child = spawn(exe, ["-projectPath", projectPath], {
    detached: true,
    stdio: "ignore",
    env: unityEnvironment(),
  });
  // M-4 (kimi audit): an async spawn failure (exe deleted/EACCES after the
  // resolve) emits 'error' with no listener and takes the whole MCP server
  // down. A detached launch failure surfaces naturally as "never became
  // ready" (no lockfile, no registry entry) - swallow, don't crash.
  child.on("error", () => {});
  child.unref();
  if (typeof child.pid !== "number") throw new Error("Unity spawn returned no pid");
  return { pid: child.pid };
}

/** What became of a request to a process to end. */
interface EndRequest {
  requested: boolean;
  detail: string;
}

function taskkill(pid: number, ...more: string[]): Promise<EndRequest> {
  return new Promise((resolve) => {
    execFile(
      windowsProgram("taskkill"),
      ["/PID", String(pid), ...more],
      { encoding: "utf8", timeout: 15_000, windowsHide: true },
      (err, stdout, stderr) => {
        const said = `${stdout}${stderr}`.trim();
        // It writes in the code page of the console: Japanese text does not arrive as text here.
        resolve({ requested: err === null, detail: said.includes("\uFFFD") ? "" : said });
      },
    );
  });
}

/** Why a request to an editor went nowhere although it runs. */
export function notPassedOn(what: string): string {
  return process.platform === "win32"
    ? `Windows did not pass on the request ${what}: Unity runs as administrator and this server does not, or in a session without a screen (ssh)`
    : `the request ${what} was refused: Unity runs as another user`;
}

/**
 * Graceful close first: taskkill without /F posts WM_CLOSE. Off Windows
 * (where taskkill does not exist and quit could never succeed) SIGTERM is
 * the equivalent request.
 */
export async function closeProcessGracefully(pid: number): Promise<EndRequest> {
  if (process.platform !== "win32") return signalProcess(pid, "SIGTERM");
  return taskkill(pid);
}

/** Forced kill - can corrupt Library; only after a graceful attempt. */
export async function killProcess(pid: number): Promise<EndRequest> {
  if (process.platform !== "win32") return signalProcess(pid, "SIGKILL");
  return taskkill(pid, "/F");
}

function signalProcess(pid: number, signal: NodeJS.Signals): EndRequest {
  try {
    process.kill(pid, signal);
    return { requested: true, detail: `${signal} sent to pid ${pid}` };
  } catch (err) {
    return { requested: false, detail: `${signal} to pid ${pid} failed: ${(err as Error).message}` };
  }
}

// M-5 (kimi audit): this used to be a second implementation that treated
// EPERM as dead while discovery.ts treats it as alive - quit could misreport
// its outcome depending on which copy answered. Single source of truth now
// (editorOpenOn/readEditorRegistry included).
export { pidAlive };

/**
 * M-3 (kimi audit): a registry pid is only evidence, not proof - a crashed
 * editor's stale entry plus OS pid reuse could point taskkill at an innocent
 * process, also at the editor of another project. Confirm that it is a Unity
 * with this project before ending it. null: that could not be found out.
 */
export async function isUnityPid(pid: number, projectPath: string): Promise<boolean | null> {
  const lines = await unityProcesses(projectPath);
  return lines === null ? null : hasProjectOpen(lines, pid, projectPath);
}

/** Whether `pid` is a Unity that has this project open, as far as its command line says. */
export function hasProjectOpen(lines: readonly OsProcessLine[], pid: number, projectPath: string): boolean {
  const line = lines.find((p) => p.pid === pid);
  if (line === undefined) return false;
  if (line.posixProject !== undefined) return samePosixProject(line.posixProject, projectPath);
  const opened = projectArgument(line.cmd);
  return opened === null || !path.isAbsolute(opened) || samePath(opened, projectPath);
}

/**
 * Delete DERIVED editor caches after a package write. Scope is deliberately
 * narrow: Library/Bee and Library/ScriptAssemblies - the two that leave the
 * next start in Safe Mode ("Unable to resolve reference 'UniTask'") when
 * stale. Library/PackageCache and Library/ArtifactDB re-import for tens of
 * minutes and are never touched.
 */
export async function cleanDerivedLibrary(
  projectPath: string,
): Promise<{ cleaned: string[]; absent: string[]; skipped?: boolean; reason?: string }> {
  const cleaned: string[] = [];
  const absent: string[] = [];
  for (const name of ["Bee", "ScriptAssemblies"]) {
    const target = path.join(projectPath, "Library", name);
    if (fs.existsSync(target)) {
      // Unity can start while we wait for the preceding folder to be removed.
      if (editorOpenOn(projectPath).open) {
        return { cleaned, absent, skipped: true, reason: "Unity opened the project. Close it before cleaning the remaining caches." };
      }
      await fs.promises.rm(target, { recursive: true, force: true, maxRetries: 10, retryDelay: 250 });
      cleaned.push(`Library/${name}`);
    } else {
      absent.push(`Library/${name}`);
    }
  }
  return { cleaned, absent };
}
