// Registry discovery: scan the registry folder (config.registryDir, e.g.
// %LOCALAPPDATA%\UnityMCP\registry\*.json) for live plugin listeners and
// resolve a project selector to exactly one entry.

import { spawnSync } from "node:child_process";
import * as fs from "node:fs";
import * as path from "node:path";
import { normalizeProjectPath, type RegistryEntry } from "./protocol.js";
import { makeError, type UnityMcpError } from "./errors.js";
import { windowsProgram, type Config } from "./config.js";

/** Entries whose registry file mtime is older than this are treated as dead. */
export const STALE_REGISTRY_MS = 150_000;
export const REGISTRY_SCHEMA_VERSION = 1;

// "unresponsive" = pid alive but registry heartbeat stalled: a blocked main
// thread (modal dialog, long import, Thread.Sleep) or a hung editor. It
// still listens on its port, so it counts as open (isOpen). (F-11: was labeled
// "stale", which read as "no Unity found" while the editor was merely blocked.)
export type DeadReason = "schema_mismatch" | "pid_dead" | "unresponsive";

export interface DiscoveredProject {
  entry: RegistryEntry;
  file: string;
  mtimeMs: number;
  alive: boolean;
  reason?: DeadReason;
}

/** The editor runs, blocked or not. */
export function isOpen(d: DiscoveredProject): boolean {
  return d.alive || d.reason === "unresponsive";
}

export function pidAlive(pid: number): boolean {
  if (!Number.isInteger(pid) || pid <= 0) return false;
  try {
    process.kill(pid, 0);
    return true;
  } catch (err) {
    // EPERM means the process exists but is not ours - still alive.
    return (err as NodeJS.ErrnoException).code === "EPERM";
  }
}

/** Which program has a process id. An object, so that tests can replace the question to the system. */
export const programs = {
  known: new Map<number, { name: string | null; at: number }>(),
  /** "Unity.exe", ".../MacOS/Unity"; null when the system does not say. */
  nameOf(pid: number): string | null {
    const windows = process.platform === "win32";
    const [command, args] = windows
      ? [windowsProgram("tasklist"), ["/FI", `PID eq ${pid}`, "/FO", "CSV", "/NH"]]
      : ["ps", ["-p", String(pid), "-o", "comm="]];
    const r = spawnSync(command as string, args as string[], {
      encoding: "utf8",
      timeout: 5_000,
      windowsHide: true,
    });
    if (r.status !== 0 || !r.stdout) return null;
    const name = windows ? /^\s*"([^"]+)"/.exec(r.stdout)?.[1] : r.stdout.trim();
    return name ? name : null;
  },
};
const PROGRAM_TTL_MS = 60_000;

/** Unity itself; not the Hub, the shader compiler and the other helpers with its name. */
function isUnity(program: string): boolean {
  return /(?:unity|tuanjie)[^\\/]*$/i.test(program) && !/(?:hub|shader|crash|package|licens)[^\\/]*$/i.test(program);
}

/**
 * Whether the editor that wrote a registry file still runs. The process id
 * alone does not tell: a crashed editor leaves its file behind, and the system
 * gives the number to some other program sooner or later. So without a
 * heartbeat the program is looked up - it takes a fraction of a second, once a
 * minute. When the system does not say, the editor counts as running.
 */
export function editorAlive(pid: number, mtimeMs: number, now: number = Date.now()): boolean {
  if (!pidAlive(pid)) return false;
  if (now - mtimeMs <= STALE_REGISTRY_MS) return true;
  let program = programs.known.get(pid);
  if (program === undefined || now - program.at > PROGRAM_TTL_MS) {
    program = { name: programs.nameOf(pid), at: now };
    programs.known.set(pid, program);
  }
  return program.name === null || isUnity(program.name);
}

function isRegistryEntry(x: unknown): x is RegistryEntry {
  if (typeof x !== "object" || x === null) return false;
  const o = x as Record<string, unknown>;
  return (
    typeof o.schemaVersion === "number" &&
    typeof o.port === "number" &&
    typeof o.projectPath === "string" &&
    typeof o.projectName === "string" &&
    typeof o.pid === "number"
  );
}

