// Streaming mode (配信モード): one env var locks every destructive / publishing
// tool and masks user-identifying filesystem paths in tool output, so a
// screen-shared session cannot leak paths or fire irreversible operations.
//
// Scope: this is a server-side gate. It covers everything an MCP client can
// reach through this server. A process talking TCP to the plugin directly is
// not covered (the per-user token still limits that to the same OS user).
//
// UNITY_MCP_STREAM_MODE=1        enable
// UNITY_MCP_STREAM_MASK=a;b;c    extra literal terms to mask (project names etc.)

import type { CallToolResult } from "@modelcontextprotocol/sdk/types.js";
import { serverIdentity } from "./version.js";

export interface StreamModeState {
  enabled: boolean;
  /** Extra literal terms replaced with "****" in all tool output. */
  masks: string[];
}

export const STREAM_DISABLED: StreamModeState = { enabled: false, masks: [] };

const TRUTHY = new Set(["1", "true", "on", "yes"]);

export function loadStreamMode(env: NodeJS.ProcessEnv = process.env): StreamModeState {
  const enabled = TRUTHY.has((env.UNITY_MCP_STREAM_MODE ?? "").trim().toLowerCase());
  const masks = (env.UNITY_MCP_STREAM_MASK ?? "")
    .split(";")
    .map((s) => s.trim())
    .filter((s) => s.length > 0);
  return { enabled, masks };
}

/** Tools fully locked while streaming (destructive or publishing). */
export const STREAM_LOCKED_TOOLS: ReadonlySet<string> = new Set([
  "execute_editor_command", // arbitrary C# = arbitrary side effects
  "ndmf_bake_run", // writes assets
  "vrc_upload", // publishing path (locked even for dry_run: keep the surface zero)
  "vpm_manage", // modifies projects / shells out (locked whole: keep the surface zero)
  "unity_editor", // process control + enumerates every project on the machine
  "asset_import", // writes into the project (can overwrite assets)
  "native_dialog", // presses a button in the editor (can let a blocked operation continue)
  "vcc_project", // F-27: enumerates every project on the machine (WIP names leak on stream)
]);

/**
 * Returns a human-readable lock reason when the call must be refused under
 * stream mode, or null when it may proceed.
 */
export function streamLockReason(
  toolName: string,
  args: Record<string, unknown>,
  state: StreamModeState,
): string | null {
  if (!state.enabled) return null;
  if (STREAM_LOCKED_TOOLS.has(toolName)) {
    return `tool '${toolName}' is locked while streaming mode is on`;
  }
  if (toolName === "session_lease" && args.action === "takeover") {
    return "session_lease takeover is locked while streaming mode is on";
  }
  return null;
}

export function streamLockedResult(reason: string): CallToolResult {
  const message =
    `${reason}. ` +
    "UNITY_MCP_STREAM_MODE is set for this server process (streaming safety: " +
    "destructive/publishing tools are disabled and paths are masked). " +
    "To unlock, unset UNITY_MCP_STREAM_MODE and restart the MCP server.";
  // F-17: same server identity block as fail() responses.
  return {
    content: [
      { type: "text", text: `[STREAM_MODE_LOCKED] ${message}` },
      {
        type: "text",
        text: JSON.stringify(
          {
            error: { code: "STREAM_MODE_LOCKED", message, retryable: false },
            server: serverIdentity(),
          },
          null,
          2,
        ),
      },
    ],
    isError: true,
  };
}

// ---- path / term masking ----------------------------------------------------

// Any slash direction (tolerates JSON-escaped "\\"), any letter case. Only the
// user-name path segment is masked; bare words are never touched, so e.g.
// "TOKEN" can never be mangled by the default rules. Windows user names may
// contain spaces (incl. U+3000), so the segment runs to the next character a
// user name can never contain - stopping at the first space leaked "Smith" of
// "John Smith" (and "太郎" of "田中　太郎"). It does not reach into the next path
// of the text, whose own name would stay readable.
const NOT_NEXT_PATH = String.raw`(?![A-Za-z]?:[\\/])`;
const NAME = String.raw`[^\\/"[\]:;|=,+*?<>\r\n]+${NOT_NEXT_PATH}`;
// Also as WSL names the drives.
const USER_DIR_RE = new RegExp(String.raw`((?:[A-Za-z]:|/mnt/[A-Za-z])[\\/]+Users[\\/]+)${NAME}`, "gi");
// The same below other folders (a backup), on another PC (\\host\Users\<name>,
// \\host\C$\Users\<name>) and on a NAS (\\host\homes\<name>): first the whole path,
// then the names in it. A URL is none: more than one letter before its colon. Nor is the
// rest of a relative path, which has a double back-slash in JSON.
const WINDOWS_PATH_RE = new RegExp(
  String.raw`(?:(?<![A-Za-z]{2})[A-Za-z]:|(?:(?<![\w:\\/])|(?<=\\[nrt])|(?<=file:))[\\/]{2,}[^\\/\s"']+)` +
    String.raw`(?:[\\/]+[^\\/"[\]:;|=,+?<>\r\n]+${NOT_NEXT_PATH})+`,
  "gi",
);
const USER_IN_PATH_RE = new RegExp(String.raw`([\\/](?:Users|homes)[\\/]+)${NAME}`, "gi");
// macOS /Users/<name> and Linux /home/<name>, also of another disk or a NAS that is
// mounted there. Not inside URLs or words, but after a line break, which is "\n" in JSON.
const MOUNTED = String.raw`(?:Volumes|mnt|media)/[^\\/\s"':]+|System/Volumes/Data|mnt|var(?:/services)?`;
const POSIX_HOME_RE = new RegExp(
  String.raw`(?:(?<![\w.~-])|(?<=\\[nrt]))(/(?:Users|home|Volumes/homes(?:-\d+)?|(?:${MOUNTED})/(?:Users|homes?))/)` +
    String.raw`[^\\/\s"'<>|:;,=+*?[\]]+`,
  "gi",
);

function jsonEscaped(term: string): string {
  return term.split("\\").join("\\\\");
}

export function maskText(text: string, state: StreamModeState): string {
  if (!state.enabled) return text;
  let out = text
    .replace(USER_DIR_RE, (_m, prefix: string) => `${prefix}****`)
    .replace(WINDOWS_PATH_RE, (p) => p.replace(USER_IN_PATH_RE, (_m, prefix: string) => `${prefix}****`))
    .replace(POSIX_HOME_RE, (_m, prefix: string) => `${prefix}****`);
  for (const term of state.masks) {
    if (term.length === 0) continue;
    out = out.split(term).join("****");
    const esc = jsonEscaped(term);
    if (esc !== term) out = out.split(esc).join("****");
  }
  return out;
}

/** Mask every text content entry of a tool result (errors included). */
export function maskResult(res: CallToolResult, state: StreamModeState): CallToolResult {
  if (!state.enabled) return res;
  const content = res.content.map((c) =>
    c.type === "text" ? { ...c, text: maskText(c.text, state) } : c,
  );
  return { ...res, content };
}
