// MCP tool surface (19 tools as of v2.7.1). Tools are declared in a small table
// so later phases can append entries without touching the registration
// plumbing. Every handler is wrapped: UnityClient errors become
// "[CODE] message" content plus a structured detail JSON block - a tool never
// throws raw. Wire params are camelCase (snake_case is MCP-surface only).

import * as fs from "node:fs";
import * as path from "node:path";
import { z } from "zod";
import type { McpServer, ToolCallback } from "@modelcontextprotocol/sdk/server/mcp.js";
import type { CallToolResult, ToolAnnotations } from "@modelcontextprotocol/sdk/types.js";
import type { Config } from "../config.js";
import { isOpen } from "../discovery.js";
import { UnityMcpError, hintFor, makeError, nothingRan, toUnityMcpError } from "../errors.js";
import { EDITORS_UNKNOWN, unreachableEditors } from "../openEditors.js";
import {
  ARM_CLAIM_FEATURE,
  CAPTURE_POSITION_FEATURE,
  EVAL_ARGS_FEATURE,
  SCENE_BOUNDS_FEATURE,
  UPLOAD_VERIFIED_FEATURE,
  WORLD_AI_USAGE_FEATURE,
  hasFeature,
  pluginUpdateRequiredResult,
  type RequiredFeature,
} from "../pluginFeatures.js";
import type { CompileStatus, ErrorObj } from "../protocol.js";
import {
  argsNotGiven,
  parseRecipe,
  recipeTimeoutMs,
  recipeToRun,
  withArgsLine,
  withoutChatter,
} from "../recipeRun.js";
import type { RecipeEntry, RecipeLibrary } from "../recipes.js";
import { onlyBusy, type CallOptions, type UnityClient } from "../unity/client.js";
import type { ProjectPool } from "../unity/pool.js";
import { makeProgressBridge, type ProgressBridge, type ToolExtra } from "./progress.js";
import { SERVER_VERSION, packageOnDisk, pairingNote, serverIdentity } from "../version.js";
import {
  VRC_GET_INSTALL_HINT,
  VrcGetTimeoutError,
  cleanDerivedLibrary,
  clickNativeDialogButton,
  nativeDialogClickRefusal,
  closeProcessGracefully,
  createProject,
  defaultRunner,
  editorOpenOn,
  describeNativeDialogs,
  findUnityPidByProject,
  findVrcGet,
  isUnityPid,
  killProcess,
  launchUnity,
  listProjects,
  pidAlive,
  listTemplates,
  notPassedOn,
  projectInfo,
  readEditorRegistry,
  registerInVcc,
  registeredEditorOn,
  rejectFlagLike,
  resolveTemplate,
  resolveUnityExe,
  vpmActionSpec,
  waitForEditor,
  type NativeDialog,
  type VrcGetResult,
  type VrcGetRunner,
} from "../vcc.js";
import {
  STREAM_DISABLED,
  maskResult,
  maskText,
  streamLockReason,
  streamLockedResult,
  type StreamModeState,
} from "../streamMode.js";

export interface ToolContext {
  pool: ProjectPool;
  cfg: Config;
  recipes: RecipeLibrary;
}

const LIGHT_CALL_TIMEOUT_MS = 10_000;
const QUERY_CALL_TIMEOUT_MS = 30_000;
const CAPTURE_CALL_TIMEOUT_MS = 60_000;
const AUDIT_CALL_TIMEOUT_MS = 60_000;
const JOB_SUBMIT_TIMEOUT_MS = 15_000;
/** A best hit that answers less of the question than this seldom is what was meant. */
const WEAK_SHARE = 0.45;
/** Local slack past the wire job.wait timeout so the plugin answers first. */
const JOB_WAIT_SLACK_MS = 5_000;

// Older plugins write directly to this path, ignoring overwrite.
function checkCapturePath(project: string, requested: string, overwrite: boolean): void {
  const file = path.resolve(project, requested);
  if (!requested.toLowerCase().endsWith(".png") || requested.includes("\0")) {
    throw makeError("INVALID_PARAMS", "Choose a .png file for output_path.");
  }
  const existing = fs.statSync(file, { throwIfNoEntry: false });
  if (!existing) return;
  const signature = Buffer.from("89504e470d0a1a0a", "hex");
  const header = Buffer.alloc(signature.length);
  if (existing.isFile()) {
    const fd = fs.openSync(file, "r");
    try { fs.readSync(fd, header); } finally { fs.closeSync(fd); }
  }
  if (!header.equals(signature)) {
    throw makeError("INVALID_PARAMS", "This is not a PNG. Choose another file name.");
  }
  if (!overwrite && /^(Assets|Packages)[\\/]/i.test(path.relative(project, file))) {
    throw makeError("INVALID_PARAMS", "Project PNG already exists. Choose another file name or pass overwrite:true.");
  }
}

function ok(data: unknown): CallToolResult {
  return { content: [{ type: "text", text: JSON.stringify(data, null, 2) }] };
}

function okText(text: string): CallToolResult {
  return { content: [{ type: "text", text }] };
}

function fail(err: unknown): CallToolResult {
  const { obj } = toUnityMcpError(err);
  // F-13 completion: the moment you most need to know WHICH server answered
  // is when it answers with an error (BUSY_MODAL during a stale-build hunt),
  // so every error carries the server identity, not just health responses.
  const hint = hintFor(obj);
  return {
    content: [
      { type: "text", text: `[${obj.code}] ${obj.message}` + (hint ? `\n${hint}` : "") },
      { type: "text", text: JSON.stringify({ error: obj, server: serverIdentity() }, null, 2) },
    ],
    isError: true,
  };
}

function isCode(err: unknown, code: string): boolean {
  return err instanceof UnityMcpError && err.code === code;
}

function sleep(ms: number): Promise<void> {
  return new Promise((resolve) => {
    const t = setTimeout(resolve, ms);
    t.unref?.();
  });
}

/** Why a project counts as open although no plugin has registered for it. */
const HELD_WITHOUT_BRIDGE =
  "Unity has this project open (Temp/UnityLockfile), but is not connected: unity_health_check says what is missing. " +
  (process.platform === "win32"
    ? "If it lists no editor, a batch run of Unity has it open"
    : "If no Unity is running, the file is left over from a crash: delete it and try again");

const NOT_LISTED = "the programs that run on this PC could not be listed, so nothing was quit. Try again";

/** "Save scene?" [Save, Cancel] */
function dialogName(d: NativeDialog): string {
  return `"${d.title}"` + (d.buttons.length > 0 ? ` [${d.buttons.join(", ")}]` : "");
}

/**
 * The editors this server has started, by project. Two launches at the same time find no editor
 * both, and Unity needs a moment before the system lists it.
 */
const started = new Map<string, { pid: number; at: number }>();
const STARTED_JUST_NOW_MS = 60_000;

/** A list, not a tuple: not every client knows the schema of one. */
const pointArg = z.array(z.number()).length(3).optional();

const projectArg = z
  .string()
  .optional()
  .describe(
    "Project: a full path (that project only), a relative path of whole folder names, " +
      "or a project/folder name (exact first, else a unique substring). A selector keeps " +
      "meaning the project it first resolved to in this session. Optional when only one " +
      "Unity is running",
  );

// F-21: health verdict threshold for a stalled editor main thread. Keep in
// lockstep with the plugin's Dispatcher.BusyModalThresholdMs (3000).
const UNRESPONSIVE_TICK_MS = 3_000;

// vpm_manage shells out through this indirection so tests can inject a fake
// vrc-get without spawning processes.
let vpmRunner: VrcGetRunner = defaultRunner;
export function setVpmRunner(runner: VrcGetRunner): void {
  vpmRunner = runner;
}

/** F-22: vrc-get may print warnings before its final, standalone diagnostic. */
function isVpmNoop(run: VrcGetResult): boolean {
  return run.code === 1 && /(?:^|\n)nothing to do(?:\r?\n)*$/i.test(run.stderr);
}

/** path.isAbsolute accepts "\\x" on Windows, which means the drive the AI client was started on. */
function isFullPath(p: string): boolean {
  return process.platform === "win32"
    ? /^([A-Za-z]:[\\/]|[\\/]{2}[^\\/]+[\\/][^\\/]+)/.test(p)
    : path.isAbsolute(p);
}

/**
 * vpm_manage action:"create" - template copy + resolve + extras + VCC
 * registration. A failed copy names the partial folder. The follow-up
 * steps report their own exit codes instead of failing the whole call,
 * because at that point the project EXISTS and the
 * honest answer is "created, but step X needs a retry".
 */
async function vpmCreate(args: {
  project?: string;
  template?: string;
  unity?: string;
  packages?: string[];
  prerelease?: boolean;
  register?: boolean;
  timeout_ms: number;
}): Promise<CallToolResult> {
  if (!args.project) {
    return fail(
      new UnityMcpError({
        code: "INVALID_PARAMS",
        message: "vpm_manage create: 'project' (the NEW directory to make) is required",
        retryable: false,
      }),
    );
  }
  const project = args.project;
  let template: ReturnType<typeof resolveTemplate>;
  let extras: Array<{ label: string; argv: string[] }>;
  try {
    // L-2: every value below reaches a vrc-get argv.
    rejectFlagLike("create", "project", project);
    if (!isFullPath(project)) {
      throw new Error(
        "vpm_manage create: 'project' must be a full path - a relative one would end up in " +
          "whatever folder the AI client was started from",
      );
    }
    for (const pkg of args.packages ?? []) rejectFlagLike("create", "packages[]", pkg);
    template = resolveTemplate(args.template ?? "avatar", args.unity);
    extras = (args.packages ?? []).map((pkg) => {
      const [id, version] = pkg.split("@", 2);
      const spec = vpmActionSpec("add", {
        project,
        package: id,
        version,
        prerelease: args.prerelease,
        unity: template.unityVersion,
      });
      return { label: `add ${pkg}`, argv: spec.args };
    });
  } catch (err) {
    return fail(
      new UnityMcpError({
        code: "INVALID_PARAMS",
        message: (err as Error).message,
        retryable: false,
      }),
    );
  }
  if (vpmRunner === defaultRunner && findVrcGet() === null) {
    // resolve is integral to create (templates declare packages but lock
    // nothing), so require the CLI up front instead of leaving a half-set-up
    // project as a surprise. An injected runner (tests) spawns nothing.
    return fail(
      new UnityMcpError({
        code: "VRC_GET_NOT_FOUND",
        message: VRC_GET_INSTALL_HINT,
        retryable: false,
      }),
    );
  }
  let created;
  try {
    created = createProject(template, project);
  } catch (err) {
    return fail(
      new UnityMcpError({
        code: "INVALID_PARAMS",
        message: `vpm_manage create: ${(err as Error).message}`,
        retryable: false,
      }),
    );
  }

  const steps: Array<Record<string, unknown>> = [];
  const runStep = async (label: string, argv: string[]): Promise<void> => {
    try {
      const run = await vpmRunner(argv, args.timeout_ms);
      const step: Record<string, unknown> = { step: label, exitCode: run.code };
      if (run.code !== 0 && !isVpmNoop(run)) {
        step.stderr = run.stderr.slice(0, 4 * 1024);
        step.hint = `retry with vpm_manage action:'${label.startsWith("add") ? "add" : "resolve"}'`;
      } else if (run.code !== 0) {
        step.exitCode = 0;
        step.noop = true;
      }
      steps.push(step);
    } catch (err) {
      steps.push({ step: label, error: (err as Error).message });
    }
  };

  await runStep("resolve", vpmActionSpec("resolve", { project }).args);
  for (const { label, argv } of extras) await runStep(label, argv);

  const body: Record<string, unknown> = { ...created, steps };
  if (args.register !== false) {
    const reg = registerInVcc(project);
    body.vccRegistration = reg.registered ? {
      ...reg,
      note:
        "if VCC was running, it may rewrite settings.json on exit and drop this " +
        "entry - opening the project from VCC once re-registers it",
    } : reg;
  }
  body.next = steps.some((s) => s.exitCode !== 0)
    ? "Project created. Check the failed package steps and retry them before opening Unity."
    : "open the project in Unity (first import takes a while); the MCP plugin is NOT " +
      "included by default - run install-to-project or add the VPM package if you want it";
  return ok(body);
}

// ---- job flow helpers (shared by ndmf_bake_run / vrc_upload / eval jobs) ----

const JOB_SUMMARY_KEYS = [
  "jobId",
  "method",
  "state",
  "phase",
  "pct",
  "startedAt",
  "finishedAt",
  "updatedAt",
] as const;

/**
 * All-jobs listing: keep identity/progress fields, drop result/logs payloads
 * (a single eval job can carry hundreds of log entries). Full records stay
 * available via job_id or include_details:true.
 *
 * The REAL plugin answers job.status(all) with a BARE ARRAY of JobRecords
 * (JobManager.AllRecords()); a {jobs:[...]} wrapper is tolerated too. The
 * 2026-08-06 live retest (F-10) caught this fn matching only the wrapper the
 * mock happened to use - never trust a mock shape the plugin doesn't produce.
 */