/** Read every registry json; malformed files are skipped, dead ones flagged. */
export function scanRegistry(cfg: Config, now: number = Date.now()): DiscoveredProject[] {
  return scan(cfg, now, false);
}

/** null: no entry, or a damaged one. "held": there is one, but another program keeps it from being read. */
function readEntry(file: string): { mtimeMs: number; entry: RegistryEntry } | "held" | null {
  let mtimeMs: number;
  let content: string;
  try {
    mtimeMs = fs.statSync(file).mtimeMs;
    content = fs.readFileSync(file, "utf8");
  } catch (err) {
    return (err as NodeJS.ErrnoException).code === "ENOENT" ? null : "held";
  }
  try {
    const entry: unknown = JSON.parse(content);
    return isRegistryEntry(entry) ? { mtimeMs, entry } : null;
  } catch {
    return null;
  }
}

function scan(cfg: Config, now: number, needAll: boolean): DiscoveredProject[] {
  const incomplete = () => makeError(
    "PROJECT_AMBIGUOUS",
    "Could not read the full list of Unity projects. Try again or give the full project path.",
    { retryable: true },
  );
  let names: string[];
  try {
    names = fs.readdirSync(cfg.registryDir);
  } catch (err) {
    if (needAll && (err as NodeJS.ErrnoException).code !== "ENOENT") throw incomplete();
    return [];
  }
  const out: DiscoveredProject[] = [];
  for (const name of names) {
    if (!name.toLowerCase().endsWith(".json")) continue;
    const file = path.join(cfg.registryDir, name);
    let record = readEntry(file);
    // A heartbeat can lock a live editor's file for a moment. A rival that is
    // missing changes which project wins, even for a remembered fragment.
    if (record === "held") record = readEntry(file);
    if (record === "held" && needAll && /^[0-9a-f]{8}\.json$/i.test(name)) throw incomplete();
    if (record === null || record === "held") continue;
    const { mtimeMs, entry: parsed } = record;
    let alive = true;
    let reason: DeadReason | undefined;
    if (parsed.schemaVersion !== REGISTRY_SCHEMA_VERSION) {
      alive = false;
      reason = "schema_mismatch";
    } else if (!editorAlive(parsed.pid, mtimeMs, now)) {
      alive = false;
      reason = "pid_dead";
    } else if (now - mtimeMs > STALE_REGISTRY_MS) {
      alive = false;
      reason = "unresponsive";
    }
    out.push({ entry: parsed, file, mtimeMs, alive, ...(reason ? { reason } : {}) });
  }
  return out;
}

interface Candidate {
  projectPath: string;
  projectName: string;
  port: number;
  pid: number;
  unityVersion: string;
  /** Absent = alive; otherwise why the entry is not connectable right now. */
  reason?: DeadReason;
}

function candidateOf(e: RegistryEntry, reason?: DeadReason): Candidate {
  return {
    projectPath: e.projectPath,
    projectName: e.projectName,
    port: e.port,
    pid: e.pid,
    unityVersion: e.unityVersion,
    ...(reason !== undefined ? { reason } : {}),
  };
}

/**
 * A selector with a path separator names a location, not a name fragment.
 * Checked on the raw text: normalization strips a trailing separator, and
 * "VRChat/" or "C:\\" must still count as paths.
 */
function isPathSelector(sel: string): boolean {
  return /[\\/]/.test(sel);
}

/** "c:/x", "/home/x", "//server/share" (normalized): only that exact location. */
function isAbsoluteSelector(normSel: string): boolean {
  return normSel.startsWith("/") || /^[a-z]:(\/|$)/.test(normSel);
}

/**
 * The selector names this project exactly:
 * - an absolute path: that location and nothing else;
 * - a relative path ("VRChat/Manuka", "Projects/Avatar"): whole folder names
 *   inside the project path - never part of a folder name, so
 *   "Projects/Avatar" cannot reach ".../Avatar2";
 * - a bare name: the project folder or the project name, exactly.
 */
