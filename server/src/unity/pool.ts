// ProjectPool: one UnityClient (plus its log ring) per running Unity project.
// Clients are created lazily on first resolve and pruned once dead.

import { normalizeProjectPath, type RegistryEntry } from "../protocol.js";
import type { Config } from "../config.js";
import {
  exactlyNamed,
  isOpen,
  namesExactly,
  resolveProject,
  scanRegistry,
  type DiscoveredProject,
} from "../discovery.js";
import { makeError, toUnityMcpError } from "../errors.js";
import { UnityClient, type UnityClientOptions } from "./client.js";
import { LOG_RING_CAPACITY, LogRing } from "./logs.js";

const LOG_FETCH_TIMEOUT_MS = 10_000;

interface PooledClient {
  client: UnityClient;
  logs: LogRing;
  /** Adds the plugin's buffer to `logs`. Returns true if Unity shortened the reply. */
  syncLogs: () => Promise<boolean>;
}

export interface PooledProject extends PooledClient {
  key: string;
  entry: RegistryEntry;
}

/** Callers that come while a run is still going share it. */
function shared<T>(run: () => Promise<T>): () => Promise<T> {
  let current: Promise<T> | null = null;
  return () =>
    (current ??= run().finally(() => {
      current = null;
    }));
}

export class ProjectPool {
  private readonly clients = new Map<string, PooledClient>();
  /** The messages of every project of this session, also after its editor and client are gone. */
  private readonly rings = new Map<string, { entry: RegistryEntry; logs: LogRing }>();
  /**
   * The project each selector first resolved to in this server session. A
   * selector keeps that meaning: while that editor is down, calls fail
   * instead of re-resolving the same words to another running project whose
   * path or name merely contains them ("Avatar" -> "Avatar2",
   * "fox_neo01" -> "fox_neo01_jacket"). An editor that quits removes its
   * registry entry, so discovery alone cannot tell "not running" from "never
   * existed". No selector (the single running editor) is not remembered.
   * `exact` is false when the words were only a part of its path or name;
   * `rival` is then the project of exactly that name that was opened later.
   */
  private readonly selectorMeaning = new Map<string, { path: string; exact: boolean; rival?: string }>();

  constructor(
    private readonly cfg: Config,
    private readonly clientOverrides?: Partial<Omit<UnityClientOptions, "config" | "selector">>,
  ) {}

  /** Raw registry view (alive and dead), for health reporting. */
  listRegistry(): DiscoveredProject[] {
    return scanRegistry(this.cfg);
  }

  /**
   * Resolve a selector to a project and return its pooled client, creating it
   * lazily. Throws PROJECT_NOT_FOUND / PROJECT_AMBIGUOUS from discovery.
   */
  resolve(selector?: string): PooledProject {
    const entry = this.resolveEntry(selector);
    const key = normalizeProjectPath(entry.projectPath);
    let pooled = this.clients.get(key);
    if (pooled && pooled.client.isDisposed) {
      this.clients.delete(key);
      pooled = undefined;
    }
    if (!pooled) {
      // The ring goes on, so that a since_id of the caller keeps its place; its messages do not.
      const logs = this.rings.get(key)?.logs ?? new LogRing();
      logs.clear();
      const client = new UnityClient({
        config: this.cfg,
        // Pin the client to this exact project path; reconnects re-read the
        // registry through this selector so port changes are picked up.
        selector: entry.projectPath,
        ...this.clientOverrides,
        hooks: {
          onEvent: (ev) => {
            if (ev.kind === "log") logs.push(ev.data);
          },
          // Session change means a different editor session: cached logs are
          // stale, drop them.
          onSessionChanged: () => logs.clear(),
          // Fetched on every connect, not only when get_logs asks: the next
          // domain reload empties the plugin's buffer.
          onStateChange: (state) => {
            if (state === "ready") syncLogs().catch(() => undefined); // get_logs tries again and reports
          },
        },
      });
      const syncLogs = shared(async () => {
        try {
          const answer = await client.call(
            "logs.get",
            { count: LOG_RING_CAPACITY },
            { timeoutMs: LOG_FETCH_TIMEOUT_MS },
          );
          logs.merge(answer);
          const { total, entries } = (answer ?? {}) as Record<string, unknown>;
          return typeof total === "number" && Array.isArray(entries) && total > entries.length;
        } catch (err) {
          // A plugin without logs.get still sends live events.
          if (toUnityMcpError(err).code !== "METHOD_NOT_FOUND") throw err;
          return false;
        }
      });
      pooled = { client, logs, syncLogs };
      this.clients.set(key, pooled);
      this.rings.set(key, { entry, logs });
    }
    this.prune(key);
    return { key, entry, ...pooled };
  }

