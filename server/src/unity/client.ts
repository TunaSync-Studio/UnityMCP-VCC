// UnityClient: Connection + PendingMap + the reconnect state machine from
// PROTOCOL.md. One client per Unity project. Calls made while not ready wait
// in a hold queue until ready or their own deadline.
//
// idle -> discovering -> connecting -> handshaking -> ready
// ready --bye(domain_reload)----------> degraded(grace 180 s) -> reconnecting
// ready --close/err, registry pid alive-> degraded(grace 30 s) -> reconnecting
// ready --close, registry pid dead-----> discovering
// first connect refused, pid alive-----> reconnecting (180 s, once per registry entry)
// welcome.editor.sessionId changed-----> invalidate caches -> ready
// *     --grace exhausted--------------> failed (fail fast, re-discover 10 s)

import { randomUUID } from "node:crypto";
import { Connection } from "../transport/connection.js";
import { PendingMap } from "../transport/pending.js";
import { resolveProject } from "../discovery.js";
import { UnityMcpError, errorMessage, makeError, nothingRan } from "../errors.js";
import { SERVER_VERSION } from "../version.js";
import { MAX_TIMEOUT_MS, type Config } from "../config.js";
import {
  MAX_IN_FLIGHT,
  PROTOCOL_V,
  type ByePayload,
  type Envelope,
  type EventPayload,
  type HelloPayload,
  type ProgressPayload,
  type RegistryEntry,
  type ReqPayload,
  type WelcomePayload,
} from "../protocol.js";

export type ClientState =
  | "idle"
  | "discovering"
  | "connecting"
  | "handshaking"
  | "ready"
  | "degraded"
  | "reconnecting"
  | "failed";

export interface CallOptions {
  timeoutMs?: number;
  onProgress?: (p: ProgressPayload) => void;
  signal?: AbortSignal;
  /**
   * Send only over a connection whose welcome satisfies this predicate. It is
   * evaluated when the request is actually written - right away, or when it
   * leaves the hold queue after a reconnect - so a check made earlier against
   * another connection's welcome cannot be outlived. Unmet: the call rejects
   * with VERSION_UNSUPPORTED (detail.precondition "requireWelcome") and
   * nothing is sent.
   */
  requireWelcome?: (welcome: WelcomePayload) => boolean;
}

export interface UnityClientHooks {
  onEvent?: (ev: EventPayload) => void;
  /** Editor sessionId changed across a reconnect: caches must be invalidated. */
  onSessionChanged?: (oldId: string, newId: string) => void;
  onStateChange?: (state: ClientState) => void;
}

export interface UnityClientOptions {
  config: Config;
  /** Project selector; falls back to config.projectSelector. */
  selector?: string;
  hooks?: UnityClientHooks;
  // Test knobs - production uses the protocol defaults.
  heartbeatMs?: number;
  helloTimeoutMs?: number;
  graceReloadMs?: number;
  graceCloseMs?: number;
  rediscoverMs?: number;
  backoffMs?: readonly number[];
  busyRetryMs?: number;
  answerSlackMs?: number;
  pendingSweepMs?: number;
}

interface HoldEntry {
  env: Envelope<ReqPayload>;
  deadlineAt: number;
  timer: NodeJS.Timeout;
  resolve: (v: unknown) => void;
  reject: (e: unknown) => void;
  onProgress?: (p: ProgressPayload) => void;
  signal?: AbortSignal;
  abortHandler?: () => void;
  requireWelcome?: (welcome: WelcomePayload) => boolean;
}

export interface UnityClientStats {
  reconnects: number;
  sessionChanges: number;
  lateDrops: number;
  timeouts: number;
  unmatched: number;
}

const BACKOFF_MS: readonly number[] = [250, 500, 1000, 2000, 5000];
const GRACE_RELOAD_MS = 180_000;
const GRACE_CLOSE_MS = 30_000;
const REDISCOVER_MS = 10_000;
/** How long to leave a busy Unity alone before asking again. */
const BUSY_RETRY_MS = 1_000;
/** At most this much of a call's time is kept for the request itself instead of waiting. */
const BUSY_RESERVE_MS = 10_000;
/** The plugin keeps the same deadline and knows more about it; its answer comes first, on a busy PC a little late. */
const ANSWER_SLACK_MS = 3_000;

