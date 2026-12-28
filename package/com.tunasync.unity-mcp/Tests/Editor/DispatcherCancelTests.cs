using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace TunaSync.UnityMCP.Editor.Tests
{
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
}
