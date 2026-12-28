using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace TunaSync.UnityMCP.Editor.Tests
{
    public class ProtocolJsonTests
    {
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
        public void Envelope_KeepsItsNamesAndValues()
        {
            Assert.AreEqual("{\"v\":1,\"id\":\"a\",\"type\":\"res\",\"payload\":{\"ok\":false,\"count\":0,\"text\":\"\u3042\",\"list\":[1.5,null]}}",
                Protocol.Serialize(Sample()));
            Assert.IsNull(Protocol.Deserialize<Envelope>("null"));
            Assert.Throws<JsonReaderException>(() => Protocol.Deserialize<Envelope>("{\"id\":\"a\"} {\"id\":\"b\"}"));
        }
    }
}