function jitter(ms: number): number {
  // +/- 20 percent
  return Math.max(10, Math.round(ms * (0.8 + Math.random() * 0.4)));
}

function sleep(ms: number): Promise<void> {
  return new Promise((resolve) => {
    const t = setTimeout(resolve, ms);
    t.unref?.();
  });
}

/** The plugin answered DOMAIN_RELOAD and says that nothing of the request had run. */
function reloadBeforeStart(err: unknown): boolean {
  return err instanceof UnityMcpError && err.code === "DOMAIN_RELOAD" && nothingRan(err);
}

/**
 * The plugin refused because Unity's main thread is silent, and no dialog waits for
 * somebody: an import, a compile, a script reload, a long command. Nothing of the
 * request ran, and Unity will answer again by itself.
 */
export function onlyBusy(err: unknown): err is UnityMcpError {
  if (!(err instanceof UnityMcpError) || err.code !== "BUSY_MODAL") return false;
  const detail = err.obj.detail as
    | { modalCount?: unknown; modal?: { kind?: unknown } | null }
    | null
    | undefined;
  if (detail?.modalCount === 0) return true;
  return detail?.modalCount === 1 && detail.modal?.kind === "progress";
}

/** The editor writes a new entry each time it begins to listen. */
function entryId(entry: RegistryEntry): string {
  return `${entry.pid} ${entry.startedAt}`;
}

function busyMessage(err: UnityMcpError): string {
  const silentMs = (err.obj.detail as { lastTickAgoMs?: unknown }).lastTickAgoMs;
  const since = typeof silentMs === "number" ? ` (no answer for ${Math.round(silentMs / 1000)} s)` : "";
  return `waiting: Unity is busy${since}`;
}

/**
 * Nobody listens on the port, the listener closed at once, or it does not get to answer:
 * an editor that is starting or reloading its scripts.
 */
function notReadyYet(err: unknown): boolean {
  const code = (err as { code?: unknown } | null)?.code;
  return ["ECONNREFUSED", "ECONNRESET", "UNITY_UNREACHABLE", "HELLO_TIMEOUT"].includes(String(code));
}

/** For errors of requests that were never sent, or refused before anything of them ran. */
const NOTHING_RAN = { started: false };

/** Protocol.Deserialize counts every object and array, including the envelope. */
function tooDeep(value: unknown, remaining = 64): boolean {
  if (value === null || typeof value !== "object") return false;
  if (remaining === 0) return true;
  const children = Array.isArray(value) ? value : Object.values(value);
  return children.some((child) => tooDeep(child, remaining - 1));
}

function isAborted(signal: AbortSignal | undefined): boolean {
  return signal?.aborted === true;
}

export class UnityClient {
  readonly sessionId: string = randomUUID();
  private readonly cfg: Config;
  private readonly selector: string | undefined;
  private readonly hooks: UnityClientHooks;
  private readonly pending: PendingMap;
  private conn: Connection | null = null;
  private stateValue: ClientState = "idle";
  private welcomeValue: WelcomePayload | null = null;
  private currentEntry: RegistryEntry | null = null;
  private readonly holdQueue: HoldEntry[] = [];
  private loopRunning = false;
  private graceDeadlineAt: number | null = null;
  /** Why the last attempt to connect failed, as a sentence; null while connected. */
  private noConnection: string | null = null;
  /** The registry entry that was connected, or had its time to begin listening. The editor writes a new one per reload. */
  private waitedFor: string | null = null;
  private lastBye: ByePayload | null = null;
  /** The connection of an editor that has begun a domain reload: nothing new goes there. */
  private reloadingConn: Connection | null = null;
  private lastSessionId: string | null = null;
  private rediscoverTimer: NodeJS.Timeout | null = null;
  private disposed = false;
  private reconnectCount = 0;
  private sessionChangeCount = 0;
  private readonly graceReloadMs: number;
  private readonly graceCloseMs: number;
  private readonly rediscoverMs: number;
  private readonly backoffMs: readonly number[];
  private readonly busyRetryMs: number;
  private readonly answerSlackMs: number;
  private readonly heartbeatMs: number | undefined;
  private readonly helloTimeoutMs: number | undefined;

