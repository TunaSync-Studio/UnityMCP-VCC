import * as fs from "node:fs";
import * as path from "node:path";

// Single source for the server's own version (package.json mirrors it).
export const SERVER_VERSION = "2.7.0";

// Injected by esbuild at bundle time (F-13); absent when running from src
// (tsx dev / vitest), which is exactly the information "dev" conveys.
declare const __UNITY_MCP_BUILD_TS__: string | undefined;
export const SERVER_BUILD_TS: string =
  typeof __UNITY_MCP_BUILD_TS__ !== "undefined" ? __UNITY_MCP_BUILD_TS__ : "dev";

type Version = string | null | undefined;

/** Below 0: a is older than b. 0 as well when one of them is unknown or a test build. */
function compareReleases(a: Version, b: Version): number {
  const parts = (version: Version): number[] =>
    (/^(\d+)\.(\d+)\.(\d+)$/.exec(version ?? "") ?? []).slice(1).map(Number);
  const [x, y] = [parts(a), parts(b)];
  return x.length === 0 || y.length === 0 ? 0 : (x.map((n, i) => n - y[i]!).find((d) => d !== 0) ?? 0);
}

/** The version of the package that VCC or ALCOM has put into the project, or null. */
export function packageOnDisk(projectPath: string | null | undefined): string | null {
  if (!projectPath) return null;
  try {
    const file = path.join(projectPath, "Packages", "com.tunasync.unity-mcp", "package.json");
    const { version } = JSON.parse(fs.readFileSync(file, "utf8")) as { version?: unknown };
    return typeof version === "string" ? version : null;
  } catch {
    return null;
  }
}

/** Updated while Unity was open, and nobody has gone back to its window since: what to do, or null. */
export function reloadNote(running: Version, onDisk: Version): string | null {
  if (compareReleases(onDisk, running) <= 0) return null;
  return (
    `TunaSync Unity MCP ${onDisk} is in the project already, but Unity still runs ${running}: it has not taken ` +
    "the new files in yet. Run AssetDatabase.Refresh() with execute_editor_command (or ask the user to click " +
    'on the Unity window), then call unity_health_check with wait:"compile_idle". If nothing has changed ' +
    "after that, ask the user to restart Unity."
  );
}

/**
 * What to tell somebody whose Unity package is of another release, or null.
 * npx updates this server by itself, VCC updates the package only when asked:
 * after a release most projects have an older package for a while.
 */
export function pairingNote(
  pluginVersion: Version,
  server: string = SERVER_VERSION,
  onDisk: Version = null,
): string | null {
  const diff = compareReleases(pluginVersion, server);
  if (diff === 0) return null;
  return diff < 0
    ? (reloadNote(pluginVersion, onDisk) ??
        `This project has the Unity package ${pluginVersion}, this server is ${server}. They are ` +
          "released together: ask the user to update TunaSync Unity MCP in VCC (Manage Project). " +
          "Until then recipes may fail and real uploads are refused.")
    : `This server is ${server}, the Unity package of this project ${pluginVersion}. They are ` +
        "released together: after a restart of the AI client npx fetches the newer server.";
}

/** Process start marker: distinguishes two processes of the same build. */
export const SERVER_STARTED_AT: string = new Date().toISOString();

/**
 * F-13: identity block for unity_health_check. Answers "which server build
 * and which process am I actually talking to" from the response alone.
 */
export function serverIdentity(): {
  version: string;
  build: string;
  pid: number;
  startedAt: string;
} {
  return {
    version: SERVER_VERSION,
    build: SERVER_BUILD_TS,
    pid: process.pid,
    startedAt: SERVER_STARTED_AT,
  };
}
