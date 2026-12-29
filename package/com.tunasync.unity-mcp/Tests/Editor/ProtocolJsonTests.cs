using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor.Compilation;

namespace TunaSync.UnityMCP.Editor.Tests
{
    public class ProtocolJsonTests
    {
        [TestCase(199, false)]
        [TestCase(200, true)]
        public void OldDiagnosticsAtTheLimitStayTruncatedAcrossReloads(int count, bool truncated)
        {
            string prior = CompileGate.Snapshot();
            try
            {
                var messages = new Diagnostic[count];
                for (int i = 0; i < count; i++)
                    messages[i] = new Diagnostic { Severity = i == 0 ? "error" : "warning" };
                CompileGate.Restore(Protocol.Serialize(new { diagnostics = messages }));
                Assert.AreEqual(truncated, CompileGate.Truncated);
                string saved = CompileGate.Snapshot();

                // With counts from a new compile, exactly 200 can be the whole batch.
                CompileGate.Restore(Protocol.Serialize(new { diagnostics = messages, errors = 1, warnings = count - 1 }));
                Assert.IsFalse(CompileGate.Truncated);
                CompileGate.Restore(saved);
                Assert.AreEqual(truncated, CompileGate.Truncated);
                Assert.AreEqual(1, CompileGate.Errors);
                Assert.AreEqual(count - 1, CompileGate.Warnings);
            }
            finally { CompileGate.Restore(prior); }
        }

        [TestCase(1)]
        [TestCase(205)]
        public void CompileFinishedCountsErrorsEvenAfterTheSampleFills(int errors)
        {
            var batch = new CompileGate.DiagnosticBatch();
            CompilerMessage[] warnings = new CompilerMessage[200];
            for (int i = 0; i < warnings.Length; i++) warnings[i].type = CompilerMessageType.Warning;
            batch.Add(warnings);
            CompilerMessage[] failures = new CompilerMessage[errors];
            for (int i = 0; i < errors; i++)
                failures[i] = new CompilerMessage { type = CompilerMessageType.Error, message = "CS0006 failure " + i };
            batch.Add(failures);
            JObject finished = Frames.Obj(batch.Finished(100));
            Assert.IsFalse((bool)finished["ok"]);
            Assert.AreEqual(errors, (int)finished["errors"]);
            Assert.AreEqual(200, (int)finished["warnings"]);
            Assert.IsTrue((bool)finished["truncated"]);
            Assert.AreEqual(200, batch.Kept.Count);
            Assert.AreEqual(Math.Min(200, errors), batch.Kept.FindAll(d => d.Severity == "error").Count);
            Assert.AreEqual("CS0006 failure 0", batch.Kept.Find(d => d.Severity == "error").Text);
        }

        private static Envelope Sample() => new Envelope
        {
            V = 1,
            Id = "a",
            Type = "res",
            Payload = JObject.Parse("{\"ok\":false,\"count\":0,\"text\":\"\u3042\",\"list\":[1.5,null]}"),
        };

        [Test]
        public void TheFormat_DoesNotDependOnTheProjectsJsonDefaults()
        {
            Func<JsonSerializerSettings> before = JsonConvert.DefaultSettings;
            string expected = Protocol.Serialize(Sample());
            try
            {
                JsonConvert.DefaultSettings = () => new JsonSerializerSettings
                {
                    TypeNameHandling = TypeNameHandling.All,
                    PreserveReferencesHandling = PreserveReferencesHandling.All,
                    MissingMemberHandling = MissingMemberHandling.Error,
                    DefaultValueHandling = DefaultValueHandling.Ignore,
                    StringEscapeHandling = StringEscapeHandling.EscapeNonAscii,
                    Formatting = Formatting.Indented,
                };
                Assert.AreEqual(expected, Protocol.Serialize(Sample()));
                Assert.AreEqual("{\"ok\":false,\"count\":0}", Frames.Obj(new { Ok = false, Count = 0 }).ToString(Formatting.None));
                Envelope read = Protocol.Deserialize<Envelope>("{\"id\":\"b\",\"type\":\"ping\",\"fromANewerRelease\":1}");
                Assert.AreEqual("b", read.Id);
                Assert.AreEqual("ping", read.Type);
                Assert.IsNull(read.V);
            }
            finally
            {
                JsonConvert.DefaultSettings = before;
            }
        }

        [Test]
        public void RequestDepthIncludesEnvelopePayloadParamsAndArgs()
        {
            string Request(int levels) =>
                "{\"id\":\"a\",\"type\":\"req\",\"payload\":{\"method\":\"eval.run\",\"params\":{\"args\":{\"deep\":" +
                new string('[', levels) + "0" + new string(']', levels) + "}}}}";
            Assert.AreEqual("a", Protocol.Deserialize<Envelope>(Request(60)).Id);
            Assert.Throws<JsonReaderException>(() => Protocol.Deserialize<Envelope>(Request(61)));
        }

        [Test]
        public void Envelope_KeepsItsNamesAndValues()
        {
            Assert.AreEqual("{\"v\":1,\"id\":\"a\",\"type\":\"res\",\"payload\":{\"ok\":false,\"count\":0,\"text\":\"\u3042\",\"list\":[1.5,null]}}",
                Protocol.Serialize(Sample()));
            Assert.IsNull(Protocol.Deserialize<Envelope>("null"));
            Assert.Throws<JsonReaderException>(() => Protocol.Deserialize<Envelope>("{\"id\":\"a\"} {\"id\":\"b\"}"));
        }
    }
}