  constructor(opts: UnityClientOptions) {
    this.cfg = opts.config;
    this.selector = opts.selector ?? opts.config.projectSelector;
    this.hooks = opts.hooks ?? {};
    this.graceReloadMs = opts.graceReloadMs ?? GRACE_RELOAD_MS;
    this.graceCloseMs = opts.graceCloseMs ?? GRACE_CLOSE_MS;
    this.rediscoverMs = opts.rediscoverMs ?? REDISCOVER_MS;
    this.backoffMs = opts.backoffMs ?? BACKOFF_MS;
    this.busyRetryMs = opts.busyRetryMs ?? BUSY_RETRY_MS;
    this.answerSlackMs = opts.answerSlackMs ?? ANSWER_SLACK_MS;
    this.heartbeatMs = opts.heartbeatMs;
    this.helloTimeoutMs = opts.helloTimeoutMs;
    this.pending = new PendingMap({
      onTimeout: (id) => this.sendCancelFrame(id),
      ...(opts.pendingSweepMs !== undefined ? { sweepMs: opts.pendingSweepMs } : {}),
    });
  }

  getState(): ClientState {
    return this.stateValue;
  }

  getWelcome(): WelcomePayload | null {
    return this.welcomeValue;
  }

  getEntry(): RegistryEntry | null {
    return this.currentEntry;
  }

  get isDisposed(): boolean {
    return this.disposed;
  }

  get stats(): UnityClientStats {
    return {
      reconnects: this.reconnectCount,
      sessionChanges: this.sessionChangeCount,
      lateDrops: this.pending.stats.lateDrops,
      timeouts: this.pending.stats.timeouts,
      unmatched: this.pending.stats.unmatched,
    };
  }

  /** Test-only escape hatch for the ghost-socket regression test. */
  get currentConnectionForTest(): Connection | null {
    return this.conn;
  }

  /**
   * Send a request to the plugin. Lazily connects on first use; while the
   * client is degraded/reconnecting the call waits in the hold queue until
   * ready or its own deadline.
   */
  call(method: string, params: unknown, opts?: CallOptions): Promise<unknown> {
    if (this.disposed) {
      return Promise.reject(makeError("UNITY_UNREACHABLE", "client is disposed"));
    }
    if (opts?.signal?.aborted) {
      return Promise.reject(makeError("CANCELLED", "aborted before send"));
    }
    const timeoutMs = Math.min(opts?.timeoutMs ?? this.cfg.defaultTimeoutMs, MAX_TIMEOUT_MS);
    const deadlineAt = Date.now() + timeoutMs;
    const env: Envelope<ReqPayload> = {
      id: randomUUID(),
      type: "req",
      payload: { method, params, timeoutMs },
    };
    if (this.canSend()) {
      const unmet = this.unmetWelcome(opts?.requireWelcome);
      if (unmet !== null) return Promise.reject(unmet);
      return this.sendNow(env, deadlineAt, opts);
    }
    return this.enqueue(env, deadlineAt, opts);
  }

  /** CallOptions.requireWelcome against the live connection's welcome. */
  private unmetWelcome(
    requireWelcome: ((welcome: WelcomePayload) => boolean) | undefined,
  ): UnityMcpError | null {
    if (requireWelcome === undefined) return null;
    const welcome = this.welcomeValue;
    if (welcome !== null && requireWelcome(welcome)) return null;
    return makeError(
      "VERSION_UNSUPPORTED",
      "the connected Unity plugin does not meet this request's requirement; nothing was sent",
      {
        detail: {
          precondition: "requireWelcome",
          pluginVersion: welcome?.plugin?.version ?? null,
        },
      },
    );
  }

  dispose(): void {
    if (this.disposed) return;
    this.disposed = true;
    this.clearRediscover();
    const conn = this.conn;
    this.conn = null;
    conn?.destroy();
    this.rejectAllHeld(makeError("UNITY_UNREACHABLE", "client is disposed"));
    this.pending.dispose();
    this.setState("failed");
  }

  // ---- send / hold ----

  private canSend(): boolean {
    return (
      this.stateValue === "ready" &&
      this.conn !== null &&
      this.conn !== this.reloadingConn &&
      this.pending.size < MAX_IN_FLIGHT
    );
  }

