#if MCP_VRCSDK3_AVATARS
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor.Tests
{
    // Up to 2.6.10 an upload without a name took the first avatar it met, and
    // nothing in its answer said which one that was.
    public sealed class AvatarChoiceTests
    {
        private readonly List<GameObject> made = new List<GameObject>();

        [TearDown]
        public void DestroyAvatars()
        {
            foreach (GameObject go in made) if (go != null) Object.DestroyImmediate(go);
            made.Clear();
        }

        [Test]
        public void AnUploadNeedsTheNameWhenThereAreSeveralAvatars()
        {
            Avatar("McpChoiceA").SetActive(false);
            Avatar("McpChoiceB");
            McpHandlerException refused = Assert.Throws<McpHandlerException>(
                () => VrcUploadExecutor.ResolveAvatarContent(null));
            StringAssert.Contains("object_name", refused.Message);
            StringAssert.Contains("McpChoiceA (inactive)", refused.Message);
            StringAssert.Contains("McpChoiceB", refused.Message);
        }

        [Test]
        public void AnUploadTakesExactlyTheNamedAvatar()
        {
            GameObject group = Plain("McpChoiceGroup");
            GameObject a = Avatar("McpChoiceA", group), b = Avatar("McpChoiceB", group);
            b.SetActive(false);
            Assert.AreSame(a, VrcUploadExecutor.ResolveAvatarContent("McpChoiceGroup/McpChoiceA"));
            Assert.AreSame(b, VrcUploadExecutor.ResolveAvatarContent("McpChoiceGroup/McpChoiceB"));
            foreach (string wrong in new[] { "McpChoiceGroup", "McpChoiceA", "McpChoiceNone" })
            {
                McpHandlerException refused = Assert.Throws<McpHandlerException>(
                    () => VrcUploadExecutor.ResolveAvatarContent(wrong), wrong);
                StringAssert.Contains("McpChoiceGroup/McpChoiceA", refused.Message);
            }
        }

        [Test]
        public void AnAuditTakesAnActiveAvatarAndNamesTheOthers()
        {
            Avatar("McpChoiceA").SetActive(false);
            Avatar("McpChoiceB");
            JObject answer = Resolve(null);
            Assert.AreNotEqual("McpChoiceA", (string)answer["avatar"]);
            StringAssert.Contains("McpChoiceA (inactive)", (string)answer["otherAvatars"]);

            answer = Resolve("McpChoiceA");
            Assert.AreEqual("McpChoiceA", (string)answer["avatar"]);
            Assert.IsNull(answer["otherAvatars"]);
        }

        [Test]
        public void AnObjectAboveSeveralAvatarsIsNotAnAvatar()
        {
            GameObject group = Plain("McpChoiceGroup");
            Avatar("McpChoiceA", group);
            Assert.AreEqual("McpChoiceGroup/McpChoiceA", (string)Resolve("McpChoiceGroup")["avatar"]);
            Avatar("McpChoiceB", group);
            Assert.Throws<McpHandlerException>(() => Resolve("McpChoiceGroup"));
        }

        private static JObject Resolve(string avatar)
        {
            Component descriptor;
            using (HandlerUtil.ResolvedObject resolved = VrcHandlers.ResolveAvatar(
                new JObject { ["avatar"] = avatar }, "test", out descriptor))
                return VrcHandlers.DescribeAvatar(resolved, descriptor);
        }

        private GameObject Plain(string name)
        {
            GameObject go = new GameObject(name);
            made.Add(go);
            return go;
        }

        private GameObject Avatar(string name, GameObject parent = null)
        {
            GameObject go = Plain(name);
            go.AddComponent(HandlerUtil.FindType("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor"));
            if (parent != null) go.transform.SetParent(parent.transform);
            return go;
        }
    }
}
#endif