function summarizeJobList(result: unknown): unknown {
  const wrapped =
    !Array.isArray(result) &&
    typeof result === "object" &&
    result !== null &&
    Array.isArray((result as Record<string, unknown>).jobs);
  const jobsRaw: unknown[] | null = Array.isArray(result)
    ? result
    : wrapped
      ? ((result as Record<string, unknown>).jobs as unknown[])
      : null;
  if (jobsRaw === null) return result;
  const jobs = jobsRaw.map((j) => {
    if (typeof j !== "object" || j === null) return j;
    const job = j as Record<string, unknown>;
    const out: Record<string, unknown> = {};
    for (const key of JOB_SUMMARY_KEYS) {
      if (job[key] !== undefined) out[key] = job[key];
    }
    if (job.state === "cancelled" && job.method === "eval.run" && job.phase === "execute") {
      out.message = job.message;
    }
    const err = job.error;
    if (typeof err === "object" && err !== null) {
      const e = err as Record<string, unknown>;
      out.error = { code: e.code, message: e.message };
    }
    return out;
  });
  return {
    ...(wrapped ? (result as Record<string, unknown>) : {}),
    jobs,
    summarized: true,
    hint: "pass job_id (or include_details:true) for full records incl. result/logs",
  };
}

function extractJobId(x: unknown): string | null {
  if (typeof x !== "object" || x === null) return null;
  const o = x as Record<string, unknown>;
  return typeof o.jobId === "string" && o.jobId.length > 0 ? o.jobId : null;
}

/** How to follow a job; with several editors open, job_status has to know in which one it runs. */
function jobStatusCall(client: UnityClient, jobId: string): string {
  return `job_status ${JSON.stringify({ job_id: jobId, project: client.getEntry()?.projectPath })}`;
}

/** A dialog in the plugin's words (ModalProbe). */
interface ModalInfo {
  title?: string;
  buttons?: string[];
  kind?: string;
}

/** The dialog in a sys.modal answer that somebody has to answer; null for none or a progress bar. */
function dialogForUser(answer: unknown): ModalInfo | null {
  if (typeof answer !== "object" || answer === null) return null;
  const { modal, modals } = answer as { modal?: ModalInfo | null; modals?: ModalInfo[] | null };
  const all = Array.isArray(modals) ? modals : modal ? [modal] : [];
  return all.find((m) => m.kind !== "progress") ?? null;
}

/** How often a wait for a job looks for a dialog (tests shorten it). */
export const dialogWatch = { everyMs: 5_000 };

/**
 * Resolves when Unity shows a dialog that waits for somebody, and never
 * otherwise. The job does not go on before it is answered, so waiting for its
 * end would only use up the time. Two looks in a row: a dialog that closes by
 * itself does not count.
 */
async function dialogOpened(client: UnityClient, stop: AbortSignal): Promise<ModalInfo> {
  const never = new Promise<never>(() => undefined);
  let seen: ModalInfo | null = null;
  for (;;) {
    await sleep(dialogWatch.everyMs);
    if (stop.aborted) return never;
    let dialog: ModalInfo | null;
    try {
      dialog = dialogForUser(
        await client.call("sys.modal", {}, { timeoutMs: LIGHT_CALL_TIMEOUT_MS, signal: stop }),
      );
    } catch (err) {
      if (isCode(err, "METHOD_NOT_FOUND")) return never; // plugin before 2.6.4
      continue;
    }
    if (dialog !== null && seen !== null && dialog.title === seen.title) return dialog;
    seen = dialog;
  }
}

/**
 * job.wait until the job ends or the time is over. A domain reload ends the
 * wait, and most jobs with it; the plugin knows afterwards how the job ended,
 * so the question is put again.
 */
async function jobEnd(
  client: UnityClient,
  jobId: string,
  timeoutMs: number,
  bridge: ProgressBridge,
  signal: AbortSignal,
): Promise<unknown> {
  const deadline = Date.now() + timeoutMs;
  let reload: unknown;
  for (;;) {
    const left = Math.max(1, deadline - Date.now());
    try {
      return await client.call(
        "job.wait",
        { jobId, timeoutMs: left },
        { timeoutMs: left + JOB_WAIT_SLACK_MS, onProgress: bridge.onProgress, signal },
      );
    } catch (err) {
      // The reload has ended most jobs, so what comes after it is no sign of a running one: a
      // busy editor, or a plugin before 2.7.0, which does not know the job for a moment.
      const unsure = isCode(err, "JOB_NOT_FOUND") || isCode(err, "TIMEOUT") || onlyBusy(err);
      if (reload !== undefined && unsure) throw reload;
      if (!isCode(err, "DOMAIN_RELOAD") || deadline - Date.now() < 1_000) throw err;
      reload = err;
      await sleep(250);
    }
  }
}

/**
 * Long-poll job.wait, forwarding plugin progress frames to MCP progress
 * notifications. On wait timeout the job is NOT cancelled - the jobId is
 * reported so the caller can poll job_status or cancel explicitly. The same
 * goes for a dialog that somebody has to answer first.
 */
async function waitForJob(
  client: UnityClient,
  jobId: string,
  timeoutMs: number,
  bridge: ProgressBridge,
  signal: AbortSignal,
  shape: (result: unknown) => unknown = (result) => result,
): Promise<CallToolResult> {
  const over = new AbortController(); // ends the wait, not the job
  const stop = AbortSignal.any([signal, over.signal]);
  const follow = jobStatusCall(client, jobId);
  try {
    const first = await Promise.race([
      jobEnd(client, jobId, timeoutMs, bridge, stop).then((result) => ({ result, dialog: null })),
      dialogOpened(client, stop).then((dialog) => ({ result: null, dialog })),
    ]);
    if (first.dialog !== null) {
      return ok({
        status: "waiting_for_user",
        jobId,
        dialog: first.dialog,
        message:
          `Unity shows the dialog "${first.dialog.title ?? ""}" and does not go on before it is ` +
          "answered. Ask the user to answer it in Unity; the job then goes on by itself. Follow it with " +
          `${follow} and do not submit it again.`,
      });
    }
    const { result } = first;
    if (typeof result === "object" && result !== null) {
      const rec = result as Record<string, unknown>;
      if ((rec.state === "failed" || rec.state === "cancelled") && rec.error !== undefined) {
        return fail(new UnityMcpError(rec.error as ErrorObj));
      }
    }
    return ok(shape(result));
  } catch (err) {
    // A job that keeps the main thread busy to the end of the wait is as alive
    // as one that reports progress.
    if (isCode(err, "TIMEOUT") || onlyBusy(err)) {
      return ok({
        status: "wait_timeout",
        jobId,
        message:
          `job.wait exceeded ${timeoutMs} ms. The job may still be running. ` +
          `Poll it with ${follow} or request cancellation with job_cancel. ` +
          "It was NOT cancelled implicitly.",
      });
    }
    const e = toUnityMcpError(err);
    if (e.code === "JOB_NOT_FOUND") throw e;
    // Any other failure (DOMAIN_RELOAD, UNITY_UNREACHABLE, a cancelled
    // wait...) ends the WAIT, not necessarily the job: it was accepted
    // plugin-side and can still be running. Keep the jobId so the caller
    // polls it instead of submitting the same job (upload, bake) again.
    // Never retryable: calling the tool again would submit a second job.
    const detail =
      typeof e.obj.detail === "object" && e.obj.detail !== null && !Array.isArray(e.obj.detail)
        ? (e.obj.detail as Record<string, unknown>)
        : e.obj.detail !== undefined
          ? { cause: e.obj.detail }
          : {};
    throw new UnityMcpError({
      ...e.obj,
      message:
        `${e.obj.message} (job ${jobId} was already submitted and may still be running: ` +
        `poll ${follow} before submitting it again)`,
      retryable: false,
      detail: { ...detail, jobId },
    });
  } finally {
    over.abort();
  }
}

/**
 * Time for Unity to take a job. More than JOB_SUBMIT_TIMEOUT_MS when the caller
 * has it: right after a script change Unity can be silent for longer than that.
 */
function submitTimeoutMs(waitMs: number): number {
  return Math.max(JOB_SUBMIT_TIMEOUT_MS, Math.min(waitMs, 60_000));
}

/**
 * What VRChat would not accept as a world's AI usage choice, or null. The
 * plugin checks the same rules (WorldAiUsage.cs); here they fail without a
 * round trip.
 */
function aiUsageProblem(args: {
  target: "avatar" | "world";
  ai_usage?: string[];
  ai_usage_details?: string;
}): string | null {
  const { ai_usage: usage, ai_usage_details: details } = args;
  if (usage === undefined && details === undefined) return null;
  if (args.target !== "world") return "ai_usage is for worlds only; VRChat does not ask for it on avatars";
  if (usage === undefined) return "ai_usage_details needs ai_usage";
  if (!usage.includes("none")) return null;
  if (usage.some((choice) => choice !== "none")) return "ai_usage 'none' cannot be combined with other choices";
  return details !== undefined ? "ai_usage_details cannot be combined with ai_usage 'none'" : null;
}

/** The client refused to send because CallOptions.requireWelcome was unmet. */
function isUnmetWelcome(err: unknown): boolean {
  if (!(err instanceof UnityMcpError) || err.code !== "VERSION_UNSUPPORTED") return false;
  const detail = err.obj.detail as { precondition?: unknown } | undefined;
  return detail?.precondition === "requireWelcome";
}

/**
 * What a call relies on - e.g. that the plugin itself asks for the permission of a
 * real upload (this server does not). The client looks at the connection that
 * carries the call, also after it has waited for a reload or a package update, and
 * sends nothing when a feature is missing.
 */
function requiring(features: readonly string[]): Pick<CallOptions, "requireWelcome"> {
  if (features.length === 0) return {};
  return { requireWelcome: (welcome) => features.every((feature) => hasFeature(welcome, feature)) };
}

/** The answer when `requiring` was not met; throws every other error again. */
function updateRequired(client: UnityClient, features: readonly RequiredFeature[], err: unknown): CallToolResult {
  const [first] = features;
  if (first === undefined || !isUnmetWelcome(err)) throw err;
  const welcome = client.getWelcome();
  return pluginUpdateRequiredResult(welcome, features.find((f) => !hasFeature(welcome, f)) ?? first);
}

/** What a caller has to know while the project's scripts do not compile: Unity itself works on. */
async function compileErrors(client: UnityClient, signal: AbortSignal): Promise<Record<string, unknown>> {
  const last = (await client
    .call("sys.compile.status", {}, { timeoutMs: LIGHT_CALL_TIMEOUT_MS, signal })
    .catch(() => null)) as CompileStatus | null;
  const errors = (last?.diagnostics ?? []).filter((d) => d.severity === "error").map((d) => d.text);
  return {
    detail:
      "Unity answers, but scripts of the project do not compile. Until that is fixed Unity goes on with the " +
      "scripts from before: changed scripts, new components and updated packages are not there yet, and neither " +
      "play mode nor an upload is possible. " +
      (errors.length > 0
        ? "compileErrors has the first errors. "
        : "Unity names the errors again when it compiles: " +
          "UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation() makes it do that. ") +
      "The recipe script_switch_off takes a script out that is not needed or cannot be mended",
    ...(errors.length > 0 ? { compileErrorCount: last?.errors ?? errors.length, compileErrors: errors.slice(0, 5) } : {}),
    ...(last?.truncated ? { diagnosticsTruncated: true } : {}),
  };
}

/** Codes after which nobody knows whether Unity took the request. */
const LOST_REPLY: ReadonlySet<string> = new Set(["DOMAIN_RELOAD", "TIMEOUT", "UNITY_UNREACHABLE"]);

async function runJob(
  client: UnityClient,
  method: string,
  params: unknown,
  timeoutMs: number,
  bridge: ProgressBridge,
  signal: AbortSignal,
  features: readonly RequiredFeature[] = [],
): Promise<CallToolResult> {
  let submitted: unknown;
  try {
    submitted = await client.call(
      "job.submit",
      { method, params },
      {
        timeoutMs: submitTimeoutMs(timeoutMs),
        signal,
        ...requiring(features),
      },
    );
  } catch (err) {
    const e = toUnityMcpError(err);
    if (!LOST_REPLY.has(e.code) || nothingRan(e)) throw err;
    throw new UnityMcpError({
      ...e.obj,
      message:
        `${e.obj.message} (Unity may have taken the job all the same: job_status without job_id ` +
        "lists it - look there before submitting it again)",
    });
  }
  const jobId = extractJobId(submitted);
  if (jobId === null) {
    return fail(
      makeError("PROTOCOL_ERROR", `job.submit for ${method} returned no jobId`, {
        detail: { submitted },
      }),
    );
  }
  return waitForJob(client, jobId, timeoutMs, bridge, signal);
}

// ---- registration plumbing ----

/**
 * Stream-mode wrapper for the SDK extra: progress notification messages can
 * carry paths (bake output dirs, capture paths), so they are masked too.
 * Handlers only ever touch _meta, signal and sendNotification, which is what
 * this shallow wrapper forwards.
 */
