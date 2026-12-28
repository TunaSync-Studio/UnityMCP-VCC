// Console log capture.
// Application.logMessageReceivedThreaded fires on ANY thread, so the callback
// only does string work and queueing (no Unity API). Entries land in a ring
// buffer (2000) and are broadcast to connected clients as {kind:"log"} event
// frames from the pump tick, throttled to 50 frames per tick. Per-request
// scopes let eval (P2) collect the logs emitted while it ran.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using UnityEditor;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor
{
    public static class LogCapture
    {
        public sealed class Entry
        {
            public string Level;
            public string Message;
            public string FirstStackLine;
            public long Id;
            public string Ts;
        }

        public const int RingCapacity = 2000;
        public const int MaxBroadcastPerTick = 50;
        private const int PendingCap = 2000;
        private const int ScopeFirst = 200;
        private const int ScopeErrors = 100;
        private const int ScopeLast = 200;

        private static readonly object _ringGate = new object();
        private static readonly Queue<Entry> _ring = new Queue<Entry>(RingCapacity);

        private static readonly ConcurrentQueue<Entry> _pending = new ConcurrentQueue<Entry>();
        private static int _pendingCount;

        private static readonly object _scopeGate = new object();
        private static readonly List<LogScope> _scopes = new List<LogScope>();

        private static long _nextId;
        private static bool _initialized;

        /// <summary>Main thread only. Called once from Bootstrap.</summary>
        public static void Init()
        {
            if (_initialized) return;
            _initialized = true;
            Application.logMessageReceivedThreaded += OnLogThreaded;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            MainThreadPump.AddTicker(Tick);
        }

        // When play mode ends, Unity stops calling the subscribers it has until
        // one is added. Nothing was captured from then to the next domain reload.
        // Our own subscription stays as it is, so no message is lost or doubled.
        private static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            Application.logMessageReceivedThreaded += Ignore;
            Application.logMessageReceivedThreaded -= Ignore;
        }

        private static void Ignore(string condition, string stackTrace, LogType type) { }

        /// <summary>Most recent entries, oldest first. Safe from any thread.</summary>
        public static Entry[] Snapshot(int max)
        {
            lock (_ringGate)
            {
                int count = _ring.Count;
                int take = max > 0 && max < count ? max : count;
                Entry[] all = _ring.ToArray();
                if (take == count) return all;
                Entry[] result = new Entry[take];
                Array.Copy(all, count - take, result, 0, take);
                return result;
            }
        }

        /// <summary>Clear the ring and any pending broadcasts (logs.clear). Safe from any thread.</summary>
        public static void Clear()
        {
            lock (_ringGate) _ring.Clear();
            Entry drained;
            while (_pending.TryDequeue(out drained))
            {
                Interlocked.Decrement(ref _pendingCount);
            }
        }

        /// <summary>Start collecting logs for one request (eval). Dispose to stop. Any thread.</summary>
        public static LogScope BeginScope()
        {
            LogScope scope = new LogScope();
            lock (_scopeGate) _scopes.Add(scope);
            return scope;
        }

        internal static void EndScope(LogScope scope)
        {
            lock (_scopeGate) _scopes.Remove(scope);
        }

        // Runs on ANY thread. Unity API is off-limits here; string work only.
        private static void OnLogThreaded(string condition, string stackTrace, LogType type)
        {
            try
            {
                Entry e = new Entry
                {
                    Level = MapLevel(type),
                    Message = condition,
                    FirstStackLine = FirstLine(stackTrace),
                    Id = Interlocked.Increment(ref _nextId),
                    Ts = DateTime.UtcNow.ToString("o"),
                };

                lock (_ringGate)
                {
                    _ring.Enqueue(e);
                    while (_ring.Count > RingCapacity) _ring.Dequeue();
                }

                lock (_scopeGate)
                {
                    for (int i = 0; i < _scopes.Count; i++) _scopes[i].Append(e);
                }

                if (Interlocked.Increment(ref _pendingCount) <= PendingCap)
                {
                    _pending.Enqueue(e);
                }
                else
                {
                    Interlocked.Decrement(ref _pendingCount); // backlog full: drop broadcast, ring keeps it
                }
            }
            catch
            {
                // Never throw out of the log callback (and never log from it).
            }
        }

        // Pump tick, main thread: broadcast at most 50 pending entries.
        private static void Tick()
        {
            TcpHost host = TcpHost.Current;
            int n = 0;
            Entry e;
            while (n < MaxBroadcastPerTick && _pending.TryDequeue(out e))
            {
                Interlocked.Decrement(ref _pendingCount);
                n++;
                if (host != null && host.ClientCount > 0)
                {
                    host.Broadcast(Frames.Event(EventKind.Log, e));
                }
            }
        }

        private static string MapLevel(LogType type)
        {
            switch (type)
            {
                case LogType.Warning: return "warning";
                case LogType.Error: return "error";
                case LogType.Assert: return "assert";
                case LogType.Exception: return "exception";
                default: return "info";
            }
        }

        private static string FirstLine(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            int nl = text.IndexOf('\n');
            string line = nl >= 0 ? text.Substring(0, nl) : text;
            line = line.Trim();
            return line.Length > 0 ? line : null;
        }

        /// <summary>
        /// Collects log entries emitted while the scope is open: of very many the
        /// first and the last ones, and the errors between them. Thread-safe.
        /// </summary>
        public sealed class LogScope : IDisposable
        {
            private readonly object _gate = new object();
            private readonly List<Entry> _first = new List<Entry>();
            private readonly Queue<Entry> _last = new Queue<Entry>();
            private int _dropped;
            private bool _disposed;

            /// <summary>How many entries are missing; null when none is.</summary>
            public int? Dropped
            {
                get { lock (_gate) return _dropped > 0 ? _dropped : (int?)null; }
            }

            internal void Append(Entry e)
            {
                lock (_gate)
                {
                    if (_first.Count < ScopeFirst)
                    {
                        _first.Add(e);
                        return;
                    }
                    _last.Enqueue(e);
                    if (_last.Count <= ScopeLast) return;
                    Entry between = _last.Dequeue();
                    if (IsError(between) && _first.Count < ScopeFirst + ScopeErrors) _first.Add(between);
                    else _dropped++;
                }
            }

            /// <summary>All collected entries so far, oldest first.</summary>
            public Entry[] Drain()
            {
                lock (_gate)
                {
                    List<Entry> all = new List<Entry>(_first);
                    all.AddRange(_last);
                    return all.ToArray();
                }
            }

            private static bool IsError(Entry e)
            {
                return e.Level == "error" || e.Level == "assert" || e.Level == "exception";
            }

            /// <summary>Messages of collected error/assert/exception entries (ErrorObj.consoleErrors).</summary>
            public string[] ErrorMessages()
            {
                List<string> result = new List<string>();
                foreach (Entry e in Drain())
                {
                    if (IsError(e)) result.Add(e.Message);
                }
                return result.ToArray();
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                EndScope(this);
            }
        }
    }
}
