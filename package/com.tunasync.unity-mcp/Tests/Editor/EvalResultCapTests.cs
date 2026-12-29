using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor.Tests
{
    public sealed class EvalResultCapTests
    {
        private sealed class Awkward
        {
            public int Fine => 7;
            public int Throws => throw new InvalidOperationException("no");
        }

        private sealed class Node
        {
            public Node Next;
            public int Tail = 1;
        }

        private static IEnumerable Endless()
        {
            while (true) yield return 1;
        }

        // The cap used to be swallowed by the serializer's error handler, so an
        // oversized result came back whole or cut mid-token, without truncated.
        [Test]
        public void OversizedResultIsCutAndMarked()
        {
            EvalResult result = EvalResult.Of(new { items = Enumerable.Repeat("0123456789", 500).ToArray() }, 1000);
            Assert.IsTrue(result.Truncated);
            Assert.LessOrEqual(result.Json.Length, 1000);
            Assert.IsTrue((bool)result.ToToken()["truncated"]);
            Assert.IsTrue(EvalResult.Of(Endless(), 1000).Truncated);
        }

        [Test]
        public void PreviewOfAnOversizedResultIsShort()
        {
            JToken token = EvalResult.Of(Endless()).ToToken();
            Assert.AreEqual(EvalResult.PreviewChars, ((string)token["preview"]).Length);
        }

        [Test]
        public void SmallResultIsReturnedWhole()
        {
            EvalResult result = EvalResult.Of(new { answer = 42 }, 1000);
            Assert.IsFalse(result.Truncated);
            Assert.AreEqual("{\"answer\":42}", result.Json);
            Assert.IsNull(result.Errors);
            Assert.AreEqual("null", EvalResult.Of(null).Json);
        }

        [Test]
        public void ThrowingPropertyIsNamedNotFatal()
        {
            EvalResult result = EvalResult.Of(new { part = new[] { new Awkward() } });
            Assert.AreEqual("{\"part\":[{\"fine\":7}]}", result.Json);
            CollectionAssert.AreEqual(new[] { "part[0].throws: InvalidOperationException: no" }, result.Errors);
        }

        [Test]
        public void QueryThatFailsMidwayIsNoSuccess()
        {
            IEnumerable<int> lengths = new[] { "a", null, "c" }.Select(s => s.Length);
            Assert.Throws<NullReferenceException>(() => EvalResult.Of(lengths));

            EvalResult inside = EvalResult.Of(new { lengths, after = 1 });
            Assert.AreEqual("{\"lengths\":[1],\"after\":1}", inside.Json);
            StringAssert.StartsWith("lengths: NullReferenceException: ", inside.Errors.Single());
        }

        [Test]
        public void ColourDoesNotContainAnotherColour()
        {
            JObject json = JObject.Parse(EvalResult.Of(new { colour = new Color(0.25f, 0.5f, 0.75f, 1f) }).Json);
            Assert.AreEqual(0.5f, (float)json["colour"]["g"]);
            Assert.IsNull(json["colour"]["linear"]);
            Assert.IsNull(json["colour"]["gamma"]);
            Assert.AreEqual(5f, (float)JObject.Parse(EvalResult.Of(new Vector3(3, 0, 4)).Json)["magnitude"]);
        }

        [Test]
        public void KeysThatReadTheSameKeepTheirValues()
        {
            Dictionary<Vector3, int> hits = new Dictionary<Vector3, int>
            {
                [new Vector3(1.001f, 0, 0)] = 1, [new Vector3(1.002f, 0, 0)] = 2, [new Vector3(1.003f, 0, 0)] = 3,
            };
            JObject json = JObject.Parse(EvalResult.Of(hits).Json);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, json.PropertyValues().Select(v => (int)v).ToArray());
            Assert.AreEqual("{\"1\":\"a\"}", EvalResult.Of(new Dictionary<int, string> { [1] = "a" }).Json);
        }

        [Test]
        public void CompletedTasksStillCheckCancellation()
        {
            var task = Task.FromResult(Task.FromResult(42));
            Assert.AreEqual("42", InvokeReturning(task, CancellationToken.None).GetAwaiter().GetResult().Json);
            Assert.IsTrue(InvokeReturning(task, new CancellationToken(true)).IsCanceled);
        }

        [Test]
        public void CancellationStopsBeforeReadingTheResult()
        {
            bool read = false;
            var values = new[] { 1 }.Select(n => { read = true; return n; });
            Assert.IsTrue(InvokeReturning(values, new CancellationToken(true)).IsCanceled);
            Assert.IsFalse(read);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CancellationStillKeepsTrackOfAnUnfinishedTask(bool nested)
        {
            var pending = new TaskCompletionSource<object>();
            Task unfinished = null;
            Task returned = nested ? Task.FromResult(pending.Task) : pending.Task;
            try
            {
                var run = InvokeReturning(returned, new CancellationToken(true), t => unfinished = t);
                Assert.IsTrue(run.IsCanceled);
                Assert.AreSame(pending.Task, unfinished);
            }
            finally { pending.SetResult(null); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CompletedTasksCannotReturnEachOther(bool throughAnother)
        {
            var first = new TaskCompletionSource<object>();
            Task<object> second = throughAnother ? Task.FromResult<object>(first.Task) : first.Task;
            first.SetResult(second);
            Assert.AreSame(second, EvalResult.ResultOf(first.Task));
            Assert.AreSame(first.Task, EvalResult.ResultOf(second));
            // The loop can run before InvokeAsync even returns a Task. Bound the call itself.
            var run = Task.Run(() => InvokeReturning(first.Task, CancellationToken.None));
            Assert.AreEqual(0, Task.WaitAny(new Task[] { run }, 2000), "Task cycle did not stop");
            var error = Assert.Throws<TargetInvocationException>(() => run.GetAwaiter().GetResult());
            Assert.IsInstanceOf<InvalidOperationException>(error.InnerException);
            StringAssert.Contains("cycle", error.InnerException.Message);
        }

        private static Task<EvalResult> InvokeReturning(object value, CancellationToken token, Action<Task> unfinished = null)
        {
            Func<object, object> method = ReturnValue;
            return EvalService.InvokeAsync(method.Method, new[] { value }, token, unfinished);
        }

        private static object ReturnValue(object value) => value;

        [Test]
        public void TaskThatStillRunsIsNotWaitedFor()
        {
            Assert.AreEqual("{\"t\":{\"task\":\"WaitingForActivation\"}}",
                EvalResult.Of(new { t = new TaskCompletionSource<int>().Task }).Json);
            Assert.AreEqual("{\"t\":{\"task\":\"RanToCompletion\",\"result\":7}}",
                EvalResult.Of(new { t = Task.FromResult(7) }).Json);
        }

        [Test]
        public void EndlessNestingEnds()
        {
            Node first = new Node();
            Node last = first;
            for (int i = 0; i < 50000; i++) last = last.Next = new Node();
            EvalResult result = EvalResult.Of(new { first, after = 1 });
            Assert.IsFalse(result.Truncated);
            StringAssert.EndsWith(",\"after\":1}", result.Json);
            StringAssert.Contains("levels deep", result.Errors.Single());
        }

        // Written as it was, such a text broke the frame: the connection closed, and
        // the records of all jobs were unreadable after the next reload.
        [TestCase("{\"a\":1.10,\"b\":\"2026-01-02T03:04:05-07:00\"}", "{\"a\":1.1,\"b\":\"2026-01-02T03:04:05-07:00\"}")]
        [TestCase("", "null")]
        [TestCase("{\"a\":", "\"{\\\"a\\\":\"")]
        [TestCase("{} {}", "\"{} {}\"")]
        [TestCase("no json", "\"no json\"")]
        [TestCase("/* only this */", "\"/* only this */\"")]
        [TestCase("undefined", "null")]
        [TestCase("new Date(1, [2])", "[\"new Date\",1,[2]]")]
        public void RawJsonIsReadBeforeItIsWritten(string raw, string written)
        {
            Assert.AreEqual("{\"raw\":" + written + ",\"after\":1}",
                EvalResult.Of(new { raw = new JRaw(raw), after = 1 }).Json);
        }

        [Test]
        public void JavaScriptIsNotWritten()
        {
            object[] values = { JValue.CreateUndefined(), new JConstructor("Date", 1), 2 };
            Assert.AreEqual("[null,[\"new Date\",1],2]", EvalResult.Of(values).Json);
        }

        [Test]
        public void CommentsAreNotWritten()
        {
            JToken list = JToken.Parse("[1,/* two */3]", new JsonLoadSettings { CommentHandling = CommentHandling.Load });
            Assert.AreEqual("[1,3]", EvalResult.Of(list).Json);
            Assert.AreEqual("null", EvalResult.Of(JValue.CreateComment("why")).Json);
        }

        [Test]
        public void AnImporterComesWithItsSettings()
        {
            string script = UnityEditor.AssetDatabase.FindAssets("t:MonoScript")
                .Select(UnityEditor.AssetDatabase.GUIDToAssetPath).First(p => p.EndsWith(".cs"));
            JObject json = JObject.Parse(EvalResult.Of(UnityEditor.AssetImporter.GetAtPath(script)).Json);
            Assert.AreEqual(script, (string)json["assetPath"]);
            Assert.IsNotNull(json["data"]);
        }

        // Read back into tokens, this became the same moment in the PC's time zone.
        [Test]
        public void TextThatLooksLikeADateStaysAsItIs()
        {
            object answer = new { result = EvalResult.Of("2026-01-02T03:04:05-07:00").ToToken() };
            string wire = Protocol.Serialize(Frames.Res("id", answer));
            StringAssert.Contains("{\"result\":\"2026-01-02T03:04:05-07:00\"}", wire);
            JObject read = Protocol.Deserialize<JObject>(wire);
            Assert.AreEqual("2026-01-02T03:04:05-07:00", (string)read["payload"]["result"]["result"]);
        }
    }

    public sealed class LogScopeTests
    {
        private static LogCapture.LogScope Fill(int count, params int[] errors)
        {
            LogCapture.LogScope scope = new LogCapture.LogScope();
            for (int i = 0; i < count; i++)
            {
                scope.Append(new LogCapture.Entry
                {
                    Id = i, Message = "line " + i, Level = Array.IndexOf(errors, i) >= 0 ? "error" : "info",
                });
            }
            return scope;
        }

        [Test]
        public void FewLogsAreAllThere()
        {
            LogCapture.LogScope scope = Fill(400, 300);
            Assert.AreEqual(400, scope.Drain().Length);
            Assert.IsNull(scope.Dropped);
            CollectionAssert.AreEqual(new[] { "line 300" }, scope.ErrorMessages());
        }

        [Test]
        public void OfManyTheFirstTheLastAndTheErrorsAreThere()
        {
            LogCapture.LogScope scope = Fill(5000, 1000, 3000);
            LogCapture.Entry[] kept = scope.Drain();
            Assert.AreEqual(5000 - kept.Length, scope.Dropped);
            Assert.AreEqual("line 0", kept[0].Message);
            Assert.AreEqual("line 4999", kept[kept.Length - 1].Message);
            CollectionAssert.AreEqual(new[] { "line 1000", "line 3000" }, scope.ErrorMessages());
            CollectionAssert.IsOrdered(kept.Select(e => e.Id).ToArray());
        }
    }
}