export function namesExactly(e: RegistryEntry, sel: string): boolean {
  const p = normalizeProjectPath(e.projectPath);
  const normSel = normalizeProjectPath(sel);
  if (p === normSel) return true;
  if (isPathSelector(sel)) {
    if (isAbsoluteSelector(normSel)) return false;
    return ("/" + p + "/").includes("/" + normSel + "/");
  }
  return p.endsWith("/" + normSel) || e.projectName.toLowerCase() === sel.toLowerCase();
}

/** The registered projects that a selector names exactly, also after a crash. */
export function exactlyNamed(cfg: Config, sel: string): RegistryEntry[] {
  return scan(cfg, Date.now(), true)
    .filter((d) => namesExactly(d.entry, sel))
    .map((d) => d.entry);
}

/** The only hit, undefined for none, PROJECT_AMBIGUOUS for several. */
function theOne(hits: DiscoveredProject[], several: string): RegistryEntry | undefined {
  if (hits.length > 1) {
    throw makeError("PROJECT_AMBIGUOUS", several, {
      detail: { candidates: hits.map((d) => candidateOf(d.entry, d.reason)) },
    });
  }
  return hits[0]?.entry;
}

/**
 * Resolve a selector to exactly one open editor.
 * Order: exact (see namesExactly) -> the exactly named project is registered
 * but down: report that, never a different project -> path selectors stop there
 * -> name fragments fall back to substring match (path or name). Without a
 * selector: the only open editor.
 *
 * A blocked editor is open: it still answers status, logs and jobs, the calls
 * that need its main thread wait or end as BUSY_MODAL with the name of the
 * dialog, and no other project is ever taken in its place.
 */
export function resolveProject(cfg: Config, selector?: string): RegistryEntry {
  // A blank selector is none: the default counts, never just any open editor.
  const sel = selector?.trim() ? selector : cfg.projectSelector;
  const fullPath = sel !== undefined && isPathSelector(sel) && isAbsoluteSelector(normalizeProjectPath(sel));
  const scanned = scan(cfg, Date.now(), !fullPath);
  return resolveScannedProject(cfg, scanned, sel);
}

/** Use the same selection rules on the snapshot that doctor has already probed. */
export function resolveScannedProject(
  cfg: Config,
  scanned: readonly DiscoveredProject[],
  sel: string | undefined,
): RegistryEntry {
  const open = scanned.filter(isOpen);
  const notFound = (message: string): UnityMcpError =>
    makeError("PROJECT_NOT_FOUND", message, {
      detail: {
        candidates: scanned.map((d) => candidateOf(d.entry, d.reason)),
        registryDir: cfg.registryDir,
      },
    });

  if (sel === undefined) {
    const only = theOne(open, `${open.length} Unity projects are running; pass a project selector`);
    if (only === undefined) throw notFound("no running Unity Editor with the UnityMCP plugin found");
    return only;
  }

  const matching = (hits: DiscoveredProject[]): RegistryEntry | undefined =>
    theOne(hits, `selector "${sel}" matches ${hits.length} projects`);
  const named = scanned.filter((d) => namesExactly(d.entry, sel));
  const exact = matching(named.filter(isOpen));
  if (exact !== undefined) return exact;

  // The exactly named project is registered but not running. Say so - never
  // substitute another project whose path or name merely contains the
  // selector: a pooled client is pinned by full path and re-resolves on every
  // reconnect, so a fuzzy fallback here silently moved it to e.g. ".../Avatar2".
  if (named.length > 0) {
    throw notFound(
      named.some((d) => d.reason === "schema_mismatch")
        ? `the Unity project "${sel}" is registered by an incompatible plugin version ` +
            "(registry schema mismatch) - update the Unity package"
        : `the Unity project "${sel}" is not running (its editor exited)`,
    );
  }

  // A path names a location: no fuzzy fallback.
  if (isPathSelector(sel)) throw notFound(`no running Unity project with Unity MCP on at "${sel}"`);

  const normSel = normalizeProjectPath(sel);
  const needle = sel.toLowerCase();
  const part = matching(
    open.filter(
      ({ entry }) =>
        normalizeProjectPath(entry.projectPath).includes(normSel) ||
        entry.projectName.toLowerCase().includes(needle),
    ),
  );
  if (part === undefined) throw notFound(`no running Unity project with Unity MCP on matches "${sel}"`);
  return part;
}
