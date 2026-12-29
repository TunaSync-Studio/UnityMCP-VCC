// Request dispatcher.
// Dispatch() runs on a transport thread: it validates the req, answers the
// sys.status fast path and watchdog/backpressure failures right there, and
// hops real handlers onto the main thread via MainThreadPump. Handlers are
// async Task and resume on the main thread (Unity SynchronizationContext).
// A CancellationTokenSource enforces the deadline even for handlers that
// never observe their token: the token callback resolves the request and the
// late handler result is dropped.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace TunaSync.UnityMCP.Editor
{
    /// <summary>Throw from a handler to answer with a specific protocol ErrorObj.</summary>
    public sealed class McpHandlerException : Exception
    {
        public readonly ErrorObj Error;

        public McpHandlerException(ErrorObj error)
            : base(error != null ? error.Message : "handler error")
        {
            Error = error ?? ErrorObj.Make(ErrorCodes.HandlerException, "handler error");
        }

        public McpHandlerException(string code, string message, bool retryable = false)
            : this(ErrorObj.Make(code, message, retryable))
        {
        }
    }

    /// <summary>Per-request context handed to handlers (main thread).</summary>
    public sealed class RequestContext
    {
        public readonly string SessionId;
        public readonly string ReqId;
        public readonly CancellationToken Token;
        private readonly Action<double?, string, string> _emit;
        private readonly Action _markStarted;

        internal RequestContext(string sessionId, string reqId, CancellationToken token, Action<double?, string, string> emit, Action markStarted = null)
        {
            SessionId = sessionId;
            ReqId = reqId;
            Token = token;
            _emit = emit;
            _markStarted = markStarted;
        }

        /// <summary>
        /// For methods registered with startsLate: call this right before the
        /// first side effect. Until then a domain reload or the deadline answers
        /// "not started", and the client may send the request again: after such
        /// an answer this throws, so that nothing runs twice.
        /// </summary>
        public void MarkStarted()
        {
            if (_markStarted != null) _markStarted();
        }

        /// <summary>Emit a progress frame on this request's id. Safe from any thread.</summary>
        public void Progress(double? pct = null, string message = null, string phase = null)
        {
            if (_emit != null) _emit(pct, message, phase);
        }
    }

    public static class Dispatcher
    {
        public const int DefaultTimeoutMs = 60000;
        public const int MaxTimeoutMs = 24 * 60 * 60 * 1000;
        public const long BusyModalThresholdMs = 3000;

        /// <summary>Last non-sys request, for the status window (any client).</summary>
        public static string LastRequestMethod { get; private set; }
        public static DateTime LastRequestAtUtc { get; private set; }

        private sealed class MethodReg
        {
            public string Name;
            public bool RequiresLease;
            public bool OffMainThread;
            public bool StartsLate;
            public Func<JObject, RequestContext, Task<object>> Handler;
        }

        internal sealed class InFlight
        {
            public string Key;                     // sessionInstanceId + ":" + reqId
            public string ReqId;
            public string SessionId;               // hello.client.sessionId (lease identity)
            public ClientSession Session;
            public string Method;
            public bool RequiresLease;
            public CancellationTokenSource Cts;
            public volatile string CancelReason;   // null => deadline (TIMEOUT)
            public int Resolved;                   // 0/1 via Interlocked
            public int ProgressSeq;
            private static long _received;
            public readonly long Order = Interlocked.Increment(ref _received);
            private int _phase;                    // 0 waiting, 1 may have changed something, 2 closed unstarted

            /// <summary>Right before the first side effect. Throws once the request was answered as "nothing ran".</summary>
            public void MarkStarted()
            {
                if (Session.IsClosed) throw new McpHandlerException(ErrorCodes.Cancelled, "Connection closed.");
                if (Interlocked.CompareExchange(ref _phase, 1, 0) == 2) throw new OperationCanceledException();
                if (RequiresLease && !LeaseManager.EnsureHeldForWrite(SessionId))
                    throw new McpHandlerException(ErrorCodes.LeaseLost, "Write lease lost before the command started.");
            }

            /// <summary>
            /// True when nothing of the request ran - and from then on nothing will, so
            /// that the client may send it again.
            /// </summary>
            public bool CloseUnstarted()
            {
                return Interlocked.CompareExchange(ref _phase, 2, 0) != 1;
            }
        }

        private static readonly ConcurrentDictionary<string, MethodReg> _methods =
            new ConcurrentDictionary<string, MethodReg>(StringComparer.Ordinal);
        private static readonly ConcurrentDictionary<string, InFlight> _inflight =
            new ConcurrentDictionary<string, InFlight>(StringComparer.Ordinal);

        /// <param name="offMainThread">
        /// For a read that uses no Unity API and finishes at once: answered on the
        /// transport thread, so it also works while the editor is stuck.
        /// </param>
        /// <param name="startsLate">
        /// For a handler that first waits or compiles and calls
        /// <see cref="RequestContext.MarkStarted"/> itself before it changes anything.
        /// </param>
        public static void RegisterMethod(string name, bool requiresLease, Func<JObject, RequestContext, Task<object>> handler, bool offMainThread = false, bool startsLate = false)
        {
            if (string.IsNullOrEmpty(name) || handler == null) return;
            _methods[name] = new MethodReg
            {
                Name = name,
                RequiresLease = requiresLease,
                OffMainThread = offMainThread,
                StartsLate = startsLate,
                Handler = handler,
            };
        }

        public static bool IsRegistered(string name) => name != null && _methods.ContainsKey(name);

        /// <summary>Entry point for req frames. Transport thread; no Unity API on this path.</summary>
        internal static void Dispatch(Envelope env, ClientSession session)
        {
            if (string.IsNullOrEmpty(env.Id))
            {
                session.Send(Frames.ResError(Frames.NewId(),
                    ErrorObj.Make(ErrorCodes.ProtocolError, "req frame without id")));
                return;
            }
            // L-18 (audit): a malformed field (non-string `method` etc.) used
            // to throw on the transport thread and tear the whole session
            // down - one bad request could kill a connection. Malformed input
            // is the request's problem, not the session's.
            try
            {
                DispatchCore(env, session);
            }
            catch (Exception ex)
            {
                try
                {
                    session.Send(Frames.ResError(env.Id,
                        ErrorObj.Make(ErrorCodes.InvalidParams,
                            "malformed request: " + ex.Message)));
                }
                catch
                {
                }
            }
        }

        private static void DispatchCore(Envelope env, ClientSession session)
        {
            if (McpEditorInfo.Stopped)
            {
                session.Send(Frames.ResError(env.Id, ErrorObj.Make(ErrorCodes.Cancelled, McpEditorInfo.DisabledMessage)));
                return;
            }
            JObject payload = env.Payload ?? new JObject();
            string method = payload["method"] != null ? payload["method"].Value<string>() : null;
            if (string.IsNullOrEmpty(method))
            {
                session.Send(Frames.ResError(env.Id,
                    ErrorObj.Make(ErrorCodes.InvalidParams, "req.method missing")));
                return;
            }

            JObject prm = payload["params"] as JObject ?? new JObject();

            // Status-window display only; sys.* chatter and the logs.get every
            // server sends when it connects would drown real work.
            if (!method.StartsWith("sys.", StringComparison.Ordinal) && method != "logs.get")
            {
                LastRequestMethod = method;
                LastRequestAtUtc = DateTime.UtcNow;
            }

            // Fast path: sys.status is answered on the transport thread from the
            // pump snapshot so it works during compile / modal (PROTOCOL.md).
            if (method == "sys.status")
            {
                session.Send(Frames.Res(env.Id, BuildStatusObject()));
                return;
            }

            // F-8 (2.6.4): sys.modal is the server's blocked-editor probe. It
            // must ALSO answer on the transport thread - the sys.status fast
            // path above returns before the watchdog, so a probe routed
            // through it never saw BUSY_MODAL and the F-5 enrichment never
            // fired in the field. Detection only: pressing buttons stays a
            // human decision (ModalProbe is pure user32, bg-thread safe).
            if (method == "sys.modal")
            {
                List<ModalProbe.ModalInfo> probed = ModalProbe.Describe();
                session.Send(Frames.Res(env.Id, new
                {
                    pid = McpEditorInfo.Pid,
                    lastTickAgoMs = MainThreadPump.LastTickAgoMs,
                    modal = probed != null ? probed[0] : null,
                    modalCount = probed != null ? probed.Count : 0,
                    // `modal` is the first one for compatibility; stacked
                    // dialogs (a confirm on top of a progress bar) used to be
                    // reported only as a count, which named the wrong one.
                    modals = probed,
                }));
                return;
            }

            MethodReg reg;
            if (!_methods.TryGetValue(method, out reg))
            {
                session.Send(Frames.ResError(env.Id,
                    ErrorObj.Make(ErrorCodes.MethodNotFound, "unknown method '" + method + "'")));
                return;
            }

            if (reg.OffMainThread)
            {
                AnswerHere(reg, env.Id, session, prm);
                return;
            }

            if (session.InFlightCount >= Protocol.MaxInFlight)
            {
                session.Send(Frames.ResError(env.Id,
                    ErrorObj.Make(ErrorCodes.ProtocolError,
                        "in-flight cap " + Protocol.MaxInFlight + " exceeded")));
                return;
            }

            // Watchdog fast-fail: if the pump has not ticked for >3 s the main
            // thread is stuck (modal dialog, import, ...). Do not queue: the
            // server asks again by itself while Unity is only busy.
            if (IsMainThreadSilent)
            {
                session.Send(Frames.ResError(env.Id, BusyError()));
                return;
            }

            int timeoutMs = DefaultTimeoutMs;
            JToken tmo = payload["timeoutMs"];
            if (tmo != null && tmo.Type != JTokenType.Null)
            {
                try { timeoutMs = tmo.Value<int>(); }
                catch { timeoutMs = DefaultTimeoutMs; }
            }
            if (timeoutMs <= 0) timeoutMs = DefaultTimeoutMs;
            if (timeoutMs > MaxTimeoutMs) timeoutMs = MaxTimeoutMs;

            InFlight inf = new InFlight
            {
                Key = session.InstanceId + ":" + env.Id,
                ReqId = env.Id,
                SessionId = session.SessionId,
                Session = session,
                Method = method,
                RequiresLease = reg.RequiresLease,
                Cts = new CancellationTokenSource(),
            };

            if (!_inflight.TryAdd(inf.Key, inf))
            {
                try { inf.Cts.Dispose(); } catch { }
                session.Send(Frames.ResError(env.Id,
                    ErrorObj.Make(ErrorCodes.ProtocolError, "duplicate req id '" + env.Id + "'")));
                return;
            }
            session.IncrementInFlight();

            // A reader can finish decoding after CloseCore scanned the in-flight requests.
            // Check after registration so either this check or that scan sees the close.
            if (session.IsClosed)
            {
                ResolveThenCancel(inf, ErrorObj.Make(ErrorCodes.Cancelled, "Connection closed."));
                return;
            }

            // Register before CancelAfter so an instantly-elapsed deadline still fires.
            try
            {
                inf.Cts.Token.Register(() => OnTokenFired(inf));
                inf.Cts.CancelAfter(timeoutMs);
            }
            catch (ObjectDisposedException) when (Volatile.Read(ref inf.Resolved) != 0) { return; }

            MainThreadPump.Post(() => RunOnMain(reg, inf, prm));
        }

        private static void AnswerHere(MethodReg reg, string reqId, ClientSession session, JObject prm)
        {
            RequestContext ctx = new RequestContext(session.SessionId, reqId, CancellationToken.None, null);
            try
            {
                session.Send(Frames.Res(reqId, reg.Handler(prm, ctx).GetAwaiter().GetResult()));
            }
            catch (McpHandlerException ex)
            {
                session.Send(Frames.ResError(reqId, ex.Error));
            }
        }

        /// <summary>True while targetId is in flight for this connection. Transport thread.</summary>
        internal static bool IsInFlight(ClientSession session, string targetId)
        {
            return !string.IsNullOrEmpty(targetId) &&
                   _inflight.ContainsKey(session.InstanceId + ":" + targetId);
        }

        /// <summary>
        /// cancel frame support. Transport thread. The caller acks with
        /// res {found} BEFORE calling this, because Cancel() runs the token
        /// callback synchronously and the target's CANCELLED res would
        /// otherwise be enqueued ahead of the ack (spec: the target resolves
        /// after the ack, or completes normally if it raced).
        /// </summary>
        internal static bool Cancel(ClientSession session, string targetId)
        {
            if (string.IsNullOrEmpty(targetId)) return false;
            InFlight inf;
            if (!_inflight.TryGetValue(session.InstanceId + ":" + targetId, out inf)) return false;
            inf.CancelReason = ErrorCodes.Cancelled;
            SafeCancel(inf);
            return true;
        }

        /// <summary>
        /// Domain-reload ritual: resolve every in-flight (non-job; P1 has no jobs) req.
        /// detail.started=false marks the ones that changed nothing yet, so that
        /// the server can send them again after the reload.
        /// </summary>
        public static void FailAllInFlight(string code, bool retryable, string message)
        {
            // In the order in which they came: the server sends them again in the order of the answers. And all
            // are answered before the first is cancelled, because the end of one import lets the next one begin.
            InFlight[] open = _inflight.Values.OrderBy(i => i.Order).ToArray();
            foreach (InFlight inf in open)
            {
                inf.CancelReason = code;
                ErrorObj error = ErrorObj.Make(code, message, retryable);
                if (inf.CloseUnstarted()) error.Detail = new { started = false };
                Resolve(inf, false, null, error, false);
            }
            foreach (InFlight inf in open) CancelAnswered(inf);
        }

        /// <summary>Lease takeover: resolve the old holder's in-flight mutating reqs with LEASE_LOST.</summary>
        public static void FailInFlightMutating(string sessionId, ErrorObj error)
        {
            if (string.IsNullOrEmpty(sessionId) || error == null) return;
            foreach (InFlight inf in _inflight.Values)
            {
                if (!inf.RequiresLease) continue;
                if (!string.Equals(inf.SessionId, sessionId, StringComparison.Ordinal)) continue;
                inf.CancelReason = error.Code;
                ResolveThenCancel(inf, error);
            }
        }

        /// <summary>Drop in-flight bookkeeping for a dead connection (its send queue is gone anyway).</summary>
        internal static void OnSessionClosed(ClientSession session)
        {
            foreach (InFlight inf in _inflight.Values)
            {
                if (!ReferenceEquals(inf.Session, session)) continue;
                inf.CancelReason = ErrorCodes.Cancelled;
                ResolveThenCancel(inf, ErrorObj.Make(ErrorCodes.Cancelled, "connection closed"));
            }
        }

        /// <summary>sys.status body. Reads only pump/lease snapshots; safe on transport threads.</summary>
        public static object BuildStatusObject()
        {
            MainThreadPump.Snapshot snap = MainThreadPump.Current;
            return new
            {
                compiling = snap != null && snap.Compiling,
                scriptsFailed = snap != null && snap.ScriptsFailed,
                playMode = snap != null ? snap.PlayMode : "edit",
                lastTickAgoMs = MainThreadPump.LastTickAgoMs,
                jobs = JobManager.SummaryObject(),
                lease = LeaseManager.StatusObject(),
            };
        }

        // ---- internals ------------------------------------------------------

        private static bool IsMainThreadSilent => MainThreadPump.LastTickAgoMs > BusyModalThresholdMs;

        /// <summary>
        /// The main thread is silent and nothing of the request ran. Names the
        /// blocker when there is one: a native dialog looks identical to a long
        /// import from the outside, and that ambiguity once cost a three-hour
        /// wait. Any thread (user32 only, no Unity API).
        /// </summary>
        private static ErrorObj BusyError()
        {
            long silentMs = MainThreadPump.LastTickAgoMs;
            List<ModalProbe.ModalInfo> modals = ModalProbe.Describe();
            string cause = modals != null
                ? DialogLines(modals)
                : McpEditorInfo.IsBatchMode
                ? "\n  Unity runs in batch mode here: it answers again when the import, compile or -executeMethod call it is working on is over."
                : "\n  No dialog was found. Unity is most likely busy (import, compile, script reload, build, a long command) and answers again when that is over.";
            ErrorObj busy = ErrorObj.Make(ErrorCodes.BusyModal,
                "editor main thread unresponsive for " + silentMs + " ms; nothing of this request ran" + cause,
                retryable: true);
            busy.Detail = new
            {
                started = false,
                pid = McpEditorInfo.Pid,
                projectPath = McpEditorInfo.ProjectPath,
                projectName = McpEditorInfo.ProjectName,
                batchMode = McpEditorInfo.IsBatchMode,
                lastTickAgoMs = silentMs,
                modal = modals != null ? modals[0] : null,
                modalCount = modals != null ? modals.Count : 0,
            };
            return busy;
        }

        private static string DialogLines(List<ModalProbe.ModalInfo> modals)
        {
            ModalProbe.ModalInfo m = modals[0];
            // F-2: a progress dialog clears itself - telling an agent "a human
            // must dismiss this" made it press Cancel and abort live imports.
            // Route the advice by kind.
            string advice = m.kind == "progress"
                ? "\n  This is a progress dialog; it clears itself. Do NOT press Cancel - that aborts the operation. Retry after it finishes."
                : m.kind == "human-only"
                ? "\n  Ask the user to answer this dialog in Unity. Do not use native_dialog, even if an older server allows it."
                : "\n  A human must dismiss this dialog in the editor UI; retrying alone will not clear it.";
            return "\n  modal: \"" + m.title + "\"  buttons: [" +
                string.Join(", ", m.buttons.ToArray()) + "]  kind: " + m.kind +
                (modals.Count > 1 ? "  (+" + (modals.Count - 1) + " more)" : "") +
                advice;
        }

        /// <summary>
        /// The time is up. Says whether anything of the request ran: a client may
        /// send it again only when nothing did.
        /// </summary>
        private static ErrorObj DeadlineError(InFlight inf)
        {
            string text = "deadline exceeded on '" + inf.Method + "'";
            if (inf.CloseUnstarted())
            {
                if (IsMainThreadSilent) return BusyError();
                MainThreadPump.Snapshot snap = MainThreadPump.Current;
                ErrorObj unstarted = ErrorObj.Make(ErrorCodes.Timeout,
                    text + " before any of it ran" +
                    (snap != null && snap.Compiling ? ": Unity was still compiling scripts" : ""),
                    retryable: true);
                unstarted.Detail = new { started = false };
                return unstarted;
            }
            // A command can be what opened the dialog that it now waits for.
            List<ModalProbe.ModalInfo> modals = IsMainThreadSilent ? ModalProbe.Describe() : null;
            ErrorObj late = ErrorObj.Make(ErrorCodes.Timeout, modals != null ? text + DialogLines(modals) : text);
            if (modals != null) late.Detail = new { modal = modals[0], modalCount = modals.Count };
            return late;
        }

        private static void SafeCancel(InFlight inf)
        {
            try { inf.Cts.Cancel(); }
            catch (ObjectDisposedException) { }
            catch (AggregateException) { }
        }

        /// <summary>
        /// Answer with this exact error, THEN signal the handler's token, THEN
        /// dispose. Resolve() used to dispose the source first, so the later
        /// Cancel() threw ObjectDisposedException (swallowed) and never reached
        /// the handler: an eval told CANCELLED / LEASE_LOST still compiled and
        /// ran its code after the lease moved or the operator stopped the
        /// bridge. OnTokenFired's own Resolve is a no-op here (already resolved).
        /// </summary>
        private static void ResolveThenCancel(InFlight inf, ErrorObj error)
        {
            Resolve(inf, false, null, error, false);
            CancelAnswered(inf);
        }

        private static void CancelAnswered(InFlight inf)
        {
            SafeCancel(inf);
            try { inf.Cts.Dispose(); } catch { }
        }

        /// <summary>Deadline / cancel callback. May run on a timer or transport thread; no Unity API.</summary>
        private static void OnTokenFired(InFlight inf)
        {
            string reason = inf.CancelReason;
            ErrorObj err;
            if (reason == ErrorCodes.Cancelled)
                err = ErrorObj.Make(ErrorCodes.Cancelled, "cancelled by client");
            else if (reason == ErrorCodes.LeaseLost)
                err = ErrorObj.Make(ErrorCodes.LeaseLost, "write lease lost");
            else if (reason == ErrorCodes.DomainReload)
                err = ErrorObj.Make(ErrorCodes.DomainReload, "editor domain reload in progress", retryable: true);
            else
                err = DeadlineError(inf);
            Resolve(inf, false, null, err);
        }

        private static async Task RunOnMain(MethodReg reg, InFlight inf, JObject prm)
        {
            // Main thread from here; awaits resume on the main thread.
            if (Volatile.Read(ref inf.Resolved) != 0) return;
            if (inf.Session.IsClosed)
            {
                ResolveThenCancel(inf, ErrorObj.Make(ErrorCodes.Cancelled, "Connection closed."));
                return;
            }
            try
            {
                if (inf.Cts.IsCancellationRequested)
                {
                    OnTokenFired(inf);
                    return;
                }

                // Late writers check the file where they actually start, after their wait.
                McpEditorInfo.ThrowIfDisabled(checkMarker: reg.RequiresLease && !reg.StartsLate);
                if (reg.RequiresLease && !LeaseManager.EnsureHeldForWrite(inf.SessionId))
                {
                    Resolve(inf, false, null, ErrorObj.Make(ErrorCodes.LeaseHeld,
                        "write lease held by '" + (LeaseManager.CurrentHolder() ?? "?") + "'"));
                    return;
                }

                RequestContext ctx = new RequestContext(
                    inf.SessionId, inf.ReqId, inf.Cts.Token,
                    (pct, message, phase) => EmitProgress(inf, pct, message, phase),
                    inf.MarkStarted);
                if (!reg.StartsLate) inf.MarkStarted();

                object result;
                if (reg.RequiresLease) DelayedCalls.Begin();
                try { result = await reg.Handler(prm, ctx); }
                finally { if (reg.RequiresLease) DelayedCalls.End(); }
                Resolve(inf, true, result, null);
            }
            catch (OperationCanceledException)
            {
                if (inf.Cts.IsCancellationRequested)
                {
                    OnTokenFired(inf); // maps to TIMEOUT / CANCELLED / LEASE_LOST / DOMAIN_RELOAD
                }
                else
                {
                    Resolve(inf, false, null,
                        ErrorObj.Make(ErrorCodes.HandlerException, "handler cancelled itself"));
                }
            }
            catch (McpHandlerException mex)
            {
                Resolve(inf, false, null, mex.Error);
            }
            catch (Exception ex)
            {
                ErrorObj err = ErrorObj.Make(ErrorCodes.HandlerException, ex.Message);
                err.UnityStack = FirstStackLine(ex);
                Resolve(inf, false, null, err);
            }
        }

        private static void EmitProgress(InFlight inf, double? pct, string message, string phase)
        {
            if (Volatile.Read(ref inf.Resolved) != 0) return;
            int seq = Interlocked.Increment(ref inf.ProgressSeq);
            inf.Session.Send(Frames.Progress(inf.ReqId, pct, message, phase, seq));
        }

        /// <summary>Single resolution point; exactly one res per req id. Safe from any thread.</summary>
        private static void Resolve(InFlight inf, bool ok, object result, ErrorObj error, bool disposeCts = true)
        {
            if (Interlocked.Exchange(ref inf.Resolved, 1) != 0) return;
            InFlight removed;
            _inflight.TryRemove(inf.Key, out removed);
            inf.Session.DecrementInFlight();
            try
            {
                inf.Session.Send(ok ? Frames.Res(inf.ReqId, result) : Frames.ResError(inf.ReqId, error));
            }
            catch { }
            if (disposeCts)
            {
                try { inf.Cts.Dispose(); } catch { }
            }
        }

        private static string FirstStackLine(Exception ex)
        {
            string st = ex.StackTrace;
            if (string.IsNullOrEmpty(st)) return null;
            int nl = st.IndexOf('\n');
            string line = nl >= 0 ? st.Substring(0, nl) : st;
            return line.Trim();
        }
    }
}
