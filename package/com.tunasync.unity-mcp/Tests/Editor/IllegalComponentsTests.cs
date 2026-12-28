#if MCP_VRCSDK3_AVATARS
using NUnit.Framework;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor.Tests
{
    // Up to 2.6.10 this check looked for the SDK's search in a class that no
    // longer has it, found nothing to call, and reported nothing. These run
    // against the installed SDK, so they fail when it moves again.
    public sealed class IllegalComponentsTests
    {
        private GameObject avatar;

        [SetUp]
        public void CreateAvatar() => avatar = new GameObject("Avatar");

        [TearDown]
        public void DestroyAvatar() => Object.DestroyImmediate(avatar);

        [Test]
        public void AllowedComponentsPass()
        {
            avatar.AddComponent<BoxCollider>();
            Assert.IsNull(AvatarBuildErrors.ComponentsNotAllowed(avatar));
        }

        [Test]
        public void ComponentTheSdkRefusesIsNamedWithItsPlace()
        {
            GameObject child = new GameObject("Body");
            child.transform.SetParent(avatar.transform);
            child.AddComponent<LODGroup>();
            StringAssert.Contains("LODGroup (Avatar/Body)", AvatarBuildErrors.ComponentsNotAllowed(avatar));
        }

        [Test]
        public void EditorOnlyObjectsAreLeftOutLikeInTheSdk()
        {
            GameObject child = new GameObject("Preview") { tag = "EditorOnly" };
            child.transform.SetParent(avatar.transform);
            child.AddComponent<LODGroup>();
            Assert.IsNull(AvatarBuildErrors.ComponentsNotAllowed(avatar));
        }
    }
}
#endif