  /**
   * Send, and send again when nothing of the request ran:
   * - a domain reload came first (detail.started === false): evals wait for a
   *   running compile, and the reload that ends it would fail every one of them;
   * - Unity was only busy: ask again until it answers. After a script change a
   *   large project is silent for many seconds, and every first call met that.
   * A request that had started is never repeated.
   */
  private async sendNow(
    env: Envelope<ReqPayload>,
    deadlineAt: number,
    opts?: CallOptions,
  ): Promise<unknown> {
    const conn = this.conn;
    try {
      return await this.sendOnce(env, deadlineAt, opts);
    } catch (err) {
      if (this.disposed || isAborted(opts?.signal)) throw err;
      if (reloadBeforeStart(err)) {
        this.reloadingConn = conn;
      } else if (onlyBusy(err) && this.canWaitForBusy(env, deadlineAt)) {
        opts?.onProgress?.({ message: busyMessage(err), phase: "waiting", seq: 0 });
        await sleep(this.busyRetryMs);
        if (this.disposed) throw err;
        if (isAborted(opts?.signal)) {
          throw makeError("CANCELLED", "cancelled while waiting for Unity");
        }
      } else {
        throw err;
      }
      return this.enqueue({ ...env, id: randomUUID() }, deadlineAt, opts);
    }
  }

  /**
   * Waiting stops while there is still time left for the request itself: one
   * that starts in its last second ends as a TIMEOUT that may have done
   * something. The caller then gets the busy error, which names the reason.
   */
  private canWaitForBusy(env: Envelope<ReqPayload>, deadlineAt: number): boolean {
    const reserveMs = Math.min(BUSY_RESERVE_MS, (env.payload.timeoutMs ?? 0) / 6);
    return Date.now() + this.busyRetryMs < deadlineAt - reserveMs;
  }

  private sendOnce(
    env: Envelope<ReqPayload>,
    deadlineAt: number,
    opts?: CallOptions,
  ): Promise<unknown> {
    // A parse error has no request ID to correlate. Reject before registering
    // a timeout, after the welcome check has selected the actual wire format.
    if (tooDeep(env)) {
      return Promise.reject(makeError(
        "INVALID_PARAMS",
        "Nothing ran. Reduce the nesting in the arguments. Unity accepts up to 64 levels per request.",
        { detail: NOTHING_RAN },
      ));
    }
    const promise = this.pending.register(env.id, {
      deadlineAt: deadlineAt + this.answerSlackMs,
      ...(opts?.onProgress ? { onProgress: opts.onProgress } : {}),
    });
    const wired = this.wireAbort(env.id, promise, opts?.signal);
    // The time that is left, not the whole of it: part may be spent on waiting.
    const timeoutMs = Math.max(1, deadlineAt - Date.now());
    if (this.conn?.send({ ...env, payload: { ...env.payload, timeoutMs } }) !== true) {
      // L-7 (audit): a failed write used to sit silently until the 60 s
      // timeout. The socket raced shut - answer now, retryably.
      this.pending.cancelLocal(env.id, {
        code: "UNITY_UNREACHABLE",
        message: "connection could not transmit (socket closed mid-send)",
        retryable: true,
      });
    }
    return wired;
  }

  private wireAbort(
    id: string,
    promise: Promise<unknown>,
    signal?: AbortSignal,
  ): Promise<unknown> {
    if (!signal) return promise;
    const onAbort = (): void => {
      this.cancelInFlight(id);
    };
    signal.addEventListener("abort", onAbort, { once: true });
    return promise.finally(() => signal.removeEventListener("abort", onAbort));
  }

  private cancelInFlight(id: string): void {
    const wasPending = this.pending.cancelLocal(id, {
      code: "CANCELLED",
      message: "cancelled by caller",
      retryable: false,
    });
    if (wasPending) this.sendCancelFrame(id);
  }

  private sendCancelFrame(targetId: string): void {
    const conn = this.conn;
    if (conn === null || conn.state !== "ready") return;
    const env: Envelope = { id: randomUUID(), type: "cancel", payload: { targetId } };
    this.pending.expectAck(env.id);
    conn.send(env);
  }

