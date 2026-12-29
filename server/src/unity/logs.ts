// Ring buffer of Unity log lines, fed from event {kind:"log"} frames and from
// the plugin's own buffer (logs.get). Queried by minimum level, regex, count
// and sinceId.

import { runInNewContext } from "node:vm";
import { makeError } from "../errors.js";

export const LOG_RING_CAPACITY = 2000;

export interface LogEntry {
  /** Server-ring id: monotonic per server session (sinceId key). */
  id: number;
  /**
   * The plugin-side LogCapture id, when the event carried one. This is the id
   * space eval responses use in their logs[] - cross-reference with this, not
   * with the server-ring id (F-7: the two spaces are intentionally distinct
   * because plugin ids reset on domain reload).
   */
  pluginId?: number;
  ts: string;
  level: string;
  message: string;
  stack?: string;
}

export interface LogQuery {
  /** Minimum severity: debug < warning < error. */
  level?: string;
  regex?: string;
  count?: number;
  sinceId?: number;
}

const LEVEL_RANK: Record<string, number> = {
  debug: 0,
  log: 0,
  info: 0,
  warning: 1,
  warn: 1,
  error: 2,
  exception: 2,
  assert: 2,
};

function rankOf(level: string): number {
  return LEVEL_RANK[level.toLowerCase()] ?? 0;
}

/** A pattern like "(a+)+$" practically never ends on some texts, and holds up the whole server. */
const REGEX_LIMIT_MS = 1_000;

/** Which of the entries match, in a context of its own: the only way to stop a pattern. */
function matching(regex: string, entries: LogEntry[]): boolean[] {
  try {
    return runInNewContext(
      `const re = new RegExp(source, "i");
       texts.map(([message, stack]) => re.test(message) || (stack !== undefined && re.test(stack)))`,
      { source: regex, texts: entries.map((e) => [e.message, e.stack]) },
      { timeout: REGEX_LIMIT_MS },
    ) as boolean[];
  } catch (err) {
    const { code, message } = err as { code?: unknown; message?: unknown };
    throw makeError(
      "INVALID_PARAMS",
      code === "ERR_SCRIPT_EXECUTION_TIMEOUT"
        ? "regex takes too long on these messages: avoid a repeat inside a repeat, such as (a+)+"
        : `invalid regex: ${String(message)}`,
    );
  }
}

export class LogRing {
  private readonly entries: LogEntry[] = [];
  /** Plugin entries in the ring. The time is needed: ids restart with every domain reload. */
  private readonly known = new Set<string>();
  private seq = 0;
  /** IDs through this one have already been available to callers as cursors. */
  private published = 0;
  private total = 0;

  constructor(private readonly capacity: number = LOG_RING_CAPACITY) {}

  /** Total pushed over the ring's lifetime (distinguishes empty vs filtered). */
  get totalPushed(): number {
    return this.total;
  }

  get lastId(): number {
    this.published = this.seq;
    return this.seq;
  }

  get size(): number {
    return this.entries.length;
  }

  /** One live event; null when the plugin's buffer already brought it, or when it comes too late. */
  push(data: unknown): LogEntry | null {
    const entry = this.add(data);
    if (entry !== null && this.entries.length > this.capacity && inTime(entry, this.entries[0]!) < 0) {
      // Older than everything in a full ring: a newer one must not make room for it.
      this.forget(this.entries.pop()!);
      return null;
    }
    this.trim();
    return entry;
  }

  /**
   * A logs.get answer: adds what the ring does not have, in its place in time.
   * Live events only start with the connection, so they miss what was logged
   * before the first call and between a domain reload and the reconnect.
   */
  merge(answer: unknown): void {
    const list = (answer as { entries?: unknown } | null | undefined)?.entries;
    if (!Array.isArray(list)) return;
    for (const data of list) this.add(data);
    // Live events can beat their snapshot. Give the combined, deduplicated
    // batch its IDs in display order, leaving earlier callers' cursors alone.
    const start = this.entries.findIndex((e) => e.id > this.published);
    if (start === -1) return;
    const batch = this.entries.splice(start);
    batch.sort(inTime);
    let id = this.seq - batch.length;
    for (const entry of batch) {
      entry.id = ++id;
      this.entries.push(entry);
    }
    this.trim();
  }

  /** Defensive extraction: the event data shape is plugin-defined. */
  private add(data: unknown): LogEntry | null {
    const d = (typeof data === "object" && data !== null ? data : {}) as Record<string, unknown>;
    const level = typeof d.level === "string" ? d.level.toLowerCase() : "info";
    const message = typeof d.message === "string" ? d.message : JSON.stringify(data);
    // The plugin's LogCapture.Entry serializes its stack as "firstStackLine";
    // accept a plain "stack" too for robustness. (Reading only d.stack meant
    // ring entries never carried a stack and stack-regex never matched.)
    const stackRaw = d.firstStackLine ?? d.stack;
    const stack = typeof stackRaw === "string" && stackRaw.length > 0 ? stackRaw : undefined;
    const ts = typeof d.ts === "string" ? d.ts : new Date().toISOString();
    const pluginId = typeof d.id === "number" && Number.isFinite(d.id) ? d.id : undefined;
    if (pluginId !== undefined) {
      const key = keyOf(pluginId, ts);
      if (this.known.has(key)) return null;
      this.known.add(key);
    }
    const entry: LogEntry = {
      id: ++this.seq,
      ...(pluginId !== undefined ? { pluginId } : {}),
      ts,
      level,
      message,
      ...(stack !== undefined ? { stack } : {}),
    };
    this.entries.push(entry);
    this.total += 1;
    return entry;
  }

  private trim(): void {
    if (this.entries.length <= this.capacity) return;
    this.entries.splice(0, this.entries.length - this.capacity).forEach((old) => this.forget(old));
  }

  private forget(old: LogEntry): void {
    if (old.pluginId !== undefined) this.known.delete(keyOf(old.pluginId, old.ts));
  }

  query(q: LogQuery = {}): LogEntry[] {
    if (q.regex !== undefined && q.regex.length > 200) {
      throw makeError("INVALID_PARAMS", "regex too long (max 200 chars)");
    }
    const minRank = q.level !== undefined ? rankOf(q.level) : 0;
    const sinceId = q.sinceId ?? 0;
    let filtered = this.entries.filter((e) => e.id > sinceId && rankOf(e.level) >= minRank);
    if (q.regex !== undefined) {
      const hits = matching(q.regex, filtered);
      filtered = filtered.filter((_, i) => hits[i]);
    }
    const count = q.count !== undefined && q.count > 0 ? q.count : 100;
    this.published = this.seq;
    return filtered.slice(-count);
  }

  clear(): void {
    this.entries.length = 0;
    this.known.clear();
  }
}

function inTime(a: LogEntry, b: LogEntry): number {
  return a.ts < b.ts ? -1 : a.ts > b.ts ? 1 : (a.pluginId ?? 0) - (b.pluginId ?? 0);
}

function keyOf(pluginId: number, ts: string): string {
  return `${pluginId}@${ts}`;
}
