// Why there is nothing to connect to: the Unity editors that are open on this PC without a
// live registry entry, and what each of them is missing. Asked only when no editor was
// found, because it starts a PowerShell.
import * as fs from "node:fs";
import * as path from "node:path";
import { localDataDir } from "./config.js";
import { registryFileName } from "./protocol.js";
import { describeNativeDialogs, editorProjectOf, unityProcesses, type NativeDialog } from "./vcc.js";

export interface OpenEditor {
  pid: number;
  /** null: its command line does not say. */
  project: string | null;
  /** What keeps it from connecting. Names no project, so that doctor can print it. */
  missing: string;
  /** Windows that are up in it, a question first. */
  dialogs?: NativeDialog[];
}

/** Said wherever unreachableEditors() answers null. */
export const EDITORS_UNKNOWN =
  "The programs that run on this PC could not be listed: an editor that is open but not connected would not be named here";

const PACKAGE = "com.tunasync.unity-mcp";
const MENU = "Tools > TunaSync Unity MCP";
const NO_MENU =
  "If the menu is missing, check the Console for script errors and the package location (including any file: link)";

/** The OS side; replaced in tests. */
export const editorScan = { processes: unityProcesses, dialogs: describeNativeDialogs };

/** VCC puts the package into Packages, Unity's own package manager names it in the manifest. */
function hasPackage(project: string): boolean {
  if (fs.existsSync(path.join(project, "Packages", PACKAGE, "package.json"))) return true;
  try {
    return fs.readFileSync(path.join(project, "Packages", "manifest.json"), "utf8").includes(`"${PACKAGE}"`);
  } catch {
    return false;
  }
}

/** The plugin's ConsentStore: true, false, or undefined when nobody has decided yet. */
function consent(project: string): boolean | undefined {
  try {
    const file = path.join(localDataDir(), "UnityMCP", "consent", registryFileName(path.resolve(project)));
    const record = JSON.parse(fs.readFileSync(file, "utf8").replace(/^\uFEFF/, "")) as { enabled?: unknown };
    return record.enabled === true;
  } catch {
    return undefined;
  }
}

/** Title of the question in Bootstrap.PromptForConsent. */
const CONSENT_TITLE = "TunaSync Unity MCP";

async function describe(pid: number, project: string | null): Promise<OpenEditor> {
  const seen = await editorScan.dialogs(pid);
  const dialogs = seen ?? [];
  const asked = dialogs.filter((d) => d.kind !== "progress");
  const other = asked.some((d) => d.title !== CONSENT_TITLE);
  const because = (missing: string): OpenEditor => ({
    pid,
    project,
    missing: other ? `Unity shows a dialog that waits for the user (see dialogs). After that: ${missing}` : missing,
    ...(dialogs.length > 0 ? { dialogs } : {}),
  });
  if (project === null || !fs.existsSync(path.join(project, "ProjectSettings"))) {
    return because("it is not known which project it has open");
  }
  if (!hasPackage(project)) {
    return because(
      "TunaSync Unity MCP is not installed in this project. Add it in VCC (Manage Project) or ALCOM. " +
        "For plain Unity, use Package Manager > + > Add package from git URL. " +
        "For a local file: link, choose Add package from disk and select the package's package.json",
    );
  }
  if (fs.existsSync(path.join(project, "UnityMCP.disabled"))) {
    return because(`turned off by UnityMCP.disabled. Open ${MENU} > Creator Console and click Enable. ${NO_MENU}`);
  }
  const allowed = consent(project);
  if (allowed !== true && asked.some((d) => d.title === CONSENT_TITLE)) {
    return because(`Unity asks right now whether to enable it: the user presses "Enable" (有効にする) in the window "${CONSENT_TITLE}"`);
  }
  if (allowed !== true) {
    return because(
      allowed === false
        ? `not enabled for this project, the user chose so: ${MENU} > Enable For This Project in Unity turns it on. ${NO_MENU}`
        : `not enabled for this project yet: Unity asks once, when it has finished starting (before 2.7.0 only after a ` +
            `click on its window), and the user presses "Enable" (有効にする). ${MENU} > Enable For This Project does the ` +
            "same. " + NO_MENU,
    );
  }
  const stopped = `Unity MCP may be stopped in its window. Open ${MENU} > Creator Console and click Enable to restart.`;
  if (other) return because(`it usually connects by itself. ${stopped}`);
  return because(
    dialogs.length > 0
      ? `Unity is still starting or importing: try again when that is done. ${stopped}`
      : `${stopped} If Unity is still starting or compiling, wait. ` +
          (seen === null ? "Check the editor for a dialog. " : "") +
          NO_MENU,
  );
}

/**
 * The editors on this PC that are not among `connected` (their pids), at most five.
 * null when the processes could not be listed.
 */
export async function unreachableEditors(connected: readonly number[] = []): Promise<OpenEditor[] | null> {
  const lines = await editorScan.processes();
  if (lines === null) return null;
  const found: Array<Promise<OpenEditor>> = [];
  for (const { pid, cmd } of lines) {
    const project = editorProjectOf(cmd);
    if (project === undefined || connected.includes(pid)) continue;
    // Off Windows the list holds every program with "unity" in its command line.
    if (project === null && process.platform !== "win32") continue;
    if (found.length < 5) found.push(describe(pid, project?.replaceAll("\\", "/") ?? null));
  }
  return Promise.all(found);
}