  private enqueue(
    env: Envelope<ReqPayload>,
    deadlineAt: number,
    opts?: CallOptions,
  ): Promise<unknown> {
    const holdMs = Math.max(1, deadlineAt - Date.now());
    return new Promise<unknown>((resolve, reject) => {
      const entry: HoldEntry = {
        env,
        deadlineAt,
        resolve,
        reject,
        ...(opts?.onProgress ? { onProgress: opts.onProgress } : {}),
        ...(opts?.signal ? { signal: opts.signal } : {}),
        ...(opts?.requireWelcome ? { requireWelcome: opts.requireWelcome } : {}),
        timer: setTimeout(() => {
          if (this.removeHold(entry)) {
            const why = this.noConnection === null ? "" : `: ${this.noConnection}`;
            reject(
              makeError("TIMEOUT", `timed out after ${holdMs} ms waiting for Unity${why}`, {
                retryable: true,
                detail: NOTHING_RAN,
              }),
            );
          }
        }, holdMs),
      };
      entry.timer.unref?.();
      if (opts?.signal) {
        const onAbort = (): void => {
          if (this.removeHold(entry)) {
            reject(makeError("CANCELLED", "cancelled while waiting for Unity"));
          }
        };
        entry.abortHandler = onAbort;
        opts.signal.addEventListener("abort", onAbort, { once: true });
      }
      this.holdQueue.push(entry);
      this.kickLoop();
    });
  }

  /** Remove a hold entry and detach its timers/listeners. True if it was held. */
  private removeHold(entry: HoldEntry): boolean {
    const idx = this.holdQueue.indexOf(entry);
    if (idx === -1) return false;
    this.holdQueue.splice(idx, 1);
    this.detachHold(entry);
    return true;
  }

  private detachHold(entry: HoldEntry): void {
    clearTimeout(entry.timer);
    if (entry.signal && entry.abortHandler) {
      entry.signal.removeEventListener("abort", entry.abortHandler);
    }
  }

  private flushHold(): void {
    while (this.holdQueue.length > 0 && this.canSend()) {
      const entry = this.holdQueue.shift();
      if (!entry) return;
      this.detachHold(entry);
      if (entry.signal?.aborted) {
        entry.reject(makeError("CANCELLED", "cancelled while waiting for Unity"));
        continue;
      }
      const remaining = entry.deadlineAt - Date.now();
      if (remaining <= 0) {
        entry.reject(
          makeError("TIMEOUT", "deadline passed while waiting for Unity", {
            retryable: true,
            detail: NOTHING_RAN,
          }),
        );
        continue;
      }
      const unmet = this.unmetWelcome(entry.requireWelcome);
      if (unmet !== null) {
        entry.reject(unmet);
        continue;
      }
      this.sendNow(entry.env, entry.deadlineAt, entry).then(entry.resolve, entry.reject);
    }
  }

  private rejectAllHeld(err: UnityMcpError): void {
    const { detail } = err.obj;
    const known = typeof detail === "object" && detail !== null ? detail : {};
    const held = new UnityMcpError({ ...err.obj, detail: { ...known, ...NOTHING_RAN } });
    while (this.holdQueue.length > 0) {
      const entry = this.holdQueue.shift();
      if (!entry) return;
      this.detachHold(entry);
      entry.reject(held);
    }
  }

  // ---- state machine ----

  private setState(next: ClientState): void {
    if (this.stateValue === next) return;
    this.stateValue = next;
    this.hooks.onStateChange?.(next);
  }

  private kickLoop(): void {
    if (this.disposed) return;
    if (this.stateValue === "ready") {
      this.flushHold();
      return;
    }
    if (this.loopRunning) return;
    if (this.stateValue === "failed") {
      // A new call while failed triggers one fresh fail-fast attempt.
      this.graceDeadlineAt = null;
    }
    void this.runLoop();
  }