  private resolveEntry(selector?: string): RegistryEntry {
    const sel = selector?.trim() ? selector : this.cfg.projectSelector;
    if (sel === undefined) return resolveProject(this.cfg, undefined);
    const memoKey = normalizeProjectPath(sel);
    const meant = this.selectorMeaning.get(memoKey);
    if (meant === undefined) {
      const entry = resolveProject(this.cfg, sel);
      const exact = namesExactly(entry, sel);
      this.selectorMeaning.set(memoKey, { path: entry.projectPath, exact });
      return entry;
    }
    // Remembered: once that project is closed again, the words would lead to the other one.
    if (!meant.exact) meant.rival ??= exactlyNamed(this.cfg, sel)[0]?.projectPath;
    if (meant.rival !== undefined) {
      throw makeError(
        "PROJECT_AMBIGUOUS",
        `"${sel}" has meant ${meant.path} so far in this session, and a project with exactly this ` +
          `name has been opened since: ${meant.rival}. Pass the full path of the one you want.`,
        { detail: { selector: sel, project: meant.path } },
      );
    }
    try {
      return resolveProject(this.cfg, meant.path);
    } catch (err) {
      const e = toUnityMcpError(err);
      if (e.code !== "PROJECT_NOT_FOUND") throw err;
      throw makeError(
        "PROJECT_NOT_FOUND",
        `"${sel}" means ${meant.path} in this session (it resolved there first), and that ` +
          "editor is not running (or Unity MCP is turned off in it). Start it, or pass the " +
          "full path of the project you want.",
        {
          detail: {
            selector: sel,
            project: meant.path,
            ...(e.obj.detail !== null && typeof e.obj.detail === "object" ? e.obj.detail : {}),
          },
        },
      );
    }
  }

  /**
   * The messages that arrived from an editor which is gone: the last ones before
   * a crash are what one looks for. null when this session has none of it.
   */
  logsLeftBy(selector?: string): { project: string; logs: LogRing } | null {
    const sel = selector?.trim() ? selector : this.cfg.projectSelector;
    const meant = sel === undefined ? undefined : this.selectorMeaning.get(normalizeProjectPath(sel));
    const name = meant?.path ?? sel;
    const hits = [...this.rings.values()].filter(
      ({ entry, logs }) => logs.size > 0 && (name === undefined || namesExactly(entry, name)),
    );
    const [hit] = hits;
    return hit !== undefined && hits.length === 1 ? { project: hit.entry.projectPath, logs: hit.logs } : null;
  }

  /** Drop clients that are failed AND no longer present in the registry. */
  prune(keepKey?: string): void {
    if (this.clients.size === 0) return;
    const registered = new Set(
      scanRegistry(this.cfg)
        .filter(isOpen)
        .map((d) => normalizeProjectPath(d.entry.projectPath)),
    );
    for (const [key, pooled] of this.clients) {
      if (key === keepKey) continue;
      if (pooled.client.isDisposed) {
        this.clients.delete(key);
        continue;
      }
      if (pooled.client.getState() === "failed" && !registered.has(key)) {
        pooled.client.dispose();
        this.clients.delete(key);
      }
    }
  }

  disposeAll(): void {
    for (const [key, pooled] of this.clients) {
      pooled.client.dispose();
      this.clients.delete(key);
    }
  }
}
