using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace TunaSync.UnityMCP.Editor.Tests
{
    // VRChat asks for an AI usage choice before a world may be uploaded. The
    // choice is the creator's: missing means refused, never filled in.
    public sealed class WorldAiUsageTests
    {
        private static WorldAiUsage Read(string json, string target = "world")
            => WorldAiUsage.Read(JObject.Parse(json), target);

        private static string RefusedMessage(string json, string target = "world")
        {
            McpHandlerException ex = Assert.Throws<McpHandlerException>(() => Read(json, target));
            Assert.AreEqual(ErrorCodes.InvalidParams, ex.Error.Code);
            return ex.Error.Message;
        }

        [Test]
        public void NothingPassedIsNotASelection()
        {
            Assert.IsNull(Read("{}"));
            Assert.IsNull(Read("{\"aiUsage\":null}"));
            Assert.IsNull(Read("{}", "avatar"));
        }

        [Test]
        public void ChoicesBecomeTagsInPanelOrder()
        {
            WorldAiUsage usage = Read("{\"aiUsage\":[\"other\",\"assets\",\"other\"],\"aiUsageDetails\":\"sky\"}");
            CollectionAssert.AreEqual(new[] { "assets", "other" }, usage.Selected);
            CollectionAssert.AreEqual(new[] { "ai_assets", "ai_other" }, usage.Tags);
            Assert.AreEqual("sky", usage.Details);
        }

        [Test]
        public void ImpossibleSelectionsAreRefused()
        {
            StringAssert.Contains("none", RefusedMessage("{\"aiUsage\":[\"none\",\"code\"]}"));
            StringAssert.Contains("none", RefusedMessage("{\"aiUsage\":[\"none\"],\"aiUsageDetails\":\"x\"}"));
            StringAssert.Contains("unknown", RefusedMessage("{\"aiUsage\":[\"ai_code\"]}"));
            StringAssert.Contains("at least one", RefusedMessage("{\"aiUsage\":[]}"));
            StringAssert.Contains("at least one", RefusedMessage("{\"aiUsageDetails\":\"x\"}"));
            StringAssert.Contains("512", RefusedMessage(new JObject
            {
                ["aiUsage"] = new JArray("code"),
                ["aiUsageDetails"] = new string('x', 513),
            }.ToString()));
            StringAssert.Contains("worlds only", RefusedMessage("{\"aiUsage\":[\"code\"]}", "avatar"));
        }

        [Test]
        public void NewWorldNeedsAChoiceWhenTheSdkHasTheSetting()
        {
            StringAssert.Contains("Do not choose for the user", WorldAiUsage.NewWorldRefusal(true, null));
            Assert.IsNull(WorldAiUsage.NewWorldRefusal(true, Read("{\"aiUsage\":[\"none\"]}")));
        }

        [Test]
        public void OlderSdkUploadsAsBeforeButCannotRecordAChoice()
        {
            WorldAiUsage code = Read("{\"aiUsage\":[\"code\"]}");
            Assert.IsNull(WorldAiUsage.NewWorldRefusal(false, null));
            Assert.IsNull(WorldAiUsage.ExistingWorldRefusal(false, new string[0], null, null));
            StringAssert.Contains("3.10.7", WorldAiUsage.NewWorldRefusal(false, code));
            StringAssert.Contains("3.10.7", WorldAiUsage.ExistingWorldRefusal(false, new string[0], null, code));
        }

        [Test]
        public void ExistingWorldUsesWhatIsSavedWithIt()
        {
            string[] saved = { "author_tag_chill", "ai_code" };
            CollectionAssert.AreEqual(new[] { "code" }, WorldAiUsage.SavedIn(saved));
            Assert.IsNull(WorldAiUsage.ExistingWorldRefusal(true, saved, "", null));
            Assert.IsNull(WorldAiUsage.ExistingWorldRefusal(true, saved, "", Read("{\"aiUsage\":[\"code\"]}")));
        }

        [Test]
        public void ExistingWorldIsNeverChangedOnlyExplained()
        {
            StringAssert.Contains("Save Changes",
                WorldAiUsage.ExistingWorldRefusal(true, new[] { "author_tag_chill" }, null, null));
            StringAssert.Contains("Save Changes", WorldAiUsage.ExistingWorldRefusal(true, null, null, null));
            StringAssert.Contains("combines",
                WorldAiUsage.ExistingWorldRefusal(true, new[] { "ai_none", "ai_code" }, null, null));
            StringAssert.Contains("differs", WorldAiUsage.ExistingWorldRefusal(
                true, new[] { "ai_code" }, null, Read("{\"aiUsage\":[\"assets\",\"code\"]}")));
            StringAssert.Contains("differs", WorldAiUsage.ExistingWorldRefusal(
                true, new[] { "ai_code" }, "old", Read("{\"aiUsage\":[\"code\"],\"aiUsageDetails\":\"new\"}")));
        }

        [Test]
        public void WelcomeAdvertisesTheParameter()
        {
            Assert.IsTrue(SysHandlers.BuildFeatures().Contains("vrcWorldAiUsage"));
        }
    }
}
