using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace TunaSync.UnityMCP.Editor.Tests
{
    public sealed class ClosedSessionTests
    {
        [Test]
        public void ARequestDecodedAfterShutdownNeverReachesThePump()
        {
            const string method = "test.closedSession.write";
            Dispatcher.RegisterMethod(method, true, (p, ctx) => Task.FromResult<object>(null));
            ClientSession session = new ClientSession(new TcpClient(), new TcpHost());
            session.Close("shutdown");
            Dispatcher.Dispatch(new Envelope
            {
                Id = "late", Type = FrameType.Req, Payload = new JObject { ["method"] = method },
            }, session);
            Assert.AreEqual(0, session.InFlightCount);
            Assert.IsFalse(Dispatcher.IsInFlight(session, "late"));
        }
    }

    public sealed class WriteStartTests
    {
        [Test]
        public void ASixSecondCompileCanOutlastAFiveSecondLease()
        {
            // Same holder and TTL: the refresh needs no SessionState or editor.
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            FieldInfo holder = typeof(LeaseManager).GetField("_holder", flags);
            FieldInfo expires = typeof(LeaseManager).GetField("_expiresUtcTicks", flags);
            FieldInfo ttl = typeof(LeaseManager).GetField("_holderTtlTicks", flags);
            var session = new ClientSession(new TcpClient(), new TcpHost());
            Dispatcher.InFlight Write() => new Dispatcher.InFlight
            {
                Session = session, SessionId = session.SessionId, RequiresLease = true,
            };
            lock (typeof(LeaseManager).GetField("_gate", flags).GetValue(null))
            {
                object prior = holder.GetValue(null), until = expires.GetValue(null), duration = ttl.GetValue(null);
                try
                {
                    holder.SetValue(null, session.SessionId);
                    ttl.SetValue(null, TimeSpan.FromSeconds(5).Ticks);
                    expires.SetValue(null, DateTime.UtcNow.AddSeconds(-1).Ticks);
                    Assert.IsNull(LeaseManager.CurrentHolder());
                    Write().MarkStarted();
                    Assert.AreEqual(session.SessionId, LeaseManager.CurrentHolder());
                    Assert.AreEqual(5000, LeaseManager.CurrentTtlMs());

                    // Without a real host a test holder counts as connected.
                    if (TcpHost.Current == null)
                    {
                        holder.SetValue(null, "other");
                        var error = Assert.Throws<McpHandlerException>(() => Write().MarkStarted());
                        Assert.AreEqual(ErrorCodes.LeaseLost, error.Error.Code);
                        Assert.AreEqual("other", LeaseManager.CurrentHolder());
                    }
                }
                finally
                {
                    holder.SetValue(null, prior);
                    expires.SetValue(null, until);
                    ttl.SetValue(null, duration);
                    session.Close("test");
                }
            }
        }
    }

    // A request that has already been answered (closed connection, lease
    // takeover) must also reach its handler. Up to 2.6.10 the token source was
    // disposed before it was cancelled, so the signal was lost and an eval told
    // LEASE_LOST still compiled and ran its code.
    public sealed class DispatcherCancelTests
    {
        private const string ReadMethod = "test.dispatcherCancel.read";
        private const string WriteMethod = "test.dispatcherCancel.write";
        private const int MaxTicks = 200;

        private sealed class Probe
        {
            public bool Started;
            public bool Signalled;
        }

        // LeaseManager is a static singleton: keep a real client's lease intact.
        private string _priorHolder;
        private long _priorTtlMs;

        [SetUp]
        public void SaveRealLease()
        {
            MainThreadPump.Init(); // idempotent; the bridge may be off in this project
            _priorHolder = LeaseManager.CurrentHolder();
            _priorTtlMs = LeaseManager.CurrentTtlMs();
            if (_priorHolder != null) LeaseManager.Release(_priorHolder);
        }

        [TearDown]
        public void RestoreRealLease()
        {
            string holder = LeaseManager.CurrentHolder();
            if (holder != null) LeaseManager.Release(holder);
            if (_priorHolder != null) LeaseManager.TryAcquire(_priorHolder, _priorTtlMs);
        }

        [UnityTest]
        public IEnumerator ClosingTheConnectionSignalsItsRunningHandler()
        {
            Probe probe = Register(ReadMethod, false);
            ClientSession session = NewSession();
            yield return null; // fresh pump tick, so the busy watchdog stays quiet
            Dispatcher.Dispatch(Request("r1", ReadMethod), session);
            for (int i = 0; i < MaxTicks && !probe.Started; i++) yield return null;
            Assert.IsTrue(probe.Started, "handler never started");

            Dispatcher.OnSessionClosed(session);

            Assert.IsTrue(probe.Signalled, "the handler's token was never cancelled");
            Assert.AreEqual(0, session.InFlightCount);
        }

        [UnityTest]
        public IEnumerator LeaseTakeoverAnswersLeaseLostAndSignalsTheHandler()
        {
            Probe probe = Register(WriteMethod, true);
            ClientSession session = NewSession();
            yield return null;
            Dispatcher.Dispatch(Request("w1", WriteMethod), session);
            for (int i = 0; i < MaxTicks && !probe.Started; i++) yield return null;
            Assert.IsTrue(probe.Started, "handler never started");

            LeaseManager.Takeover("test-dispatcher-cancel-other");

            Assert.IsTrue(probe.Signalled, "the handler's token was never cancelled");
            List<Envelope> sent = Drain(session);
            Assert.AreEqual(1, sent.Count, "exactly one answer per request");
            Assert.AreEqual("w1", sent[0].Id);
            Assert.AreEqual(ErrorCodes.LeaseLost, (string)sent[0].Payload["error"]["code"]);
        }

        // The server sends a request again after a script reload only when the
        // plugin says that nothing of it ran.
        [UnityTest]
        public IEnumerator AReloadTellsWhichRequestsHadNotStarted()
        {
            const string lateMethod = "test.dispatcherCancel.late";
            Probe probe = Register(ReadMethod, false);
            Probe late = Register(lateMethod, false, startsLate: true);
            ClientSession session = NewSession();
            yield return null;
            Dispatcher.Dispatch(Request("running", ReadMethod), session);
            Dispatcher.Dispatch(Request("waiting", lateMethod), session);
            for (int i = 0; i < MaxTicks && !(probe.Started && late.Started); i++) yield return null;
            Assert.IsTrue(probe.Started && late.Started, "handlers never started");
            Dispatcher.Dispatch(Request("queued", ReadMethod), session); // the pump has not run it yet

            Dispatcher.FailAllInFlight(ErrorCodes.DomainReload, true, "test reload");

            Dictionary<string, JToken> errors = new Dictionary<string, JToken>();
            foreach (Envelope env in Drain(session)) errors[env.Id] = env.Payload["error"];
            Assert.AreEqual(3, errors.Count);
            foreach (JToken error in errors.Values)
                Assert.AreEqual(ErrorCodes.DomainReload, (string)error["code"]);
            Assert.IsNull(errors["running"].SelectToken("detail.started"), "it may have changed something");
            Assert.AreEqual(false, (bool?)errors["waiting"].SelectToken("detail.started"));
            Assert.AreEqual(false, (bool?)errors["queued"].SelectToken("detail.started"));
        }

        // The server asks again by itself after this answer, so it must be true.
        [UnityTest]
        public IEnumerator ASilentMainThreadRefusesAndSaysThatNothingRan()
        {
            Probe probe = Register(ReadMethod, false);
            ClientSession session = NewSession();
            yield return null;
            SilenceMainThread();
            Dispatcher.Dispatch(Request("busy", ReadMethod), session);

            JToken error = Drain(session)[0].Payload["error"];
            Assert.AreEqual(ErrorCodes.BusyModal, (string)error["code"]);
            Assert.AreEqual(true, (bool?)error["retryable"]);
            Assert.AreEqual(false, (bool?)error.SelectToken("detail.started"));
            Assert.IsNotNull(error.SelectToken("detail.modalCount"), "the server only waits when it knows this");
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsFalse(probe.Started);
        }

        [UnityTest]
        public IEnumerator JobStatusAnswersWhileTheMainThreadIsSilent()
        {
            EvalHandlers.RegisterAll();
            ClientSession session = NewSession();
            yield return null;
            SilenceMainThread();
            Dispatcher.Dispatch(Request("jobs", "job.status"), session);

            Assert.AreEqual(true, (bool?)Drain(session)[0].Payload["ok"]);
        }

        [UnityTest]
        public IEnumerator TakingThenReleasingAnExpiredLeaseLeavesTheEditToCheckAtStart()
        {
            const string method = "test.dispatcherCancel.expired";
            var gate = new TaskCompletionSource<bool>();
            bool waiting = false, ran = false, finished = false;
            Dispatcher.RegisterMethod(method, true, async (p, ctx) =>
            {
                waiting = true;
                await gate.Task;
                try
                {
                    ctx.MarkStarted();
                    ran = true;
                    return null;
                }
                finally { finished = true; }
            }, startsLate: true);
            ClientSession session = NewSession();
            yield return null;
            Dispatcher.Dispatch(Request("expires", method), session);
            for (int i = 0; i < MaxTicks && !waiting; i++) yield return null;
            Assert.IsTrue(waiting);
            typeof(LeaseManager).GetField("_expiresUtcTicks", BindingFlags.Static | BindingFlags.NonPublic)
                .SetValue(null, 0L);
            Assert.IsTrue(LeaseManager.TryAcquire("test-other-writer"));
            Assert.AreEqual(1, session.InFlightCount);
            Assert.IsTrue(LeaseManager.Release("test-other-writer"));
            gate.SetResult(true);
            for (int i = 0; i < MaxTicks && !finished; i++) yield return null;
            Assert.IsTrue(finished);
            Assert.IsTrue(ran);
            Assert.AreEqual(session.SessionId, LeaseManager.CurrentHolder());
            Assert.AreEqual(true, (bool?)Drain(session)[0].Payload["ok"]);
        }

        [UnityTest]
        public IEnumerator ADeadlineBeforeTheStartSaysThatNothingRanAndKeepsIt()
        {
            Probe probe = Register(ReadMethod, false);
            ClientSession session = NewSession();
            yield return null;
            Dispatcher.Dispatch(Request("late", ReadMethod, 30), session);
            Thread.Sleep(300); // the deadline passes before the next pump tick

            JToken error = Drain(session)[0].Payload["error"];
            Assert.AreEqual(ErrorCodes.Timeout, (string)error["code"]);
            Assert.AreEqual(true, (bool?)error["retryable"]);
            Assert.AreEqual(false, (bool?)error.SelectToken("detail.started"));
            for (int i = 0; i < 5; i++) yield return null;
            Assert.IsFalse(probe.Started, "it ran after the answer said that nothing did");
        }

        [UnityTest]
        public IEnumerator ADeadlineAfterTheStartIsNotRetryable()
        {
            Probe probe = Register(ReadMethod, false);
            ClientSession session = NewSession();
            yield return null;
            Dispatcher.Dispatch(Request("running", ReadMethod, 400), session);
            for (int i = 0; i < MaxTicks && !probe.Started; i++) yield return null;
            Assert.IsTrue(probe.Started, "handler never started");
            Thread.Sleep(600);

            JToken error = Drain(session)[0].Payload["error"];
            Assert.AreEqual(ErrorCodes.Timeout, (string)error["code"]);
            Assert.AreEqual(false, (bool?)error["retryable"]);
            Assert.IsNull(error.SelectToken("detail.started"), "it may have changed something");
        }

        // An eval that waited for the compiler must not run its code after the
        // client was told that nothing of it ran.
        [UnityTest]
        public IEnumerator AfterThatAnswerALateStartIsRefused()
        {
            const string method = "test.dispatcherCancel.gate";
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            bool entered = false, ran = false, refused = false;
            Dispatcher.RegisterMethod(method, false, async (p, ctx) =>
            {
                entered = true;
                await gate.Task;
                try { ctx.MarkStarted(); }
                catch (OperationCanceledException) { refused = true; throw; }
                ran = true;
                return null;
            }, startsLate: true);
            ClientSession session = NewSession();
            yield return null;
            Dispatcher.Dispatch(Request("gate", method, 400), session);
            for (int i = 0; i < MaxTicks && !entered; i++) yield return null;
            Assert.IsTrue(entered, "handler never started");
            Thread.Sleep(600);

            Assert.AreEqual(false, (bool?)Drain(session)[0].Payload["error"].SelectToken("detail.started"));
            gate.SetResult(true);
            for (int i = 0; i < MaxTicks && !(refused || ran); i++) yield return null;
            Assert.IsTrue(refused);
            Assert.IsFalse(ran);
        }

        /// <summary>Requests that take turns, as imports do. The server sends again what waited, in the order of the answers.</summary>
        [UnityTest]
        public IEnumerator AReloadHandsBackWhatWaitedInItsOwnOrderAndNothingMoreBegins()
        {
            const string method = "test.dispatcherCancel.queue";
            Task last = Task.CompletedTask;
            int begun = 0;
            Dispatcher.RegisterMethod(method, false, async (p, ctx) =>
            {
                Task before = last;
                var ended = new TaskCompletionSource<bool>();
                last = ended.Task;
                await before;
                try
                {
                    ctx.MarkStarted();
                    begun++;
                    await Task.Delay(Timeout.Infinite, ctx.Token);
                    return null;
                }
                finally { ended.SetResult(true); }
            }, startsLate: true);
            ClientSession session = NewSession();
            yield return null;
            string[] ids = Enumerable.Range(0, 12).Select(i => "q" + i).ToArray();
            foreach (string id in ids) Dispatcher.Dispatch(Request(id, method), session);
            for (int i = 0; i < MaxTicks && begun == 0; i++) yield return null;
            for (int i = 0; i < 3; i++) yield return null;

            Dispatcher.FailAllInFlight(ErrorCodes.DomainReload, true, "reload");

            List<Envelope> sent = Drain(session);
            CollectionAssert.AreEqual(ids, sent.Select(e => e.Id));
            CollectionAssert.AreEqual(ids.Skip(1), sent
                .Where(e => (bool?)e.Payload.SelectToken("error.detail.started") == false).Select(e => e.Id));
            for (int i = 0; i < 5; i++) yield return null;
            Assert.AreEqual(1, begun, "one of those that waited began after all");
        }

        [Test]
        public void AJobRenewsItsLeaseWhenTheCodeBegins()
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            Assert.IsTrue(LeaseManager.TryAcquire("test-owner", 5000));
            typeof(LeaseManager).GetField("_expiresUtcTicks", flags).SetValue(null, DateTime.UtcNow.AddSeconds(-1).Ticks);
            Assert.IsNull(LeaseManager.CurrentHolder());
            EvalJobExecutor.Begins("test-owner", true);
            Assert.AreEqual("test-owner", LeaseManager.CurrentHolder());
            Assert.AreEqual(5000, LeaseManager.CurrentTtlMs());
            LeaseManager.Release("test-owner");
            EvalJobExecutor.Begins("test-owner", true);
            Assert.IsNull(LeaseManager.CurrentHolder(), "given back on purpose");
            LeaseManager.Takeover("test-other");
            EvalJobExecutor.Begins("test-owner", true);
            Assert.AreEqual("test-other", LeaseManager.CurrentHolder());
        }

        /// <summary>As if the last pump tick had been a minute ago; the next one ends it.</summary>
        private static void SilenceMainThread()
        {
            FieldInfo field = typeof(MainThreadPump).GetField(
                "_snapshot", BindingFlags.Static | BindingFlags.NonPublic);
            field.SetValue(null, new MainThreadPump.Snapshot(
                DateTime.UtcNow.AddMinutes(-1).Ticks, false, "edit"));
        }

        private static Probe Register(string method, bool requiresLease, bool startsLate = false)
        {
            Probe probe = new Probe();
            Dispatcher.RegisterMethod(method, requiresLease, async (p, ctx) =>
            {
                ctx.Token.Register(() => probe.Signalled = true);
                probe.Started = true;
                await Task.Delay(Timeout.Infinite, ctx.Token);
                return null;
            }, startsLate: startsLate);
            return probe;
        }

        private static ClientSession NewSession() => new ClientSession(new TcpClient(), null);

        private static Envelope Request(string id, string method, int timeoutMs = 30000)
        {
            return new Envelope
            {
                Id = id,
                Type = FrameType.Req,
                Payload = new JObject { ["method"] = method, ["timeoutMs"] = timeoutMs },
            };
        }

        // Never started, so nothing drains the queue but this test.
        private static List<Envelope> Drain(ClientSession session)
        {
            FieldInfo field = typeof(ClientSession).GetField(
                "_sendQueue", BindingFlags.Instance | BindingFlags.NonPublic);
            BlockingCollection<Envelope> queue = (BlockingCollection<Envelope>)field.GetValue(session);
            List<Envelope> sent = new List<Envelope>();
            Envelope env;
            while (queue.TryTake(out env)) sent.Add(env);
            return sent;
        }
    }

    public sealed class DisabledMarkerTests
    {
        private static readonly PropertyInfo Marker = typeof(McpEditorInfo).GetProperty("DisabledMarkerPath");
        private string _priorPath;
        private bool _priorStop;
        private string _dir;

        [SetUp]
        public void UseTestMarker()
        {
            _priorPath = McpEditorInfo.DisabledMarkerPath;
            _priorStop = McpEditorInfo.Stopped;
            _dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).FullName;
            Marker.SetValue(null, Path.Combine(_dir, "UnityMCP.disabled"));
            McpEditorInfo.Stopped = false;
        }

        [TearDown]
        public void RestoreMarker()
        {
            Marker.SetValue(null, _priorPath);
            McpEditorInfo.Stopped = _priorStop;
            Directory.Delete(_dir, true);
        }

        [Test]
        public void StatusReadsTheCachedStopBetweenTicks()
        {
            double next = 0;
            Assert.IsFalse(McpEditorInfo.PollDisabledMarker(10, ref next));
            File.WriteAllText(McpEditorInfo.DisabledMarkerPath, "");
            Assert.IsFalse(McpEditorInfo.PollDisabledMarker(10.99, ref next));
            Assert.AreEqual(true, (bool?)Status()["ok"]);
            Assert.IsTrue(McpEditorInfo.PollDisabledMarker(11, ref next));
            Assert.AreEqual(ErrorCodes.Cancelled, (string)Status().SelectToken("error.code"));
        }

        [Test]
        public void AWriteChecksTheFileEvenBetweenTicks()
        {
            double next = 0;
            Assert.IsFalse(McpEditorInfo.PollDisabledMarker(10, ref next));
            File.WriteAllText(McpEditorInfo.DisabledMarkerPath, "");
            McpEditorInfo.ThrowIfDisabled(checkMarker: false);
            var error = Assert.Throws<McpHandlerException>(() => McpEditorInfo.ThrowIfDisabled());
            Assert.AreEqual(ErrorCodes.Cancelled, error.Error.Code);
            Assert.IsTrue(McpEditorInfo.PollDisabledMarker(10.1, ref next));
        }

        [Test]
        public void NoPictureIsSavedOnceTheMarkerIsThere()
        {
            string file = Path.Combine(_dir, "Pictures", "a.png");
            File.WriteAllText(McpEditorInfo.DisabledMarkerPath, "");
            var error = Assert.Throws<McpHandlerException>(() => CaptureHandlers.SavePng(file, new byte[9], false, _dir));
            Assert.AreEqual(ErrorCodes.Cancelled, error.Error.Code);
            Assert.IsFalse(Directory.Exists(Path.GetDirectoryName(file)));
        }

        [Test]
        public void AConnectionAcceptedDuringStopCannotActOrJoinAfterRestart()
        {
            var host = new TcpHost();
            var late = new ClientSession(new TcpClient(), host);
            try
            {
                McpEditorInfo.Stopped = true; // even when there is no marker
                Assert.IsFalse(host.TryRegister(late));
                Assert.AreEqual(ErrorCodes.Cancelled, (string)Status().SelectToken("error.code"));
                Assert.Throws<McpHandlerException>(() => McpEditorInfo.ThrowIfDisabled());
                host.StopWithBye("shutdown", null, 0);
                McpEditorInfo.Stopped = false;
                Assert.IsFalse(host.TryRegister(late), "the old listener is gone");
            }
            finally { late.Close("test"); }
        }

        [UnityTest]
        public IEnumerator AnImportChecksAgainWhenItsTurnComes()
        {
            string file = Path.Combine(_dir, "queued.unitypackage");
            File.WriteAllText(file, "");
            FieldInfo queue = typeof(AssetHandlers).GetField("_lastImport", BindingFlags.Static | BindingFlags.NonPublic);
            Task prior = (Task)queue.GetValue(null);
            if (!prior.IsCompleted) Assert.Ignore("An import is running.");
            var before = new TaskCompletionSource<bool>();
            queue.SetValue(null, before.Task);
            try
            {
                var ctx = new RequestContext("test", "queued", CancellationToken.None, null,
                    () => Assert.Fail("the import must not start"));
                Task<object> import = AssetHandlers.ImportPackage(new JObject { ["path"] = file }, ctx);
                Assert.IsFalse(import.IsCompleted);
                File.WriteAllText(McpEditorInfo.DisabledMarkerPath, "");
                before.SetResult(true);
                while (!import.IsCompleted) yield return null;
                var ex = import.Exception?.InnerException as McpHandlerException;
                Assert.AreEqual(ErrorCodes.Cancelled, ex?.Error.Code, "the marker must block the import");
                Assert.IsTrue(((Task)queue.GetValue(null)).IsCompleted, "the next import can take its turn");
            }
            finally { queue.SetValue(null, prior); }
        }

        private static JObject Status()
        {
            ClientSession session = new ClientSession(new TcpClient(), new TcpHost());
            try
            {
                Dispatcher.Dispatch(new Envelope
                {
                    Id = "marker", Type = FrameType.Req, Payload = new JObject { ["method"] = "sys.status" },
                }, session);
                var queue = (BlockingCollection<Envelope>)typeof(ClientSession)
                    .GetField("_sendQueue", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(session);
                Assert.IsTrue(queue.TryTake(out Envelope answer));
                return answer.Payload;
            }
            finally { session.Close("shutdown"); }
        }
    }
}