  /**
   * Single connect loop. With a grace window (degraded after bye/close, or an
   * editor that does not listen yet) attempts repeat with backoff until the
   * grace deadline, then the client fails and held calls get
   * RECONNECT_TIMEOUT. Without one, one attempt is made and failure is
   * fail-fast.
   */
  private async runLoop(): Promise<void> {
    if (this.loopRunning || this.disposed) return;
    this.loopRunning = true;
    try {
      let attempt = 0;
      for (;;) {
        if (this.disposed) return;
        const inGrace = this.graceDeadlineAt !== null;
        if (inGrace && Date.now() >= (this.graceDeadlineAt ?? 0)) {
          this.enterFailed(
            makeError(
              "RECONNECT_TIMEOUT",
              `gave up waiting for Unity: ${this.noConnection ?? "no connection"}. Ask the user to look at ` +
                "the editor: it may be compiling, or show a dialog. If neither, restart it",
              { retryable: false },
            ),
          );
          return;
        }
        this.setState(inGrace ? "reconnecting" : "discovering");

        let entry: RegistryEntry;
        try {
          entry = resolveProject(this.cfg, this.selector);
        } catch (err) {
          if (!inGrace) {
            this.enterFailed(
              err instanceof UnityMcpError
                ? err
                : makeError("PROJECT_NOT_FOUND", errorMessage(err)),
            );
            return;
          }
          this.noConnection = errorMessage(err);
          attempt += 1;
          await sleep(this.backoffDelay(attempt));
          continue;
        }

        this.currentEntry = entry;
        this.setState("connecting");
        const conn = new Connection({
          host: "127.0.0.1",
          port: entry.port,
          hello: this.buildHello(entry),
          ...(this.helloTimeoutMs !== undefined ? { helloTimeoutMs: this.helloTimeoutMs } : {}),
          ...(this.heartbeatMs !== undefined ? { heartbeatMs: this.heartbeatMs } : {}),
          events: {
            onHandshaking: () => {
              if (!this.disposed && this.stateValue === "connecting") {
                this.setState("handshaking");
              }
            },
            onRes: (id, payload) => {
              if (this.conn !== conn) return;
              this.pending.resolveRes(id, payload);
              this.flushHold();
            },
            onProgress: (id, payload) => {
              if (this.conn !== conn) return;
              this.pending.progress(id, payload);
            },
            onEvent: (payload) => {
              if (this.conn !== conn) return;
              this.hooks.onEvent?.(payload);
            },
            onBye: (payload) => {
              if (this.conn !== conn) return;
              this.lastBye = payload;
              // What is sent now would be lost with this connection: hold it.
              if (payload.reason === "domain_reload") this.reloadingConn = conn;
            },
            onError: (err) => {
              if (this.conn !== conn) return;
              console.error(`[unity-mcp] connection error: ${errorMessage(err)}`);
            },
            onClose: () => {
              this.handleClose(conn);
            },
          },
        });

        try {
          const welcome = await conn.connect();
          if (this.disposed) {
            conn.destroy();
            return;
          }
          this.adopt(conn, welcome);
          return;
        } catch (err) {
          conn.destroy();
          if (err instanceof UnityMcpError && err.code === "VERSION_UNSUPPORTED") {
            this.enterFailed(err);
            return;
          }
          if (err instanceof UnityMcpError && err.code === "AUTH_REQUIRED") {
            // Terminal: retrying with the same registry token cannot succeed,
            // so fail fast instead of entering a retry loop. The background
            // rediscover picks up a fresh registry entry (new token) later.
            this.enterFailed(
              makeError(
                "AUTH_REQUIRED",
                "registry token mismatch - is the editor running as a different user?",
                { detail: { pluginMessage: err.obj.message } },
              ),
            );
            return;
          }
          this.noConnection = `the editor runs, but takes no connection (${errorMessage(err)})`;
          if (!inGrace) {
            const id = entryId(entry);
            if (!notReadyYet(err) || this.waitedFor === id) {
              this.enterFailed(
                makeError("UNITY_UNREACHABLE", `connect to Unity failed: ${errorMessage(err)}`),
              );
              return;
            }
            // The editor is there, its listener is not: it is reloading scripts, as
            // a project with the VRChat SDK does right after it was opened.
            this.waitedFor = id;
            this.graceDeadlineAt = Date.now() + this.graceReloadMs;
          }
          attempt += 1;
          await sleep(this.backoffDelay(attempt));
        }
      }
    } finally {
      this.loopRunning = false;
    }
  }

  private backoffDelay(attempt: number): number {
    const idx = Math.min(attempt - 1, this.backoffMs.length - 1);
    return jitter(this.backoffMs[idx] ?? 5000);
  }

