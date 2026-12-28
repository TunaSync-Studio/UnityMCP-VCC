// Environment-driven configuration. Built once at import; tests build their
// own Config objects via loadConfig() or object literals.

import * as os from "node:os";
import * as path from "node:path";
import { loadStreamMode, type StreamModeState } from "./streamMode.js";

export interface Config {
  /** UNITY_MCP_PROJECT: default project selector (see resolveProject for the rules). */
  projectSelector: string | undefined;
  /** UNITY_MCP_REGISTRY_DIR override; default <localDataDir()>/UnityMCP/registry. */
  registryDir: string;
  /** UNITY_MCP_DEFAULT_TIMEOUT_MS; default 60000. */
  defaultTimeoutMs: number;
  /**
   * UNITY_MCP_RECIPES_DIR override for the recipe library. When unset the
   * library probes <bundleDir>/../recipes then <bundleDir>/../../recipes.
   */
  recipesDir?: string;
  /**
   * Streaming mode (UNITY_MCP_STREAM_MODE / UNITY_MCP_STREAM_MASK): locks
   * destructive/publishing tools and masks user paths in output. Absent in
   * hand-built test configs = disabled.
   */
  stream?: StreamModeState;
  /** UNITY_MCP_IMAGES=0: camera_capture answers with the path alone, for a model that cannot see. */
  images?: boolean;
}

/** Longest wait, the plugin's Dispatcher.MaxTimeoutMs. A timer above 2^31-1 ms would fire at once. */
export const MAX_TIMEOUT_MS = 24 * 60 * 60 * 1000;

/**
 * Base folder of the registry when it is not overridden. It mirrors the plugin's Environment.SpecialFolder
 * .LocalApplicationData so both sides agree without configuration:
 * %LOCALAPPDATA% on Windows; on macOS and Linux Unity's Mono answers
 * $XDG_DATA_HOME, else ~/.local/share (no macOS special case - checked against
 * Environment.UnixGetFolderPath in Unity's unity-2022.3-mbe Mono). Through
 * 2.6.8 the server used ~/AppData/Local there, so the two sides never met
 * unless UNITY_MCP_REGISTRY_DIR was set for both. An explicit LOCALAPPDATA is
 * still honored first on every platform.
 */
export function localDataDir(
  env: NodeJS.ProcessEnv = process.env,
  platform: NodeJS.Platform = process.platform,
): string {
  if (env.LOCALAPPDATA && env.LOCALAPPDATA.length > 0) return env.LOCALAPPDATA;
  if (platform === "win32") return path.join(os.homedir(), "AppData", "Local");
  if (env.XDG_DATA_HOME && env.XDG_DATA_HOME.length > 0) return env.XDG_DATA_HOME;
  return path.join(os.homedir(), ".local", "share");
}

/**
 * A program of Windows itself, by its full path. With the bare name Windows
 * takes a file of that name from the current folder first - the folder the AI
 * client was opened in, which can be anybody's project.
 */
export function windowsProgram(name: "powershell" | "tasklist" | "taskkill"): string {
  const system32 = path.win32.join(process.env.SystemRoot || "C:\\Windows", "System32");
  return name === "powershell"
    ? path.win32.join(system32, "WindowsPowerShell", "v1.0", "powershell.exe")
    : path.win32.join(system32, `${name}.exe`);
}

export function loadConfig(
  env: NodeJS.ProcessEnv = process.env,
  platform: NodeJS.Platform = process.platform,
): Config {
  const localAppData = localDataDir(env, platform);

  const registryDir =
    env.UNITY_MCP_REGISTRY_DIR && env.UNITY_MCP_REGISTRY_DIR.length > 0
      ? env.UNITY_MCP_REGISTRY_DIR
      : path.join(localAppData, "UnityMCP", "registry");

  const rawTimeout = Number(env.UNITY_MCP_DEFAULT_TIMEOUT_MS ?? "");
  const defaultTimeoutMs =
    Number.isFinite(rawTimeout) && rawTimeout > 0 ? Math.floor(rawTimeout) : 60_000;

  const rawSelector = env.UNITY_MCP_PROJECT?.trim();
  const projectSelector = rawSelector && rawSelector.length > 0 ? rawSelector : undefined;

  const rawRecipes = env.UNITY_MCP_RECIPES_DIR?.trim();

  return {
    projectSelector,
    registryDir,
    defaultTimeoutMs,
    ...(rawRecipes && rawRecipes.length > 0 ? { recipesDir: rawRecipes } : {}),
    stream: loadStreamMode(env),
    images: !/^(0|false|off|no)$/i.test((env.UNITY_MCP_IMAGES ?? "").trim()),
  };
}

/** Process-wide config, built once. */
export const config: Config = loadConfig();
