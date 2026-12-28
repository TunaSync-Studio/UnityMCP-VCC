using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace TunaSync.UnityMCP.Editor.Tests
{
    // Up to 2.6.10 every waiting snippet blocked a pool thread, and the running
    // one needed the pool: 40 at once stood still for 20 seconds.
    public sealed class EvalCompileQueueTests
    {
        private const int WaitMs = 5000;

        [Test]
        public void WaitingOnesLeaveTheThreadPoolFree()
        {
            EvalCompileQueue queue = new EvalCompileQueue();
            int count = Environment.ProcessorCount + 24;
            Task<bool>[] all = Enumerable.Range(0, count)
                .Select(_ => queue.Run(PoolAnswers, CancellationToken.None))
                .ToArray();

            Assert.IsTrue(Task.WaitAll(all, WaitMs * 2), "not all of them came to an end");
            Assert.IsTrue(all.All(t => t.Result), "the thread pool did not answer while others waited");
        }

        [Test]
        public void OneAtATimeInTheOrderTheyCameIn()
        {
            EvalCompileQueue queue = new EvalCompileQueue();
            List<int> order = new List<int>();
            int running = 0;
            bool overlap = false;
            Task<int>[] all = Enumerable.Range(0, 20).Select(i => queue.Run(() =>
            {
                if (Interlocked.Increment(ref running) != 1) overlap = true;
                Thread.Sleep(5);
                order.Add(i);
                Interlocked.Decrement(ref running);
                return i;
            }, CancellationToken.None)).ToArray();

            Assert.IsTrue(Task.WaitAll(all, WaitMs));
            Assert.IsFalse(overlap);
            CollectionAssert.AreEqual(Enumerable.Range(0, 20), order);
        }

        [Test]
        public void ACancelledOneLeavesTheQueueAtOnce()
        {
            EvalCompileQueue queue = new EvalCompileQueue();
            using (ManualResetEventSlim release = new ManualResetEventSlim())
            using (CancellationTokenSource cancel = new CancellationTokenSource())
            {
                Task<bool> first = queue.Run(() => release.Wait(WaitMs), CancellationToken.None);
                bool ran = false;
                Task<bool> second = queue.Run(() => ran = true, cancel.Token);
                Task<bool> third = queue.Run(() => true, CancellationToken.None);

                cancel.Cancel();
                Assert.IsTrue(Ended(second), "still waiting for the first one");
                Assert.IsTrue(second.IsCanceled);
                Assert.IsFalse(third.IsCompleted);

                release.Set();
                Assert.IsTrue(Ended(third));
                Assert.IsTrue(first.Result && third.Result);
                Assert.IsFalse(ran);
            }
        }

        [Test]
        public void AFailureDoesNotKeepTheTurn()
        {
            EvalCompileQueue queue = new EvalCompileQueue();
            Task<int> bad = queue.Run<int>(() => throw new InvalidOperationException("no"), CancellationToken.None);
            Task<int> good = queue.Run(() => 7, CancellationToken.None);

            Assert.IsTrue(Ended(good));
            Assert.AreEqual(7, good.Result);
            Assert.IsInstanceOf<InvalidOperationException>(bad.Exception.InnerException);
        }

        /// <summary>What reading the output of csc took: a free thread of the pool.</summary>
        private static bool PoolAnswers()
        {
            using (ManualResetEventSlim answered = new ManualResetEventSlim())
            {
                ThreadPool.QueueUserWorkItem(_ => answered.Set());
                return answered.Wait(WaitMs);
            }
        }

        private static bool Ended(Task task)
        {
            return ((IAsyncResult)task).AsyncWaitHandle.WaitOne(WaitMs);
        }
    }
}