  private buildHello(entry: RegistryEntry): HelloPayload {
    return {
      v: { min: 1, max: PROTOCOL_V },
      client: {
        name: "unity-mcp-server",
        version: SERVER_VERSION,
        pid: process.pid,
        sessionId: this.sessionId,
        // v2.1: echo the registry token so the plugin can authenticate us.
        ...(entry.token !== undefined && entry.token.length > 0 ? { token: entry.token } : {}),
      },
      features: [],
    };
  }

  private adopt(conn: Connection, welcome: WelcomePayload): void {
    if (this.conn !== null && this.conn !== conn) {
      this.conn.destroy();
    }
    this.conn = conn;
    this.welcomeValue = welcome;
    this.graceDeadlineAt = null;
    this.noConnection = null;
    if (this.currentEntry !== null) this.waitedFor = entryId(this.currentEntry);
    this.lastBye = null;
    this.clearRediscover();
    const sid = welcome.editor.sessionId;
    if (this.lastSessionId !== null && this.lastSessionId !== sid) {
      this.sessionChangeCount += 1;
      this.hooks.onSessionChanged?.(this.lastSessionId, sid);
    }
    if (this.lastSessionId !== null) this.reconnectCount += 1;
    this.lastSessionId = sid;
    this.setState("ready");
    conn.release();
    this.flushHold();
  }

  private handleClose(conn: Connection): void {
    // Ghost guard: a stale connection closing must never touch live state.
    if (this.conn !== conn) return;
    this.conn = null;
    if (this.disposed) return;

    const bye = this.lastBye;
    this.lastBye = null;

    // Anything the plugin left in flight cannot complete on this connection.
    this.pending.failAll(
      bye?.reason === "domain_reload"
        ? {
            code: "DOMAIN_RELOAD",
            message: "connection closed for domain reload",
            retryable: true,
            // The plugin answers all it has received before it says bye, so what
            // is still open here crossed the bye and never ran.
            detail: { started: false },
          }
        : { code: "UNITY_UNREACHABLE", message: "connection to Unity closed", retryable: false },
    );

    // Only domain_reload promises a comeback. quit/shutdown - and any reason
    // this server does not know, e.g. the operator stop of plugins up to 2.6.10
    // ("disabled_by_operator") - fail fast; the rediscover timer reconnects
    // once the editor advertises itself again.
    if (bye && bye.reason !== "domain_reload") {
      this.enterFailed(makeError("UNITY_UNREACHABLE", `Unity said bye (${String(bye.reason)})`));
      return;
    }

    if (bye?.reason === "domain_reload") {
      this.graceDeadlineAt = Date.now() + this.graceReloadMs;
      this.setState("degraded");
      void this.runLoop();
      return;
    }

    // Unexpected close: registry pid still alive -> short grace reconnect;
    // pid dead -> fresh discovery (project may have moved ports or gone away).
    let stillRegistered = false;
    try {
      resolveProject(this.cfg, this.selector);
      stillRegistered = true;
    } catch {
      stillRegistered = false;
    }
    if (stillRegistered) {
      this.graceDeadlineAt = Date.now() + this.graceCloseMs;
      this.setState("degraded");
    } else {
      this.graceDeadlineAt = null;
      this.setState("discovering");
    }
    void this.runLoop();
  }

  private enterFailed(err: UnityMcpError): void {
    this.graceDeadlineAt = null;
    this.setState("failed");
    this.rejectAllHeld(err);
    this.scheduleRediscover();
  }

  private scheduleRediscover(): void {
    if (this.rediscoverTimer !== null || this.disposed) return;
    this.rediscoverTimer = setInterval(() => {
      if (this.disposed || this.stateValue !== "failed") {
        this.clearRediscover();
        return;
      }
      try {
        resolveProject(this.cfg, this.selector);
      } catch {
        return; // still nothing to connect to
      }
      this.clearRediscover();
      this.graceDeadlineAt = null;
      void this.runLoop();
    }, this.rediscoverMs);
    this.rediscoverTimer.unref?.();
  }

  private clearRediscover(): void {
    if (this.rediscoverTimer !== null) {
      clearInterval(this.rediscoverTimer);
      this.rediscoverTimer = null;
    }
  }
}