function maskProgressExtra(extra: ToolExtra, stream: StreamModeState): ToolExtra {
  const wrapped = {
    _meta: extra._meta,
    signal: extra.signal,
    sendNotification: (notification: Parameters<ToolExtra["sendNotification"]>[0]) => {
      if (notification.method === "notifications/progress") {
        const params = notification.params as Record<string, unknown>;
        if (typeof params.message === "string") {
          notification = {
            ...notification,
            params: { ...params, message: maskText(params.message, stream) },
          } as typeof notification;
        }
      }
      return extra.sendNotification(notification);
    },
  };
  return wrapped as unknown as ToolExtra;
}

type ToolRegistrar = (server: McpServer, ctx: ToolContext) => void;

// MCP hosts use these hints to distinguish retrieval from writes and public
// side effects. Mixed-action tools are classified by their most consequential
// mode: annotations cannot vary with arguments, so safety wins over convenience.
const READ_ONLY_TOOL = {
  readOnlyHint: true,
  destructiveHint: false,
  openWorldHint: false,
} as const satisfies ToolAnnotations;

const LOCAL_WRITE_TOOL = {
  readOnlyHint: false,
  destructiveHint: false,
  openWorldHint: false,
} as const satisfies ToolAnnotations;

const DESTRUCTIVE_LOCAL_TOOL = {
  readOnlyHint: false,
  destructiveHint: true,
  openWorldHint: false,
} as const satisfies ToolAnnotations;

const DESTRUCTIVE_OPEN_WORLD_TOOL = {
  readOnlyHint: false,
  destructiveHint: true,
  openWorldHint: true,
} as const satisfies ToolAnnotations;

const TOOL_ANNOTATIONS = {
  // Arbitrary C# can mutate/delete local data or reach external systems.
  execute_editor_command: DESTRUCTIVE_OPEN_WORLD_TOOL,
  // wake=true restores/focuses the editor, so this is not strictly read-only.
  unity_health_check: LOCAL_WRITE_TOOL,
  get_editor_state: READ_ONLY_TOOL,
  scene_query: READ_ONLY_TOOL,
  // output_path can overwrite an existing PNG.
  camera_capture: DESTRUCTIVE_LOCAL_TOOL,
  // Creates a unique baked prefab and leaves the source avatar untouched.
  ndmf_bake_run: LOCAL_WRITE_TOOL,
  // The same tool contains dry-run and real public-publish modes.
  vrc_upload: DESTRUCTIVE_OPEN_WORLD_TOOL,
  vrc_avatar_audit: READ_ONLY_TOOL,
  find_recipe: READ_ONLY_TOOL,
  // clear=true irreversibly clears buffered/editor logs.
  get_logs: DESTRUCTIVE_LOCAL_TOOL,
  session_lease: LOCAL_WRITE_TOOL,
  job_status: READ_ONLY_TOOL,
  job_cancel: DESTRUCTIVE_LOCAL_TOOL,
  vcc_project: READ_ONLY_TOOL,
  // remove can delete packages; create/add/resolve also mutate project files.
  vpm_manage: DESTRUCTIVE_LOCAL_TOOL,
  // launch spawns a process, quit terminates one (forced kill can corrupt
  // Library) - status alone would be read-only, strongest side wins.
  unity_editor: DESTRUCTIVE_LOCAL_TOOL,
  // Can dismiss a single-button error notice that blocks an external publish
  // already in progress (never a consent/certification prompt - those are
  // refused as human-only), so classify by the strongest side effect.
  native_dialog: DESTRUCTIVE_OPEN_WORLD_TOOL,
  // imports can overwrite existing assets at the same paths.
  asset_import: DESTRUCTIVE_LOCAL_TOOL,
  vrc_menu: READ_ONLY_TOOL,
} as const satisfies Record<string, ToolAnnotations>;

type ToolName = keyof typeof TOOL_ANNOTATIONS;

/**
 * Parsed-args type for a raw zod shape; mirrors the SDK's ShapeOutput for
 * zod v3 schemas (optional fields become `T | undefined`, key stays present).
 */
type ArgsOf<S extends z.ZodRawShape> = { [K in keyof S]: z.infer<S[K]> };

/** Declare one tool; wraps the handler so errors never escape raw. */
function tool<S extends z.ZodRawShape>(
  name: ToolName,
  description: string,
  schema: S,
  handler: (args: ArgsOf<S>, ctx: ToolContext, extra: ToolExtra) => Promise<CallToolResult>,
): ToolRegistrar {
  return (server, ctx) => {
    const cb = async (args: ArgsOf<S>, extra: ToolExtra): Promise<CallToolResult> => {
      // Some AI programs fill in every field and send "" for what they leave out.
      const given = args as { project?: unknown };
      if (typeof given.project === "string" && given.project.trim() === "") delete given.project;
      const stream = ctx.cfg.stream ?? STREAM_DISABLED;
      const lockReason = streamLockReason(name, args as Record<string, unknown>, stream);
      if (lockReason !== null) return streamLockedResult(lockReason);
      const wrappedExtra = stream.enabled ? maskProgressExtra(extra, stream) : extra;
      try {
        return maskResult(await handler(args, ctx, wrappedExtra), stream);
      } catch (err) {
        return maskResult(fail(err), stream);
      }
    };
    // SDK glue: ToolCallback<S> is a conditional type that stays deferred for
    // a generic S, so the correctly-shaped callback cannot be proven
    // assignable here without erasing the generic. The shapes match (same
    // args mapping, same extra, same CallToolResult).
    server.registerTool(
      name,
      { description, inputSchema: schema, annotations: TOOL_ANNOTATIONS[name] },
      cb as unknown as ToolCallback<S>,
    );
  };
}

// ---- tool table ----

