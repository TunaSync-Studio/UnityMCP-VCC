using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Reflection;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor.Tests
{
    public sealed class LogsGetTests
    {
        // The pump never ticks inside a plain test, exactly as while a dialog
        // or an import blocks the editor: a method that needs it would not
        // have answered by the time Dispatch returns.
        [Test]
        public void AnswersWithoutTheMainThread()
        {
            LogCapture.Init(); // idempotent; the bridge may be off in this project
            Debug.Log("LogsGetTests marker");
            ClientSession session = new ClientSession(new TcpClient(), null);

            StateHandlers.RegisterAll();
            Dispatcher.Dispatch(Request("logs.get"), session);

            List<Envelope> sent = Drain(session);
            Assert.AreEqual(1, sent.Count);
            Assert.IsTrue((bool)sent[0].Payload["ok"]);
            StringAssert.Contains("LogsGetTests marker", sent[0].Payload["result"].ToString());
        }

        [Test]
        public void ABadRegexIsAnErrorAnswer()
        {
            StateHandlers.RegisterAll();
            ClientSession session = new ClientSession(new TcpClient(), null);
            Envelope request = Request("logs.get");
            request.Payload["params"] = new JObject { ["regex"] = "(" };

            Dispatcher.Dispatch(request, session);

            List<Envelope> sent = Drain(session);
            Assert.AreEqual(1, sent.Count);
            Assert.AreEqual(ErrorCodes.InvalidParams, (string)sent[0].Payload["error"]["code"]);
        }

        [Test]
        public void NewestEntriesWin()
        {
            List<LogCapture.Entry> entries = new List<LogCapture.Entry>();
            for (int i = 1; i <= LogCapture.RingCapacity; i++) entries.Add(Entry(i, "x"));

            Assert.AreEqual(LogCapture.RingCapacity, StateHandlers.Newest(entries, LogCapture.RingCapacity, 1 << 20).Length);
            LogCapture.Entry[] three = StateHandlers.Newest(entries, 3, 1 << 20);
            Assert.AreEqual(3, three.Length);
            Assert.AreEqual(LogCapture.RingCapacity - 2, three[0].Id);
            Assert.AreEqual(LogCapture.RingCapacity, three[2].Id);
        }

        [Test]
        public void LongMessagesAreLeftOutOldestFirst()
        {
            List<LogCapture.Entry> entries = new List<LogCapture.Entry>
            {
                Entry(1, new string('a', 60)),
                Entry(2, new string('b', 60)),
                Entry(3, new string('c', 30)),
            };
            LogCapture.Entry[] kept = StateHandlers.Newest(entries, 10, 100);
            Assert.AreEqual(2, kept.Length);
            Assert.AreEqual(2, kept[0].Id);

            Assert.AreEqual(3, StateHandlers.Newest(entries, 10, 10)[0].Id, "the newest one always comes");
            Assert.IsEmpty(StateHandlers.Newest(new List<LogCapture.Entry>(), 10, 100));
        }

        private static LogCapture.Entry Entry(long id, string message)
        {
            return new LogCapture.Entry { Id = id, Message = message, Level = "info" };
        }

        private static Envelope Request(string method)
        {
            return new Envelope { Id = "r1", Type = FrameType.Req, Payload = new JObject { ["method"] = method } };
        }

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