const toolTable: readonly ToolRegistrar[] = [
  tool(
    "execute_editor_command",
    "Run C# in the Unity Editor (eval.run). Give your own code or name a C# recipe " +
      "from find_recipe and pass its args. Notes cannot run. " +
      "Statements are compiled with the usual editor usings; `await` works in them, " +
      "and compile errors name the lines of your code. Returns the result, the " +
      "captured logs, execution time and engine. Return the values you need: a Unity " +
      "object arrives as its type, name and path (a component, material, " +
      "ScriptableObject or importer returned by itself also with its fields), and " +
      "resultErrors names what could not be read. GameObject.Find can return the hidden " +
      "copy of an avatar that a preview keeps (NDMF): look among the root objects of the scene. " +
      "Undo groups recorded scene edits by call. It can miss changes to child order, components " +
      "added by project scripts, deletions and edits after await. Use Undo.DestroyObjectImmediate " +
      "to delete scene objects. " +
      "A changed asset is saved only after EditorUtility.SetDirty. " +
      "run_as_job=true runs it as a background job and waits for completion.",
    {
      recipe: z.string().optional().describe("Name of the recipe to run. Either this or code"),
      code: z
        .string()
        .optional()
        .describe(
          "C# source: statements that end with a return, or a full " +
            "'class EditorCommand { static object Execute() }' definition",
        ),
      args: z
        .object({})
        .passthrough()
        .optional()
        .describe('The recipe\'s parameters, e.g. {"avatarName": "Fox"}. Code of your own reads them from the JObject args'),
      timeout_ms: z
        .number()
        .int()
        .positive()
        .optional()
        .describe("Per-call timeout in ms (default 60000, longer for a recipe that is given waitSeconds)"),
      capture_logs: z
        .boolean()
        .optional()
        .describe(
          "Capture console logs during execution (default true; of many info messages while a " +
            "recipe runs only their number is returned)",
        ),
      run_as_job: z
        .boolean()
        .optional()
        .describe(
          "Run long operations as a background job. Recipes that need this do it automatically. " +
            "After a script reload, code that had not started may still run. Check job_status before retrying.",
        ),
      allow_play_mode: z
        .boolean()
        .optional()
        .describe(
          "Permit execution while the editor is in play mode (default false = " +
            "blocked with PLAY_MODE_ACTIVE, because play-mode scene edits revert " +
            "on exit while asset changes persist)",
        ),
      project: projectArg,
    },
    async (args, ctx, extra) => {
      const recipe = args.recipe !== undefined ? recipeToRun(ctx.recipes, args.recipe, args.args) : null;
      const code = args.code ?? recipe?.code;
      if (code === undefined || (args.code !== undefined && recipe !== null)) {
        throw makeError("INVALID_PARAMS", "nothing ran: give either recipe or code");
      }
      const { client } = ctx.pool.resolve(args.project);
      const timeoutMs = args.timeout_ms ?? recipeTimeoutMs(recipe?.args ?? {}, ctx.cfg.defaultTimeoutMs);
      const runAsJob = args.run_as_job ?? recipe?.entry.sync === "job";
      const shape = recipe !== null ? withoutChatter : (answer: unknown): unknown => answer;
      const bridge = makeProgressBridge(extra);
      try {
        const evalArgs = recipe?.args ?? args.args ?? {};
        const takesArgs = Object.keys(evalArgs).length > 0;
        const waits = recipe !== null && /\bawait\b/.test(code);
        const run = (source: string, handOver: boolean, features: RequiredFeature[]): Promise<unknown> =>
          client.call(
            "eval.run",
            {
              code: source,
              ...(handOver ? { args: evalArgs } : {}),
              captureLogs: args.capture_logs ?? true,
              ...(runAsJob ? { runAsJob: true } : {}),
              ...(args.allow_play_mode === true ? { allowPlayMode: true } : {}),
            },
            {
              timeoutMs: runAsJob ? submitTimeoutMs(timeoutMs) : timeoutMs,
              onProgress: bridge.onProgress,
              signal: extra.signal,
              ...requiring(features),
            },
          );
        let result: unknown;
        try {
          result = await run(code, takesArgs, takesArgs || waits ? [EVAL_ARGS_FEATURE] : []);
        } catch (err) {
          const older = isUnmetWelcome(err) && !waits ? withArgsLine(code, evalArgs) : null;
          if (older === null) return updateRequired(client, [EVAL_ARGS_FEATURE], err);
          result = await run(older, false, []);
        }
        if (runAsJob) {
          const jobId = extractJobId(result);
          if (jobId !== null) {
            return await waitForJob(client, jobId, timeoutMs, bridge, extra.signal, shape);
          }
          // Plugin executed inline despite runAsJob (small snippet): passthrough.
        }
        return ok(shape(result));
      } catch (err) {
        const { obj } = toUnityMcpError(err);
        const needs = recipe?.entry.requires ?? [];
        const hint =
          obj.code === "EVAL_COMPILE_ERROR" && needs.length > 0
            ? `this recipe needs ${needs.join(", ")} in the project: is it there?`
            : obj.code === "EVAL_RUNTIME_ERROR" && args.code !== undefined
              ? argsNotGiven(args.code, args.args ?? {})
              : obj.code === "TIMEOUT" && !nothingRan(toUnityMcpError(err))
                ? `the call had ${timeoutMs} ms; what it had begun in Unity may still go on, so look at the state ` +
                  "before you run it again. timeout_ms gives it longer, run_as_job lets it go on in the background"
                : undefined;
        if (hint === undefined) throw err;
        throw new UnityMcpError({ ...obj, message: `${obj.message} (${hint})` });
      } finally {
        bridge.done();
      }
    },
  ),

  tool(
    "unity_health_check",
    "Report Unity plugin health: discovery, TCP connection state and a live " +
      "sys.status snapshot. Every answer carries server{version, build, pid, " +
      "startedAt} identifying THIS server process/build. wake=true puts Unity's window " +
      "in front; verbose=true adds sys.info and, off stream, the registry listing.",
    {
      wake: z.boolean().optional().describe("Put Unity's window in front of the others first"),
      wait: z
        .enum(["none", "compile_idle"])
        .optional()
        .describe(
          "compile_idle waits until compilation, the script reload after it and a change into or " +
            "out of play mode are over and Unity answers again; status compile_errors: scripts do not compile",
        ),
      timeout_s: z.number().positive().optional().describe("Overall budget in seconds (default 30)"),
      verbose: z.boolean().optional().describe("Also fetch sys.info and, off stream, list the registry"),
      project: projectArg,
    },
    async (args, ctx, extra) => {
      const streaming = ctx.cfg.stream?.enabled;
      // Both the message and the error detail can name other projects.
      const healthError = (err: unknown): ErrorObj => {
        const error = toUnityMcpError(err).obj;
        if (!streaming) return error;
        const { code, retryable } = error;
        const message = code === "PROJECT_AMBIGUOUS"
          ? "Try again with the full project path."
          : code === "PROJECT_NOT_FOUND"
            ? "Open the intended project and check that Unity MCP is enabled."
            : "Check Unity and try again.";
        return { code, retryable, message };
      };
      const discovered = ctx.pool.listRegistry();
      const registry = streaming ? undefined : discovered.map((d) => ({
        projectPath: d.entry.projectPath,
        projectName: d.entry.projectName,
        port: d.entry.port,
        pid: d.entry.pid,
        unityVersion: d.entry.unityVersion,
        pluginVersion: d.entry.pluginVersion,
        alive: d.alive,
        ...(d.reason !== undefined ? { reason: d.reason } : {}),
      }));
      const connectable = discovered.filter(isOpen).map((d) => d.entry.pid);
      if (connectable.length === 0) {
        if (streaming) return ok({
          status: "no_unity",
          server: serverIdentity(),
          detail: "No Unity Editor is connected. Open the project and check that Unity MCP is enabled.",
        });
        const open = await unreachableEditors();
        // Left behind by an editor that did not close normally.
        const ended = discovered.filter((d) => d.reason === "pid_dead").map((d) => d.entry.projectName);
        return ok({
          status: "no_unity",
          server: serverIdentity(),
          detail:
            "no Unity Editor is connected. " +
            (ended.length > 0
              ? `The one that had ${ended.join(", ")} open is not running any more: it crashed or was ended. `
              : "") +
            (open === null
              ? EDITORS_UNKNOWN
              : open.length > 0
                ? `${ended.length > 0 ? "Another Unity" : "Unity"} is open, but not connected: ` +
                  "openEditors says what is missing. Tell the user"
                : "No Unity editor is open on this PC: the user opens the project, or " +
                  'unity_editor {action:"launch"} does it'),
          ...(open !== null && open.length > 0 ? { openEditors: open } : {}),
          registryDir: ctx.cfg.registryDir,
          registry,
        });
      }

      let resolved;
      try {
        resolved = ctx.pool.resolve(args.project);
      } catch (err) {
        const error = healthError(err);
        const ambiguous = error.code === "PROJECT_AMBIGUOUS";
        const open = ambiguous || streaming ? [] : await unreachableEditors(connectable);
        return ok({
          status: ambiguous ? "ambiguous" : "not_found",
          server: serverIdentity(),
          error,
          ...(open === null ? { note: EDITORS_UNKNOWN } : open.length > 0 ? { openEditors: open } : {}),
          registry,
        });
      }
      const { client, entry } = resolved;

      const budgetMs = Math.floor((args.timeout_s ?? 30) * 1000);
      const deadline = Date.now() + budgetMs;

      let wake: string | undefined;
      if (args.wake === true) {
        try {
          const woken = (await client.call("editor.wake", {}, {
            timeoutMs: LIGHT_CALL_TIMEOUT_MS,
            signal: extra.signal,
          })) as { woke?: boolean; foreground?: boolean; reason?: string } | null;
          wake =
            woken?.woke === false
              ? streaming ? "not possible" : `not possible: ${woken.reason}`
              : woken?.foreground === false
                ? "Windows kept Unity's window behind the others: only the user can put it in front"
                : "ok";
        } catch (err) {
          const error = toUnityMcpError(err);
          wake = error.code === "METHOD_NOT_FOUND" ? "unsupported" : `error: ${streaming ? error.code : error.message}`;
        }
      }

      let waitedForCompile = false;
      const readStatus = async (): Promise<Record<string, unknown> | null> => {
        for (;;) {
          try {
            return (await client.call("sys.status", {}, {
              timeoutMs: Math.max(1000, deadline - Date.now()),
              signal: extra.signal,
            })) as Record<string, unknown> | null;
          } catch (err) {
            // The reload that ends a compile: the next call waits for the editor.
            const reloading = args.wait === "compile_idle" && isCode(err, "DOMAIN_RELOAD");
            if (!reloading || Date.now() >= deadline) throw err;
            waitedForCompile = true;
          }
        }
      };
      const project = {
        ...(streaming ? {} : { projectPath: entry.projectPath, projectName: entry.projectName }),
        port: entry.port,
        unityVersion: entry.unityVersion,
        pluginVersion: entry.pluginVersion,
      };
      let status: Record<string, unknown> | null;
      try {
        status = await readStatus();
        // sys.status and sys.modal come from the transport thread, so they
        // answer while the main thread is silent (the seconds after a reload).
        const silent = (): boolean =>
          typeof status?.lastTickAgoMs === "number" && status.lastTickAgoMs > UNRESPONSIVE_TICK_MS;
        while (
          args.wait === "compile_idle" &&
          (status?.compiling === true || status?.playMode === "changing" || silent()) &&
          Date.now() < deadline
        ) {
          if (silent()) {
            const answer = await client
              .call("sys.modal", {}, { timeoutMs: LIGHT_CALL_TIMEOUT_MS, signal: extra.signal })
              .catch(() => null);
            if (dialogForUser(answer) !== null) break; // waiting does not close it
          }
          waitedForCompile = true;
          await sleep(Math.min(500, Math.max(50, deadline - Date.now())));
          status = await readStatus();
        }
      } catch (err) {
        // The editor runs, so this is its state and not a failure of the question.
        const error = healthError(err);
        const noAnswer = ["TIMEOUT", "UNITY_UNREACHABLE", "RECONNECT_TIMEOUT"].includes(error.code);
        if (!noAnswer || !pidAlive(entry.pid)) throw new UnityMcpError(error);
        return ok({
          status: "unresponsive",
          detail:
            `Unity is open (pid ${entry.pid}), but does not answer${streaming ? "" : ": " + error.message}. It may be compiling ` +
            "or starting: ask again later. If that does not help, the user has to look at the editor.",
          error,
          server: serverIdentity(),
          connectionState: client.getState(),
          project,
          registry,
        });
      }
      const unfinished =
        status?.compiling === true ? "compiling" : status?.playMode === "changing" ? "changing_play_mode" : "ok";

      // F-21: sys.status answers on the transport thread (no main-thread hop),
      // so a frozen editor still returns it and the old "ok" fast path never
      // consulted the evidence it was already carrying. Derive the verdict
      // from lastTickAgoMs with the same threshold as the plugin's
      // BUSY_MODAL watchdog (Dispatcher.BusyModalThresholdMs = 3000) - in
      // 2.3.5 the same freeze surfaced as BUSY_MODAL; the connected-client
      // path had reintroduced "ok" as a regression.
      const lastTickAgoMs =
        status !== null && typeof status === "object" && typeof status.lastTickAgoMs === "number"
          ? status.lastTickAgoMs
          : null;
      const frozen = lastTickAgoMs !== null && lastTickAgoMs > UNRESPONSIVE_TICK_MS;

      const failed =
        !frozen && unfinished !== "compiling" && status?.scriptsFailed === true
          ? await compileErrors(client, extra.signal)
          : null;

      const welcome = client.getWelcome();
      const note = pairingNote(entry.pluginVersion, SERVER_VERSION, packageOnDisk(entry.projectPath));
      const out: Record<string, unknown> = {
        status: frozen
          ? "unresponsive"
          : args.wait === "compile_idle"
            ? unfinished === "ok" && failed !== null
              ? "compile_errors"
              : unfinished
            : "ok",
        ...(failed ?? {}),
        ...(frozen
          ? {
              detail:
                `Unity's main thread has not answered for ${lastTickAgoMs} ms ` +
                `(limit ${UNRESPONSIVE_TICK_MS} ms). If \`modal\` names a dialog, somebody has to ` +
                "answer it first. Otherwise Unity is busy (import, compile, script reload, a long " +
                "command): the other tools wait for it as long as their time allows.",
            }
          : {}),
        ...(frozen
          ? await (async () => {
              // F-9: name the blocker while we are already connected -
              // sys.modal answers on the transport thread (2.6.4 plugin;
              // older plugins answer METHOD_NOT_FOUND and we stay silent).
              try {
                const m = (await client.call("sys.modal", {}, {
                  timeoutMs: LIGHT_CALL_TIMEOUT_MS,
                  signal: extra.signal,
                })) as Record<string, unknown> | null;
                return m !== null && typeof m === "object"
                  ? { modal: m.modal ?? null, modalCount: m.modalCount ?? 0, probedLive: true }
                  : {};
              } catch {
                return {};
              }
            })()
          : {}),
        server: serverIdentity(),
        connectionState: client.getState(),
        ...(note !== null ? { updateNote: note } : {}),
        project,
        ...(welcome !== null
          ? {
              editor: welcome.editor,
              evalEngine: welcome.eval.engine,
              features: welcome.features,
            }
          : {}),
        sysStatus: status,
        ...(wake !== undefined ? { wake } : {}),
        ...(waitedForCompile ? { waitedForCompile } : {}),
      };
      if (args.verbose === true) {
        // Unity's main thread answers this one. A blocked editor must not cost the whole answer.
        if (!frozen) {
          const info = await client
            .call("sys.info", {}, { timeoutMs: Math.max(1000, deadline - Date.now()), signal: extra.signal })
            .catch((err: unknown) => ({ error: healthError(err) })) as { unity?: { version: string } } | null;
          out.sysInfo = streaming && info?.unity
            ? { ...info, unity: { version: info.unity.version } }
            : info;
        }
        out.registry = registry;
      }
      return ok(out);
    },
  ),

  tool(
    "get_editor_state",
    "Snapshot editor state (state.get): summary, hierarchy, selection, " +
      "project info and packages, size-capped by max_bytes.",
    {
      sections: z
        .array(z.enum(["summary", "hierarchy", "selection", "project", "packages"]))
        .optional()
        .describe("Sections to include; omit for the plugin default set"),
      max_bytes: z.number().int().positive().default(30_000).describe("Approximate size limit, in characters"),
      hierarchy_depth: z.number().int().positive().optional().describe("Max hierarchy depth"),
      project: projectArg,
    },
    async (args, ctx, extra) => {
      const { client } = ctx.pool.resolve(args.project);
      const result = await client.call(
        "state.get",
        {
          ...(args.sections !== undefined ? { sections: args.sections } : {}),
          maxBytes: args.max_bytes,
          ...(args.hierarchy_depth !== undefined ? { hierarchyDepth: args.hierarchy_depth } : {}),
        },
        { timeoutMs: QUERY_CALL_TIMEOUT_MS, signal: extra.signal },
      );
      return ok(result);
    },
  ),

  tool(
    "scene_query",
    "Query scene objects (scene.query). query matches names by substring, " +
      "supports * / ? wildcards ('Ruin*') and the t:ComponentType syntax; with a " +
      "slash it is a path or the end of one ('Armature/Hips'). Leave it empty " +
      "when filtering only by type/under. type accepts a component's short or full " +
      "name, also of what it derives from (Renderer, Collider). At least one of " +
      "query/type/under is required. bounds=true also says where the objects are.",
    {
      query: z
        .string()
        .default("")
        .describe(
          "Name substring, wildcard pattern (Ruin*), path or its end (Armature/Hips), or t:ComponentType; " +
            "empty when using type/under",
        ),
      type: z.string().optional().describe("Component type filter (short or full type name)"),
      under: z.string().optional().describe("Restrict to a hierarchy subtree path"),
      limit: z.number().int().positive().default(50).describe("Max results"),
      bounds: z
        .boolean()
        .optional()
        .describe(
          "Add each object's place in the world: position and rotation, and min/max of the box " +
            "around what is drawn of it and its children",
        ),
      project: projectArg,
    },
    async (args, ctx, extra) => {
      const { client } = ctx.pool.resolve(args.project);
      const features: RequiredFeature[] = args.bounds === true ? [SCENE_BOUNDS_FEATURE] : [];
      try {
        return ok(
          await client.call(
            "scene.query",
            {
              query: args.query,
              ...(args.type !== undefined ? { type: args.type } : {}),
              ...(args.under !== undefined ? { under: args.under } : {}),
              limit: args.limit,
              ...(args.bounds === true ? { bounds: true } : {}),
            },
            { timeoutMs: QUERY_CALL_TIMEOUT_MS, signal: extra.signal, ...requiring(features) },
          ),
        );
      } catch (err) {
        return updateRequired(client, features, err);
      }
    },
  ),

  tool(
    "camera_capture",
    "Take a picture (camera.capture): from the scene view, the game view or a named " +
      "camera, or from any point of the scene with position and look_at. Returns the full-size " +
      "PNG path, capture details and, when enabled, a small preview. An avatar with Modular " +
      "Avatar or other NDMF tools looks like it will after the build; ndmfPreview then names what " +
      "is not drawn as it is in the scene.",
    {
      view: z.enum(["scene", "game", "camera"]).default("scene"),
      target: z.string().optional().describe("view=camera only: the camera object's name or path"),
      width: z.number().int().positive().optional(),
      height: z.number().int().positive().optional(),
      output_path: z.string().optional().describe("Where to write the picture (a .png file)"),
      overwrite: z.boolean().optional().describe("Required to replace a PNG in this project's Assets or Packages"),
      focus_target: z
        .string()
        .optional()
        .describe("view=scene only: name or path of the object to frame, or with position to look at"),
      position: pointArg.describe(
        "Take the picture from this point [x, y, z] of the scene instead, e.g. at eye height in a room " +
          "(a person's eyes are at about 1.6). Needs look_at or focus_target; no camera is moved",
      ),
      look_at: pointArg.describe("With position: the point to look at"),
      fov: z.number().min(1).max(179).optional().describe("With position: vertical field of view (default 60)"),
      project: projectArg,
    },
    async (args, ctx, extra) => {
      const { client, entry } = ctx.pool.resolve(args.project);
      if (args.output_path) checkCapturePath(entry.projectPath, args.output_path, args.overwrite === true);
      const fromPoint = args.position !== undefined || args.look_at !== undefined || args.fov !== undefined;
      const features: RequiredFeature[] = fromPoint ? [CAPTURE_POSITION_FEATURE] : [];
      let result: unknown;
      try {
        result = await client.call(
          "camera.capture",
          {
            view: args.view,
            ...(args.target !== undefined ? { target: args.target } : {}),
            ...(args.width !== undefined ? { width: args.width } : {}),
            ...(args.height !== undefined ? { height: args.height } : {}),
            ...(args.output_path !== undefined ? { outputPath: args.output_path } : {}),
            ...(args.overwrite === true ? { overwrite: true } : {}),
            ...(args.focus_target !== undefined ? { focusTarget: args.focus_target } : {}),
            ...(args.position !== undefined ? { position: args.position } : {}),
            ...(args.look_at !== undefined ? { lookAt: args.look_at } : {}),
            ...(args.fov !== undefined ? { fov: args.fov } : {}),
            ...(ctx.cfg.images !== false ? { preview: true } : {}),
          },
          { timeoutMs: CAPTURE_CALL_TIMEOUT_MS, signal: extra.signal, ...requiring(features) },
        );
      } catch (err) {
        return updateRequired(client, features, err);
      }
      // The PNG path comes first, as plain text, for easy consumption. Plugins up to 2.6.10 send no picture.
      if (typeof result === "object" && result !== null) {
        const { preview, ...o } = result as Record<string, unknown>;
        const pngPath = [o.path, o.outputPath, o.file].find(
          (v): v is string => typeof v === "string" && v.length > 0,
        );
        const picture = (preview ?? {}) as { data?: unknown; mimeType?: unknown };
        if (pngPath !== undefined) {
          return {
            content: [
              { type: "text", text: pngPath },
              { type: "text", text: JSON.stringify(o, null, 2) },
              ...(typeof picture.data === "string" && typeof picture.mimeType === "string"
                ? [{ type: "image" as const, data: picture.data, mimeType: picture.mimeType }]
                : []),
            ],
          };
        }
      }
      return ok(result);
    },
  ),

  tool(
    "ndmf_bake_run",
    "Run an NDMF avatar bake as a background job (job.submit ndmf.bake + " +
      "job.wait) with progress. 'problems' lists what NDMF reported meanwhile: with an " +
      "Error in it the prefab is saved, but something is wrong with the avatar; 'brokenMeshes' " +
      "and 'consoleErrors' are such signs, too. 'stats' has the number of triangles. " +
      "Without output_dir the baked prefab lands in " +
      "Assets/UnityMCP_Bakes/<avatar>_<timestamp>/ and is left in the project " +
      "- clean it up when it was only a validation run. On wait timeout the " +
      "job keeps running and the jobId is reported for job_status.",
    {
      avatar: z.string().describe("Avatar object path or asset path to bake"),
      output_dir: z
        .string()
        .optional()
        .describe(
          "Directory for baked output; must be a project path under Assets/ (no '..'). " +
            "NDMF's generated meshes/materials go to <output_dir>/Generated",
        ),
      timeout_ms: z.number().int().positive().default(600_000),
      project: projectArg,
    },
    async (args, ctx, extra) => {
      const { client } = ctx.pool.resolve(args.project);
      const bridge = makeProgressBridge(extra);
      try {
        return await runJob(
          client,
          "ndmf.bake",
          {
            avatarPath: args.avatar,
            ...(args.output_dir !== undefined ? { outputDir: args.output_dir } : {}),
          },
          args.timeout_ms,
          bridge,
          extra.signal,
        );
      } finally {
        bridge.done();
      }
    },
  ),

  tool(
    "vrc_upload",
    "Upload an avatar or world to VRChat as a background job (job.submit " +
      "vrc.upload + job.wait) with progress. One upload is for one platform, that of " +
      "the active build target ('platform' in the answer): players on Quest and Android " +
      "need a second one. dry_run validates without uploading (avatar checks: what the " +
      "SDK refuses to build, like too many synced parameter bits, menu, lip sync, " +
      "components, sounds, and the import settings of textures, icons and models; " +
      "world checks: SceneDescriptor, PipelineManager/blueprintId, " +
      "AudioListeners, spawns, ReferenceCamera, RespawnHeightY, script compile " +
      "state, BuildTarget, ColorSpace, VRChat layers/collision matrix, thumbnail, " +
      "ai_usage of a new world; NOT lightmaps/shader scans or what is saved on " +
      "VRChat). Omitting dry_run (or dry_run:false) selects the REAL path. " +
      "A REAL upload PUBLISHES content and therefore requires confirm:true (only " +
      "when the user has told you to make THIS upload; a request to work on the " +
      "avatar is not that, so ask if there is no such order) AND what the dry run " +
      "names under 'permission', which the user chooses in Unity's Creator Console: " +
      "a person presses 'Arm one upload' there for every upload (the default), or, " +
      "once they have switched it on, their approval in the chat is enough (approval " +
      "+ ticket). Never create the files behind that yourself. Only the user's own " +
      "private content is updated, new content starts private, and Unity 6 editors " +
      "are refused. uploaded:true means VRChat lists the new file. On wait timeout " +
      "the job keeps running and the jobId is reported for job_status.",
    {
      target: z.enum(["avatar", "world"]),
      object_name: z
        .string()
        .optional()
        .describe(
          "Avatar: its path in the open scenes; required when they hold more than one avatar. " +
            "World: the name of a new world (an existing one keeps its name)",
        ),
      blueprint_id: z.string().optional(),
      thumbnail_path: z
        .string()
        .optional()
        .describe(
          "Picture file for VRChat's list, e.g. from camera_capture. Required for new content; " +
            "an update without it keeps the old picture",
        ),
      ai_usage: z
        .array(z.enum(["assets", "code", "other", "none"]))
        .min(1)
        .optional()
        .describe(
          "Worlds only: the creator's own statement about generative AI, which VRChat " +
            "requires for a new world (SDK 3.10.7+). assets = visuals or audio made with AI, " +
            "code = scripts or shaders written with AI help, other = any other use (e.g. an " +
            "AI agent working in the editor), none = no AI at all (alone). ALWAYS ask the " +
            "user, never choose for them. An update uses what is saved with the world",
        ),
      ai_usage_details: z
        .string()
        .max(512)
        .optional()
        .describe("Optional text VRChat shows with ai_usage (not with none)"),
      dry_run: z.boolean().default(false),
      confirm: z
        .boolean()
        .default(false)
        .describe("Required true for a real upload (publishes to VRChat); not needed for dry_run"),
      approval: z
        .string()
        .optional()
        .describe(
          "The user's own words in the chat that tell you to upload this, as they wrote them. They " +
            "are good for what they name, once. Never make them up: ask the user when there are none. " +
            "Kept in the list of uploads on this PC",
        ),
      ticket: z
        .string()
        .optional()
        .describe("permission.ticket from the dry_run of this same upload (one use, 60 minutes)"),
      timeout_ms: z.number().int().positive().default(1_200_000),
      project: projectArg,
    },
    async (args, ctx, extra) => {
      // Server-side gate too (defense in depth with the plugin-side check):
      // never even submit an unconfirmed real upload job.
      if (!args.dry_run && !args.confirm) {
        const message =
          "A real vrc_upload publishes content to VRChat. " +
          "Re-run with confirm:true after the user has explicitly approved, " +
          "or use dry_run:true to validate without publishing.";
        // F-17: same server identity block as fail() responses.
        return {
          content: [
            { type: "text" as const, text: `[CONFIRM_REQUIRED] ${message}` },
            {
              type: "text" as const,
              text: JSON.stringify(
                {
                  error: { code: "CONFIRM_REQUIRED", message, retryable: false },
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
      const problem = aiUsageProblem(args);
      if (problem !== null) return fail(makeError("INVALID_PARAMS", `vrc_upload: ${problem}`));
      // Second, independent gate: confirm proves caller intent, the permission
      // proves the intent of a person. Only the plugin looks at it and uses it
      // up, right before the upload starts (UploadPermission.cs; L-3/M-1).
      const { client } = ctx.pool.resolve(args.project);
      const required: RequiredFeature[] = [];
      if (!args.dry_run) required.push(ARM_CLAIM_FEATURE, UPLOAD_VERIFIED_FEATURE);
      if (args.ai_usage !== undefined) required.push(WORLD_AI_USAGE_FEATURE);
      const bridge = makeProgressBridge(extra);
      try {
        return await runJob(
          client,
          "vrc.upload",
          {
            target: args.target,
            ...(args.object_name !== undefined ? { objectName: args.object_name } : {}),
            ...(args.blueprint_id !== undefined ? { blueprintId: args.blueprint_id } : {}),
            ...(args.thumbnail_path !== undefined ? { thumbnailPath: args.thumbnail_path } : {}),
            ...(args.ai_usage !== undefined ? { aiUsage: args.ai_usage } : {}),
            ...(args.ai_usage_details !== undefined
              ? { aiUsageDetails: args.ai_usage_details }
              : {}),
            dryRun: args.dry_run,
            confirm: args.confirm,
            ...(args.approval !== undefined ? { approval: args.approval } : {}),
            ...(args.ticket !== undefined ? { ticket: args.ticket } : {}),
          },
          args.timeout_ms,
          bridge,
          extra.signal,
          required,
        );
      } catch (err) {
        return updateRequired(client, required, err);
      } finally {
        bridge.done();
      }
    },
  ),

  tool(
    "vrc_avatar_audit",
    "Audit a VRChat avatar: performance rank for PC and mobile (Quest, Android, iOS) " +
      "with the categories that lower it, their value and what each better rank allows; " +
      "PhysBones, expression parameters, view point, eye look, visemes, mobile shaders. For upload " +
      "blockers use vrc_upload dry_run.",
    {
      avatar: z
        .string()
        .optional()
        .describe(
          "Avatar object path or prefab asset path (e.g. ndmf_bake_run's outputPrefabPath); " +
            "default = first active avatar in the open scenes, and the answer names the others",
        ),
      checks: z
        .array(z.string())
        .optional()
        .describe("Any of performance, physbones, expressions, viewpoint, eyelook, visemes, quest; default all"),
      project: projectArg,
    },
    async (args, ctx, extra) => {
      const { client } = ctx.pool.resolve(args.project);
      const result = await client.call(
        "vrc.avatarAudit",
        {
          ...(args.avatar !== undefined ? { avatar: args.avatar } : {}),
          ...(args.checks !== undefined ? { checks: args.checks } : {}),
        },
        { timeoutMs: AUDIT_CALL_TIMEOUT_MS, signal: extra.signal },
      );
      return ok(result);
    },
  ),

  tool(
    "find_recipe",
    "Search Unity and VRChat recipes and notes without calling Unity. Matches include " +
      "args or note text. notInLibrary lists unmatched words. Write that part yourself. " +
      "Run only entries containing C# with execute_editor_command {recipe, args}. " +
      "An exact name returns the full Markdown (also at recipe://<category>/<name>).",
    {
      query: z.string().describe("Recipe name, or what it should do in a few English words"),
      tags: z.array(z.string()).optional().describe("Require all of these tags (a category counts as one)"),
      top_n: z.number().int().positive().max(20).default(3),
      names_only: z.boolean().default(false).describe("Return only the ranked list, without args and notes"),
    },
    async (args, ctx) => {
      const lib = ctx.recipes;
      if (!lib.available) {
        return ok({ available: false, message: lib.unavailableMessage() });
      }
      const res = lib.search(args.query, {
        ...(args.tags !== undefined ? { tags: args.tags } : {}),
        topN: args.top_n,
      });
      if (res.exact && !args.names_only) {
        const hit = res.hits[0];
        if (hit) return okText(lib.readBody(hit.entry));
      }
      // What a recipe takes, or the whole text of a note.
      const content = (entry: RecipeEntry): { args: string[] } | { note: string } => {
        const markdown = lib.readBody(entry);
        const { params, code, text } = parseRecipe(markdown);
        return code !== null ? { args: params.map((p) => p.text) } : { note: text ?? markdown };
      };
      const weak = (res.hits[0]?.share ?? 0) < WEAK_SHARE;
      return ok({
        totalMatches: res.totalMatches,
        ...(res.unknown.length > 0 ? { notInLibrary: res.unknown } : {}),
        ...(weak
          ? {
              note:
                "none of them answers much of the question: if no description says what you need, there is " +
                "no recipe for it. Write the C# yourself, with execute_editor_command {code}",
            }
          : {}),
        results: res.hits.map((h) => ({
          name: h.entry.name,
          category: h.entry.category,
          ...(args.names_only ? { tags: h.entry.tags } : {}),
          description: h.entry.description,
          score: h.score,
          ...(args.names_only ? {} : content(h.entry)),
        })),
      });
    },
  ),

  tool(
    "get_logs",
    "Query Unity console messages in time order: the plugin's buffer (its last " +
      "2000 messages) plus what this server received before the last domain " +
      "reloads. Also answers while the editor is blocked by a dialog or an " +
      "import, and after it crashed or was closed (with what had arrived until then). " +
      "clear=true clears both sides. Pass an entry's 'id' (or lastId) as " +
      "since_id; 'pluginId' matches the ids in eval-response logs[] and restarts " +
      "with every domain reload.",
    {
      level: z
        .enum(["debug", "info", "warning", "error"])
        .optional()
        .describe("Minimum severity"),
      regex: z
        .string()
        .optional()
        .describe("Case-insensitive regex over message/stack (max 200 chars)"),
      count: z.number().int().positive().max(2000).optional().describe("Max entries (default 100)"),
      since_id: z.number().int().nonnegative().optional().describe("Only entries newer than this id"),
      clear: z.boolean().optional().describe("Clear logs instead of querying"),
      project: projectArg,
    },
    async (args, ctx, extra) => {
      const query = {
        ...(args.level !== undefined ? { level: args.level } : {}),
        ...(args.regex !== undefined ? { regex: args.regex } : {}),
        ...(args.count !== undefined ? { count: args.count } : {}),
        ...(args.since_id !== undefined ? { sinceId: args.since_id } : {}),
      };
      let resolved;
      try {
        resolved = ctx.pool.resolve(args.project);
      } catch (err) {
        const gone = isCode(err, "PROJECT_NOT_FOUND") && args.clear !== true;
        const left = gone ? ctx.pool.logsLeftBy(args.project) : null;
        if (left === null) throw err;
        return ok({
          project: left.project,
          lastId: left.logs.lastId,
          incomplete:
            "this editor is not connected: it was closed or has crashed, is still starting, or Unity MCP is " +
            "off or not loaded in it (unity_health_check says which). These are the last messages that " +
            "arrived. Unity's own log can have more: Editor.log, or Editor-prev.log once a Unity has " +
            "been started since",
          entries: left.logs.query(query),
        });
      }
      const { client, logs, syncLogs } = resolved;

      if (args.clear === true) {
        let pluginCleared = false;
        let pluginError: string | undefined;
        try {
          await client.call("logs.clear", {}, {
            timeoutMs: LIGHT_CALL_TIMEOUT_MS,
            signal: extra.signal,
          });
          pluginCleared = true;
        } catch (err) {
          if (!isCode(err, "METHOD_NOT_FOUND")) {
            pluginError = toUnityMcpError(err).message;
          }
        }
        logs.clear();
        return ok({
          cleared: true,
          pluginCleared,
          ...(pluginError !== undefined ? { pluginError } : {}),
        });
      }

      // Without a connection the ring still answers, and says that newer
      // messages are missing.
      const state = client.getState();
      let incomplete: string | undefined;
      if (state === "ready" || logs.size === 0) {
        try {
          const shortened = await syncLogs();
          if (shortened) {
            incomplete = "Some older messages may be missing. See the console_log_filter recipe for filters or check Editor.log.";
          }
        } catch (err) {
          if (logs.size === 0) throw err;
          incomplete = `newer messages may be missing: ${toUnityMcpError(err).message}`;
        }
      } else {
        incomplete = `newer messages may be missing: Unity is not connected (${state})`;
      }
      return ok({
        lastId: logs.lastId,
        ...(incomplete !== undefined ? { incomplete } : {}),
        entries: logs.query(query),
      });
    },
  ),

  tool(
    "session_lease",
    "Manage the editor write lease (lease.acquire/release/status/takeover). " +
      "Every call that writes takes it by itself while it is free and keeps it for the " +
      "TTL; acquire it to keep other sessions out for longer. status says in 'mine' " +
      "whether THIS server session has it (there is no client id parameter). " +
      "ttl_s customizes the TTL per acquire/takeover (5-3600 s, plugin default 120 s). " +
      "A takeover does not stop the previous holder's background jobs (job_status, job_cancel).",
    {
      action: z.enum(["acquire", "release", "status", "takeover"]),
      ttl_s: z
        .number()
        .int()
        .positive()
        .optional()
        .describe("Lease TTL in seconds for acquire/takeover (clamped to 5-3600; default 120)"),
      project: projectArg,
    },
    async (args, ctx, extra) => {
      const { client } = ctx.pool.resolve(args.project);
      const params = {
        clientId: client.sessionId,
        ...(args.ttl_s !== undefined ? { ttlMs: args.ttl_s * 1000 } : {}),
      };
      const result = await client.call(`lease.${args.action}`, params, {
        timeoutMs: ctx.cfg.defaultTimeoutMs, // on the main thread, which may be busy
        signal: extra.signal,
      });
      if (args.action !== "status") return ok(result);
      const { holder } = (result ?? {}) as { holder?: string | null };
      return ok({ ...(result as object | null), mine: holder === client.sessionId });
    },
  ),

  tool(
    "job_status",
    "Fetch one job record by id, or all jobs when job_id is omitted or blank " +
      "(job.status). The all-jobs listing is summarized (no result/logs " +
      "payloads) unless include_details:true.",
    {
      job_id: z.string().optional(),
      include_details: z
        .boolean()
        .default(false)
        .describe("All-jobs listing only: include full result/logs payloads"),
      project: projectArg,
    },
    async (args, ctx, extra) => {
      const { client } = ctx.pool.resolve(args.project);
      const jobId = args.job_id?.trim() === "" ? undefined : args.job_id;
      const result = await client.call(
        "job.status",
        jobId !== undefined ? { jobId } : {},
        { timeoutMs: LIGHT_CALL_TIMEOUT_MS, signal: extra.signal },
      );
      if (jobId === undefined && args.include_details !== true) {
        return ok(summarizeJobList(result));
      }
      return ok(result);
    },
  ),

  tool(
    "job_cancel",
    "Request cancellation of a background job (job.cancel). Code can still change the project after cancellation. Check the project before retrying.",
    {
      job_id: z.string().regex(/\S/, "job_id cannot be blank. Use the ID from job_status."),
      project: projectArg,
    },
    async (args, ctx, extra) => {
      const { client } = ctx.pool.resolve(args.project);
      const result = await client.call(
        "job.cancel",
        { jobId: args.job_id },
        { timeoutMs: LIGHT_CALL_TIMEOUT_MS, signal: extra.signal },
      );
      return ok(result);
    },
  ),

  // ---- VCC / VPM layer (v2.4.0) - works with NO Unity Editor running ------

  tool(
    "vcc_project",
    "Inspect VRChat Creator Companion projects WITHOUT needing a running " +
      "Unity Editor. action:'list' enumerates the projects VCC knows about " +
      "(existence, Unity version, VPM manifest presence) and its project " +
      "templates for vpm_manage create; action:'info' " +
      "reads one project's locked VPM packages and flags legacy Assets-era " +
      "folders. Read-only, no external tools required.",
    {
      action: z.string().describe("list = all VCC projects; info = one project's detail"),
      project_path: z
        .string()
        .optional()
        .describe("info only: full path to the Unity project directory"),
    },
    async (args) => {
      if (args.action !== "list" && args.action !== "info") {
        return fail(
          new UnityMcpError({
            code: "INVALID_PARAMS",
            message: `vcc_project: unknown action '${args.action}' (list|info)`,
            retryable: false,
          }),
        );
      }
      if (args.action === "list") {
        return ok({ ...listProjects(), templates: listTemplates() });
      }
      if (!args.project_path) {
        return fail(
          new UnityMcpError({
            code: "INVALID_PARAMS",
            message: "vcc_project info: 'project_path' is required",
            retryable: false,
          }),
        );
      }
      return ok(projectInfo(args.project_path));
    },
  ),

  tool(
    "vpm_manage",
    "Manage a VRChat project's packages - and create new projects - via the " +
      "vrc-get CLI (no Unity Editor needed). Actions: repos (list " +
      "repositories), search (find a package), outdated (JSON, per project), " +
      "add / remove / resolve / upgrade (modify the project - close or reload " +
      "the Unity project afterwards; upgrade with no package updates " +
      "everything, and its output can contain conflict warnings that -y " +
      "auto-accepted - always read it), update_repos (refresh repo cache), " +
      "create (copy a VCC template - avatar/world/base - to a NEW directory, " +
      "resolve its packages, add any 'packages' extras and register it in " +
      "VCC; never overwrites; the template decides the Unity version, which " +
      "the answer names). After a package write the derived caches " +
      "Library/Bee and Library/ScriptAssemblies are deleted (clean_library, " +
      "default true; skipped while that project's editor is open) - stale " +
      "ones put the next start into Safe Mode. Requires vrc-get on PATH; " +
      "without it this tool fails with install instructions while " +
      "vcc_project keeps working. Package changes are git-recoverable but " +
      "always tell the user what you are about to install, remove or create.",
    {
      action: z
        .string()
        .describe(
          "One of: repos | search | outdated | add | remove | resolve | upgrade | update_repos | create",
        ),
      project: z
        .string()
        .optional()
        .describe(
          "Project directory path (required for outdated/add/remove/resolve/upgrade; " +
            "for create = the full path of the NEW directory to make)",
        ),
      package: z
        .string()
        .optional()
        .describe("Package id for add/remove/upgrade, or the search query for search"),
      version: z.string().optional().describe("add/upgrade: explicit version (with 'package')"),
      prerelease: z
        .boolean()
        .optional()
        .describe(
          "add/upgrade of one package, create: also consider prereleases when no version is given (default " +
            "false). As of December 2026 the VRChat SDK for Unity 6 exists only as a " +
            "prerelease (needs vrc-get 1.10.0-beta.1+); ask the user before using it",
        ),
      clean_library: z
        .boolean()
        .optional()
        .describe(
          "After add/remove/resolve/upgrade: delete the project's derived " +
            "Library/Bee and Library/ScriptAssemblies caches (default true; " +
            "never runs while that project's editor is open)",
        ),
      template: z
        .string()
        .optional()
        .describe("create only: VCC template name (avatar | world | base | ...), default avatar"),
      unity: z
        .string()
        .min(1)
        .optional()
        .describe(
          "create only: Unity version the template must have (default 2022.3, which VRChat's " +
            "stable SDK uses); a template of another version is refused",
        ),
      packages: z
        .array(z.string())
        .optional()
        .describe("create only: extra packages to add after the template resolve (id or id@version)"),
      register: z
        .boolean()
        .optional()
        .describe("create only: register the project in VCC's list (default true)"),
      timeout_ms: z.number().int().positive().default(120_000),
    },
    async (args) => {
      if (args.action === "create") {
        return vpmCreate(args);
      }
      if (args.packages !== undefined) {
        return fail(makeError("INVALID_PARAMS",
          "'packages' is only for create." +
            (args.action === "upgrade" ? " Use 'package' to upgrade one package." : ""),
        ));
      }
      // An injected runner (tests) does not spawn vrc-get - only the real
      // default runner needs the CLI on PATH. (Surfaced by CI's first Linux
      // run: the Windows dev machines all had vrc-get.exe installed.)
      if (vpmRunner === defaultRunner && findVrcGet() === null) {
        const message = VRC_GET_INSTALL_HINT;
        return {
          content: [
            { type: "text" as const, text: `[VRC_GET_NOT_FOUND] ${message}` },
            {
              type: "text" as const,
              text: JSON.stringify(
                {
                  error: { code: "VRC_GET_NOT_FOUND", message, retryable: false },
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
      let spec;
      try {
        // action is validated here (not in the zod enum) so unknown values
        // still get the {error, server} block - SDK schema rejections carry
        // no server identity (F-24).
        spec = vpmActionSpec(args.action, {
          project: args.project,
          package: args.package,
          version: args.version,
          prerelease: args.prerelease,
        });
      } catch (err) {
        return fail(
          new UnityMcpError({
            code: "INVALID_PARAMS",
            message: (err as Error).message,
            retryable: false,
          }),
        );
      }
      let run;
      try {
        run = await vpmRunner(spec.args, args.timeout_ms);
      } catch (err) {
        if (err instanceof VrcGetTimeoutError) {
          // F-23: a timeout kill is the canonical retryable condition -
          // don't let it decay into a generic HANDLER_EXCEPTION.
          return fail(
            new UnityMcpError({
              code: "VRC_GET_FAILED",
              message: err.message,
              retryable: true,
              detail: {
                command: `vrc-get ${spec.args.join(" ")}`,
                timeoutMs: err.timeoutMs,
                hint: "raise timeout_ms and retry; the filesystem state after a mid-write kill is vrc-get's concern - run action:'resolve' to reconcile",
              },
            }),
          );
        }
        throw err;
      }
      const body: Record<string, unknown> = {
        command: `vrc-get ${spec.args.join(" ")}`,
        exitCode: run.code,
      };
      if (spec.json && run.code === 0) {
        try {
          body.result = JSON.parse(run.stdout);
        } catch {
          body.output = run.stdout.slice(0, 64 * 1024);
        }
      } else {
        body.output = run.stdout.slice(0, 64 * 1024);
      }
      if (run.stderr.trim().length > 0) {
        // F-28: on success this is subprocess warning chatter (often
        // OS-localized), not a failure signal - name it accordingly.
        if (run.code === 0) body.warnings = run.stderr.slice(0, 16 * 1024);
        else body.stderr = run.stderr.slice(0, 16 * 1024);
      }
      if (run.code !== 0) {
        // F-22: vrc-get answers "nothing to do" with exit 1 for benign
        // no-ops (already installed / nothing to resolve). That is a
        // success-equivalent, not a failure an agent should retry.
        if (isVpmNoop(run)) {
          body.noop = true;
          body.exitCode = 0;
          return ok(body);
        }
        if (/no matching package/i.test(run.stderr)) {
          body.hint =
            "no version fits this project's Unity version, or the package's repository is not " +
            "added (action:'repos'). The VRChat SDK for Unity 6 exists only as a prerelease " +
            "(December 2026): name the package with a version or prerelease:true; upgrading " +
            "everything at once stops there";
        }
        return fail(
          new UnityMcpError({
            code: "VRC_GET_FAILED",
            message: `vrc-get exited ${run.code} for '${args.action}'`,
            retryable: false,
            detail: body,
          }),
        );
      }
      if (
        spec.write &&
        args.project !== undefined &&
        ["add", "remove", "resolve", "upgrade"].includes(args.action)
      ) {
        if (args.clean_library === false) {
          // nit (2.6.3): say WHY nothing was cleaned - a silently absent key
          // left no trace of whether the skip was requested or a bug.
          body.libraryClean = { skipped: true, reason: "clean_library:false requested" };
          return ok(body);
        }
        // P1-2: stale Bee/ScriptAssemblies after a package change put the
        // NEXT editor start into Safe Mode ("Unable to resolve reference").
        // Derived caches only, and never under a live editor.
        const editor = editorOpenOn(args.project);
        if (editor.open) {
          // F-1: name the evidence. source "lockfile" = the plugin never
          // registered (Safe Mode / compile failure) - exactly the editor the
          // registry-only check used to miss while Bee got deleted under it.
          const who =
            editor.source === "lockfile"
              ? HELD_WITHOUT_BRIDGE
              : `Unity (pid ${editor.pid}) has this project open`;
          body.libraryClean = {
            skipped: true,
            reason:
              `${who} - the stale-cache risk applies to the ` +
              "NEXT start; close the editor and clean then, or pass clean_library:false to silence this",
          };
        } else {
          try {
            body.libraryClean = await cleanDerivedLibrary(args.project);
          } catch (err) {
            body.libraryClean = { skipped: true, reason: (err as Error).message };
          }
        }
      }
      return ok(body);
    },
  ),

  tool(
    "native_dialog",
    "Click exactly one visible Windows native dialog owned by the Unity " +
      "Editor for an exact project. This editorless escape hatch works while " +
      "Unity's main thread is blocked by the modal loop. It requires a fresh " +
      "user-approved confirm:true, an exact expected_title, and supports only " +
      "the exact affirmative button 'OK' on a single-button notice. It refuses " +
      "zero/multiple dialog or button matches, never guesses or clicks " +
      "Cancel/No/Discard, and never answers human-only dialogs: anything with " +
      "more than one button, or a copyright certification, terms, consent, " +
      "license or account prompt - the user answers those in Unity themselves.",
    {
      project: z
        .string()
        .min(1)
        .describe("Exact Unity project directory whose interactive editor owns the dialog"),
      expected_title: z
        .string()
        .min(1)
        .max(256)
        .describe("Exact case-sensitive native dialog title observed by unity_health_check"),
      button: z.literal("OK").describe("Only the exact affirmative button OK is supported"),
      confirm: z
        .boolean()
        .describe("Must be true only after the user explicitly approves this dialog decision"),
    },
    async (args) => {
      if (args.confirm !== true) {
        return fail(
          new UnityMcpError({
            code: "INVALID_PARAMS",
            message:
              "native_dialog: confirm:true requires fresh user approval for this exact dialog decision",
            retryable: false,
          }),
        );
      }
      const onWindows = process.platform === "win32";
      const notClicked = (why: string): CallToolResult =>
        fail(
          makeError("HANDLER_EXCEPTION", `native_dialog: ${why}. Nothing was clicked`, {
            retryable: onWindows,
          }),
        );
      const pid = await findUnityPidByProject(args.project);
      if (pid === null) return notClicked("the programs that run on this PC could not be listed");
      if (pid === undefined) {
        return fail(
          new UnityMcpError({
            code: "PROJECT_NOT_FOUND",
            message:
              "native_dialog: no single interactive Unity editor process exactly matches this project",
            retryable: false,
            detail: { project: args.project },
          }),
        );
      }
      const dialogs = await describeNativeDialogs(pid);
      if (dialogs === null) {
        return notClicked(onWindows ? "the dialogs of Unity could not be read" : "it works on Windows only");
      }
      const matches = dialogs.filter((d) => d.title === args.expected_title);
      const visibleDialogs = dialogs.map((d) => ({ title: d.title, buttons: d.buttons, kind: d.kind }));
      if (matches.length !== 1) {
        return fail(
          new UnityMcpError({
            code: "BUSY_MODAL",
            message:
              `native_dialog: expected exactly one '${args.expected_title}' dialog, found ${matches.length}`,
            retryable: true,
            detail: { pid, visibleDialogs },
          }),
        );
      }
      if (matches[0]?.kind === "progress") {
        return fail(
          new UnityMcpError({
            code: "INVALID_PARAMS",
            message:
              `native_dialog: refused - '${args.expected_title}' shows how far Unity is and closes by ` +
              'itself. There is nothing to answer: wait, for example with unity_health_check wait:"compile_idle".',
            retryable: false,
            detail: { pid, dialog: visibleDialogs.find((d) => d.title === args.expected_title) },
          }),
        );
      }
      const refusal = matches[0] ? nativeDialogClickRefusal(matches[0]) : undefined;
      if (refusal !== undefined) {
        return fail(
          new UnityMcpError({
            code: "INVALID_PARAMS",
            message:
              `native_dialog: refused - ${refusal}. Certifications, terms, consent and ` +
              "account prompts are the user's own decision: ask the user to answer it " +
              "in the Unity Editor themselves. confirm:true does not change this.",
            retryable: false,
            detail: { pid, dialog: visibleDialogs.find((d) => d.title === args.expected_title) },
          }),
        );
      }
      const buttonMatches = matches[0]?.buttons.filter((b) => b === args.button).length ?? 0;
      if (buttonMatches !== 1) {
        return fail(
          new UnityMcpError({
            code: "BUSY_MODAL",
            message:
              `native_dialog: expected exactly one '${args.button}' button, found ${buttonMatches}`,
            retryable: true,
            detail: { pid, dialog: visibleDialogs.find((d) => d.title === args.expected_title) },
          }),
        );
      }
      const clicked = await clickNativeDialogButton(pid, args.expected_title, args.button);
      if (!clicked.clicked && clicked.reason?.startsWith("human-only") === true) {
        return fail(
          new UnityMcpError({
            code: "INVALID_PARAMS",
            message:
              `native_dialog: refused at click time - ${clicked.reason}. Ask the user to ` +
              "answer it in the Unity Editor themselves.",
            retryable: false,
            detail: clicked,
          }),
        );
      }
      if (!clicked.clicked) {
        return fail(
          new UnityMcpError({
            code: "BUSY_MODAL",
            message: `native_dialog: exact OK click failed (${clicked.reason ?? "unknown reason"})`,
            retryable: true,
            detail: clicked,
          }),
        );
      }

      let dialogDismissed: boolean | null = null; // null: could not be checked
      for (let attempt = 0; attempt < 5 && dialogDismissed !== true; attempt += 1) {
        await sleep(250 * (attempt + 1));
        const still = await describeNativeDialogs(pid);
        if (still !== null) dialogDismissed = still.every((d) => d.title !== args.expected_title);
      }
      return ok({
        ...clicked,
        project: args.project,
        dialogDismissed,
        verifiedAt: new Date().toISOString(),
      });
    },
  ),

  tool(
    "unity_editor",
    "Unity Editor process lifecycle for a project - needs no running editor " +
      "(editorless layer). Open-detection is two-stage: the MCP discovery " +
      "registry, then Temp/UnityLockfile (Unity's own lock - catches Safe-" +
      "Mode/compile-failure editors the registry misses). Actions: status " +
      "(the editors in the registry with pid liveness; when none is connected, also " +
      "what keeps the open ones from connecting), launch " +
      "(resolves Unity.exe via editor_path > VCC settings > Unity Hub path, " +
      "refuses when that project is already open or was last saved with " +
      "another Unity version (see allow_version_change), spawns detached with " +
      "-projectPath - never -openfile, which hangs Unity - and by default " +
      "waits until the bridge registers or a dialog needs the user), quit " +
      "(graceful close; names the dialog that keeps the editor open, for " +
      "example unsaved scenes; force:true is a hard kill, which loses unsaved " +
      "work and can corrupt Library; unregistered editors are found by OS " +
      "process scan).",
    {
      action: z.string().describe("One of: status | launch | quit"),
      project: z
        .string()
        .optional()
        .describe("Full path of the project folder (launch/quit: required; status: optional filter)"),
      editor_path: z.string().optional().describe("launch: explicit Unity.exe path override"),
      allow_version_change: z
        .boolean()
        .optional()
        .describe(
          "launch: allow a different or unknown Unity version. Conversion cannot be undone. " +
            "Use only with the user's agreement and a backup (default false)",
        ),
      wait_ready: z
        .boolean()
        .optional()
        .describe("launch: wait until the plugin registers in discovery (default true)"),
      timeout_ms: z
        .number()
        .int()
        .positive()
        .optional()
        .describe("launch ready-wait / quit grace budget in ms (defaults 180000 / 15000)"),
      force: z
        .boolean()
        .optional()
        .describe("quit: hard-kill when graceful close does not exit in time (default false)"),
    },
    async (args, _ctx, extra) => {
      if (args.project !== undefined && !isFullPath(args.project)) {
        return fail(
          makeError("INVALID_PARAMS", "unity_editor: 'project' must be the full path of the project folder", {
            detail: { openProjects: readEditorRegistry().filter((e) => e.alive).map((e) => e.projectPath) },
          }),
        );
      }
      const norm = (p: string): string => p.replaceAll("\\", "/").replace(/\/+$/, "").toLowerCase();
      if (args.action === "status") {
        let editors = readEditorRegistry();
        if (args.project !== undefined) {
          const want = norm(args.project);
          editors = editors.filter((e) => norm(e.projectPath) === want);
        }
        const open = editors.some((e) => e.alive)
          ? []
          : await unreachableEditors(readEditorRegistry().filter((e) => e.alive).map((e) => e.pid));
        return ok({
          editors,
          ...(open === null ? { note: EDITORS_UNKNOWN } : open.length > 0 ? { openEditors: open } : {}),
        });
      }
      if (args.action === "launch") {
        if (args.project === undefined) {
          return fail(
            new UnityMcpError({
              code: "INVALID_PARAMS",
              message: "unity_editor launch: 'project' is required",
              retryable: false,
            }),
          );
        }
        const already = editorOpenOn(args.project);
        const listed = already.pid ?? (await findUnityPidByProject(args.project));
        const pid = listed ?? undefined;
        const isStarting = (startingPid: number): CallToolResult =>
          ok({
            launched: false,
            alreadyRunning: true,
            pid: startingPid,
            source: "process",
            note: "Unity is already starting with this project: unity_health_check says what it waits for",
          });
        if (!already.open && pid !== undefined) return isStarting(pid);
        if (already.open) {
          return ok({
            launched: false,
            alreadyRunning: true,
            pid,
            source: already.source,
            note:
              already.source === "lockfile"
                ? HELD_WITHOUT_BRIDGE
                : "an editor already has this project open - a second instance would fail on the project lock",
          });
        }
        const resolved = resolveUnityExe(args.project, args.editor_path);
        if (resolved.exe === null) {
          return fail(
            new UnityMcpError({
              code: "INVALID_PARAMS",
              message:
                args.editor_path !== undefined
                ? "unity_editor launch: editor_path is not an existing Unity.exe"
                : resolved.projectVersion === null
                  ? "unity_editor launch: ProjectSettings/ProjectVersion.txt is missing or unreadable - " +
                    "is this the folder of a Unity project?"
                  : `unity_editor launch: Unity ${resolved.projectVersion}, which this project was saved ` +
                    "with, was not found (VCC settings, Unity Hub install path). Install it, or pass " +
                    "editor_path if it is elsewhere.",
              retryable: false,
              detail: resolved,
            }),
          );
        }
        const { projectVersion, editorVersion } = resolved;
        if ((projectVersion === null || editorVersion === null) && args.allow_version_change !== true) {
          const missing = [
            ...(projectVersion === null ? ["ProjectSettings/ProjectVersion.txt"] : []),
            ...(editorVersion === null ? ["the Unity editor"] : []),
          ].join(" and ");
          return fail(makeError("INVALID_PARAMS",
            `Could not read the version from ${missing}. Check the paths. Opening may convert the project. ` +
              "Use allow_version_change:true only with a backup and the user's approval.",
            { detail: resolved },
          ));
        }
        if (
          projectVersion !== null &&
          editorVersion !== null &&
          projectVersion !== editorVersion &&
          args.allow_version_change !== true
        ) {
          return fail(
            new UnityMcpError({
              code: "INVALID_PARAMS",
              message:
                `unity_editor launch: the project was saved with Unity ${projectVersion}, editor_path ` +
                `is Unity ${editorVersion}. Opening it would convert the project, which cannot be ` +
                "undone. Ask the user; if they agree and have a backup, pass allow_version_change:true.",
              retryable: false,
              detail: resolved,
            }),
          );
        }
        // Nothing may wait between this look and the start.
        const before = started.get(norm(args.project));
        if (before !== undefined && Date.now() - before.at < STARTED_JUST_NOW_MS && pidAlive(before.pid)) {
          return isStarting(before.pid);
        }
        const spawned = launchUnity(args.project, resolved.exe);
        started.set(norm(args.project), { pid: spawned.pid, at: Date.now() });
        const body: Record<string, unknown> = {
          launched: true,
          pid: spawned.pid,
          exe: resolved.exe,
          exeSource: resolved.source,
          editorVersion,
          projectVersion,
          ...(listed === null ? { note: EDITORS_UNKNOWN } : {}),
        };
        if (args.wait_ready !== false) {
          const project = args.project;
          let editorPid = spawned.pid;
          const { done: ready, gone, dialogs } = await waitForEditor({
            // "ready" means the BRIDGE registered - the lockfile appears
            // seconds after spawn, long before the plugin loads, and must
            // not satisfy this wait. Unity is taking that lock now: no look at it here.
            done: () => {
              const registered = registeredEditorOn(project);
              if (registered === undefined) return false;
              body.bridgePid = registered;
              return true;
            },
            gone: async () => {
              if (pidAlive(editorPid)) return false;
              const next = await findUnityPidByProject(project); // Unity has started itself again
              if (next === undefined) return true;
              if (next !== null) body.pid = editorPid = next;
              return false;
            },
            deadline: Date.now() + (args.timeout_ms ?? 180_000),
            lookAfterMs: 10_000,
            // F-15: BUSY_MODAL needs the plugin, and the plugin is exactly what
            // has not loaded yet - so ask the OS which dialog is holding it.
            dialogs: () => describeNativeDialogs(editorPid),
            sleep,
          });
          body.ready = ready;
          if (!ready) {
            const asked = (dialogs ?? []).filter((d) => d.kind !== "progress");
            const later = "unity_health_check says what it waits for";
            if (gone === true) {
              body.exited = true;
              body.hint =
                "Unity has ended again before the MCP bridge registered. Ask the user to open the project " +
                "once by hand: Unity may want a sign-in or a licence. Its log says why" +
                (process.platform === "win32" ? " (%LOCALAPPDATA%\\Unity\\Editor\\Editor.log)" : " (Editor.log)");
            } else if (asked[0] !== undefined) {
              body.blockingDialogs = asked;
              body.hint =
                `editor startup is blocked by a dialog: ${dialogName(asked[0])}` +
                (asked.length > 1 ? ` (+${asked.length - 1} more)` : "") +
                " - the user must answer it in the editor, the MCP bridge cannot register before; " +
                "then call unity_health_check" +
                (/as administrator/i.test(asked[0].title)
                  ? ". Unity asks this because this server runs as administrator, like the AI client " +
                    "that started it. Without administrator rights it does not ask"
                  : "");
            } else if (dialogs?.[0] !== undefined) {
              body.hint =
                `Unity is still starting: ${dialogName(dialogs[0])}. This window closes by itself, ` +
                `nobody has to press anything in it; the first import of a project can take many minutes. ${later}`;
            } else {
              body.hint =
                "editor process started but the bridge has not registered yet" +
                (dialogs === null ? " (is a dialog open?)" : ", and no dialog is up") +
                `: a long import or compile, or a hung editor. ${later}`;
            }
          }
        }
        return ok(body);
      }
      if (args.action === "quit") {
        if (args.project === undefined) {
          return fail(
            new UnityMcpError({
              code: "INVALID_PARAMS",
              message: "unity_editor quit: 'project' is required",
              retryable: false,
            }),
          );
        }
        const state = editorOpenOn(args.project);
        let pid = state.pid;
        let pidSource: "registry" | "os-scan" = "registry";
        if (pid === undefined) {
          // F-1: lockfile says open but the plugin never registered (Safe
          // Mode / compile failure) - the old registry-only path no-opped
          // here, in exactly the state quit exists for. Find the editor at
          // the OS level instead. Without a lockfile too: Unity asks its first
          // questions before it writes one.
          const found = await findUnityPidByProject(args.project);
          if (found === null) return ok({ closed: false, note: NOT_LISTED });
          pid = found;
          pidSource = "os-scan";
          if (pid === undefined && !state.open) {
            return ok({
              closed: false,
              running: false,
              note: "no editor holds this project - nothing to quit",
            });
          }
          if (pid === undefined) {
            return ok({
              closed: false,
              running: false,
              lockfilePresent: true,
              note:
                (process.platform === "win32"
                  ? "Unity holds this project (Temp/UnityLockfile), but no editor with windows was found for it: " +
                    "a batch run, or the Unity of another user or PC"
                  : "Temp/UnityLockfile is present but no Unity process matching this project was found - " +
                    "stale lockfile after a crash (delete it if you are sure no editor is open), or an " +
                    "editor this scan cannot see") + ". Nothing was quit.",
            });
          }
        }
        // A POSIX process list can lose argument boundaries. It can prevent
        // a second launch, but only a verified project path permits a signal.
        const windows = process.platform === "win32";
        const unverified = (result: false | null) => ok({
          closed: false,
          pid,
          note: (result === null ? "Programs could not be listed." : "Could not verify the project.") +
            ` Ask the user to check Unity process ${pid} and close it by hand.`,
        });
        const isUnity = windows && pidSource === "os-scan" ? true : await isUnityPid(pid, args.project);
        if (!isUnity) {
          if (!windows) return unverified(isUnity);
          if (isUnity === null) return ok({ closed: false, pid, note: NOT_LISTED });
          return ok({
            closed: false,
            running: false,
            note:
              `the process that the registry names for this project (${pid}) is not a Unity with this ` +
              "project: its editor has crashed, and the system has given the number to another program. " +
              "Nothing was quit. The next editor that starts removes the entry.",
          });
        }
        extra.signal.throwIfAborted();
        const graceful = await closeProcessGracefully(pid);
        const editorPid = pid;
        const { done: closed, dialogs } = await waitForEditor({
          signal: extra.signal,
          done: () => !pidAlive(editorPid),
          // A request that was not passed on is not worth waiting for.
          deadline: Date.now() + (graceful.requested ? (args.timeout_ms ?? 15_000) : 0),
          lookAfterMs: 3_000,
          dialogs: () => describeNativeDialogs(editorPid),
          sleep,
        });
        const scanNote =
          pidSource === "os-scan"
            ? "editor located by OS process scan (not in MCP discovery - Safe Mode or plugin compile failure?)"
            : undefined;
        if (closed) {
          return ok({
            closed: true,
            forced: false,
            pid,
            pidSource,
            ...(scanNote !== undefined ? { note: scanNote } : {}),
          });
        }
        if (args.force === true) {
          // The editor may have exited and its PID been reused during the grace period.
          const verified = await isUnityPid(pid, args.project);
          if (!verified) return unverified(verified);
          extra.signal.throwIfAborted();
          const killed = await killProcess(pid);
          const hardDeadline = Date.now() + 5_000;
          while (Date.now() < hardDeadline && pidAlive(pid)) {
            await sleep(500);
          }
          if (pidAlive(pid)) {
            return ok({
              closed: false,
              running: true,
              pid,
              pidSource,
              hint: `${notPassedOn("to end it")}. Ask the user to close it`,
              ...(killed.detail !== "" ? { detail: killed.detail } : {}),
            });
          }
          return ok({
            closed: true,
            forced: true,
            pid,
            pidSource,
            note: "forced kill - if the editor was mid-write, clean Library/Bee before the next start",
          });
        }
        const asked = (dialogs ?? []).filter((d) => d.kind !== "progress");
        const force = "force:true ends it at once: unsaved work is lost and Library can be damaged";
        return ok({
          closed: false,
          running: true,
          pid,
          pidSource,
          graceRequested: graceful.requested,
          ...(asked.length > 0 ? { blockingDialogs: asked } : {}),
          hint:
            (asked[0] !== undefined
              ? `the editor asks ${dialogName(asked[0])} and stays open until the user has answered it there. ${force}`
              : dialogs?.[0] !== undefined
                ? `the editor is still busy: ${dialogName(dialogs[0])}. Try again when that is done. ${force}`
                : (!graceful.requested
                    ? `${notPassedOn("to close it")}. Ask the user to close it`
                    : "still running after the grace window" +
                      (dialogs === null
                        ? ": a dialog about unsaved scenes may be open in it. Ask the user to answer it"
                        : ", and no dialog is up: it may still be saving. Try again")) +
                  `. ${force}`) + (scanNote !== undefined ? `. Note: ${scanNote}` : ""),
        });
      }
      return fail(
        new UnityMcpError({
          code: "INVALID_PARAMS",
          message: `unity_editor: unknown action '${args.action}' (status|launch|quit)`,
          retryable: false,
        }),
      );
    },
  ),

  tool(
    "asset_import",
    "Import a .unitypackage into the running Unity project as a first-class " +
      "operation (asset.importPackage) - the entry point for BOOTH assets. " +
      "Always non-interactive (no import dialog); answers with the list of " +
      "imported/changed asset paths. A package containing scripts triggers a " +
      "compile + domain reload: the call may then end as DOMAIN_RELOAD while the " +
      "import itself completes - check the result instead of importing again. " +
      "Existing assets at the same paths are overwritten. For FBX/texture " +
      "importer settings use the asset-import recipes " +
      "(fbx_import_settings_batch, texture_format_batch).",
    {
      path: z.string().describe("Absolute path to the .unitypackage file"),
      timeout_ms: z.number().int().positive().optional().describe("Per-call timeout in ms (default 300000 - imports are slow)"),
      project: projectArg,
    },
    async (args, ctx, extra) => {
      const { client } = ctx.pool.resolve(args.project);
      const bridge = makeProgressBridge(extra);
      try {
        const result = await client.call(
          "asset.importPackage",
          { path: args.path },
          {
            timeoutMs: args.timeout_ms ?? 300_000,
            onProgress: bridge.onProgress,
            signal: extra.signal,
          },
        );
        return ok(result);
      } catch (err) {
        const e = toUnityMcpError(err);
        if (e.code !== "DOMAIN_RELOAD" || nothingRan(e)) throw err;
        throw new UnityMcpError({
          ...e.obj,
          message:
            "Unity reloaded its scripts. If the import had started, it goes on by itself. " +
            "See what has arrived before you import the package again: the recipe " +
            "booth_unitypackage_import compares the package with the project.",
          retryable: false,
        });
      } finally {
        bridge.done();
      }
    },
  ),

  tool(
    "vrc_menu",
    "Expression-menu inspection for the avatar (needs the VRChat Avatars " +
      "SDK in the project). action:'tree' dumps the full menu hierarchy " +
      "(names, types, parameters, submenus; listedBefore: this submenu is " +
      "written out further up). action:'audit' " +
      "judges every control on three axes: parameter declared in " +
      "expressionParameters, parameter present in a source animator, and - " +
      "the axis that actually catches dead menu items - whether the " +
      "transforms animated by the layers using that parameter still exist " +
      "on the avatar. Judged on SOURCE controllers (post-bake AAO merges " +
      "false-positive); humanoid muscle curves and known internal dummies " +
      "are excluded. Read-only.",
    {
      action: z.string().describe("One of: tree | audit"),
      avatar: z
        .string()
        .optional()
        .describe(
          "Avatar object name/path or baked prefab asset path; default = first active avatar " +
            "in the open scenes, and the answer names the others",
        ),
      timeout_ms: z.number().int().positive().optional().describe("Per-call timeout in ms"),
      project: projectArg,
    },
    async (args, ctx, extra) => {
      const { client } = ctx.pool.resolve(args.project);
      const method =
        args.action === "tree" ? "vrc.menuTree" : args.action === "audit" ? "vrc.menuAudit" : null;
      if (method === null) {
        return fail(
          new UnityMcpError({
            code: "INVALID_PARAMS",
            message: `vrc_menu: unknown action '${args.action}' (tree|audit)`,
            retryable: false,
          }),
        );
      }
      const result = await client.call(
        method,
        { ...(args.avatar !== undefined ? { avatar: args.avatar } : {}) },
        { timeoutMs: args.timeout_ms ?? AUDIT_CALL_TIMEOUT_MS, signal: extra.signal },
      );
      return ok(result);
    },
  ),
];

export function registerTools(server: McpServer, ctx: ToolContext): void {
  for (const register of toolTable) register(server, ctx);
}
