using NUnit.Framework;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor.Tests
{
    // F-13 (2026-08-10): ndmf.bake answers with a prefab ASSET path, but the
    // avatar/menu audits resolved scene objects only - so the textureMegabytes
    // note telling people to "audit the baked result" could not be followed.
    // The audits now accept an asset path; this guards the predicate that
    // decides when to try loading one (no VRChat SDK needed).
    public sealed class HandlerUtilPathTests
    {
        [Test]
        public void BakedPrefabPathIsRecognised()
        {
            Assert.IsTrue(HandlerUtil.LooksLikePrefabAssetPath(
                "Assets/UnityMCP_Bakes/Robot_outfit_20260810_103732/Robot_outfit_baked.prefab"));
            Assert.IsTrue(HandlerUtil.LooksLikePrefabAssetPath("Packages/com.x.y/Runtime/A.prefab"));
        }

        [Test]
        public void BackslashesAndCasingAreTolerated()
        {
            Assert.IsTrue(HandlerUtil.LooksLikePrefabAssetPath(@"Assets\Bakes\A_baked.PREFAB"));
            Assert.IsTrue(HandlerUtil.LooksLikePrefabAssetPath("assets/bakes/a.prefab"));
        }

        [TestCase(@"C:\Downloads\Outfit v1.2.unitypackage", "C:/Downloads/Outfit v1.2", true)]
        [TestCase(@"C:\Downloads\Outfit v1.2.unitypackage", "Outfit v1.2", true)]
        [TestCase(@"C:\Downloads\衣装.UNITYPACKAGE", @"C:\Downloads\衣装", true)]
        [TestCase(@"C:\Downloads\Outfit v1.2.unitypackage", "C:/Downloads/Outfit v1", false)]
        [TestCase(@"C:\Downloads\Outfit.unitypackage", "C:/Other/Outfit", false)]
        [TestCase(@"C:\Downloads\Outfit.unitypackage", null, true)]
        public void AnImportEndsWithItsOwnPackage(string file, string unityName, bool same)
        {
            Assert.AreEqual(same, AssetHandlers.IsAbout(file, unityName));
        }

        [Test]
        public void SceneHierarchyPathsAreNotAssetPaths()
        {
            // the common case: a scene object path must keep resolving as one
            Assert.IsFalse(HandlerUtil.LooksLikePrefabAssetPath("Robot_outfit"));
            Assert.IsFalse(HandlerUtil.LooksLikePrefabAssetPath("Root/Child/Grandchild"));
        }

        [Test]
        public void NonPrefabAssetsAndEmptyInputsAreRejected()
        {
            Assert.IsFalse(HandlerUtil.LooksLikePrefabAssetPath("Assets/Foo/Bar.asset"));
            Assert.IsFalse(HandlerUtil.LooksLikePrefabAssetPath("Assets/Foo/Bar.fbx"));
            Assert.IsFalse(HandlerUtil.LooksLikePrefabAssetPath("SomeWhereElse/A.prefab"));
            Assert.IsFalse(HandlerUtil.LooksLikePrefabAssetPath(""));
            Assert.IsFalse(HandlerUtil.LooksLikePrefabAssetPath(null));
        }

        // Up to 2.6.10 the first of several objects with one path was taken.
        [Test]
        public void ObjectsWithTheSamePathAreAllFoundAndNeverGuessed()
        {
            GameObject root = new GameObject("McpPathTest");
            try
            {
                Transform Child(string name, Transform parent)
                {
                    Transform child = new GameObject(name).transform;
                    child.SetParent(parent);
                    return child;
                }
                Child("Arm", root.transform);
                Transform second = Child("Arm", root.transform);
                GameObject hand = Child("Hand", second).gameObject;
                hand.SetActive(false);

                Assert.AreEqual(2, HandlerUtil.FindSceneObjectsByPath("McpPathTest/Arm").Count);
                McpHandlerException refused = Assert.Throws<McpHandlerException>(
                    () => HandlerUtil.FindSceneObjectByPath("McpPathTest/Arm"));
                StringAssert.Contains("2 objects", refused.Message);
                Assert.AreSame(hand, HandlerUtil.FindSceneObjectByPath("/McpPathTest/Arm/Hand"));
                Assert.IsNull(HandlerUtil.FindSceneObjectByPath("McpPathTest/Leg"));
                Assert.IsNull(HandlerUtil.FindSceneObjectByPath(null));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AnActiveObjectIsFoundByItsNameOrTheEndOfItsPath()
        {
            GameObject root = new GameObject("McpPathTest");
            try
            {
                Transform arm = new GameObject("McpArm").transform;
                arm.SetParent(root.transform);
                Transform hand = new GameObject("McpHand").transform;
                hand.SetParent(arm);
                Transform off = new GameObject("McpOff").transform;
                off.SetParent(arm);
                off.gameObject.SetActive(false);

                Assert.AreSame(hand.gameObject, HandlerUtil.FindActive("McpHand"));
                Assert.AreSame(hand.gameObject, HandlerUtil.FindActive("McpArm/McpHand"));
                Assert.AreSame(hand.gameObject, HandlerUtil.FindActive("/McpPathTest/McpArm/McpHand"));
                Assert.IsNull(HandlerUtil.FindActive("/McpArm/McpHand"));
                Assert.IsNull(HandlerUtil.FindActive("Arm/McpHand"));
                Assert.IsNull(HandlerUtil.FindActive("McpOff"));
                Assert.IsNull(HandlerUtil.FindActive(""));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HiddenPartsCountOnlyWhenNothingIsVisible()
        {
            GameObject root = new GameObject("McpBoundsTest");
            try
            {
                GameObject Cube(float x)
                {
                    GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cube.transform.SetParent(root.transform);
                    cube.transform.position = new Vector3(x, 0, 0);
                    return cube;
                }
                Assert.IsNull(HandlerUtil.DrawnBounds(root));
                Cube(0);
                Cube(10).SetActive(false);
                Cube(-10).GetComponent<Renderer>().enabled = false;
                Assert.AreEqual(1f, HandlerUtil.DrawnBounds(root).Value.size.x, 0.001f);
                root.SetActive(false);
                Assert.AreEqual(21f, HandlerUtil.DrawnBounds(root).Value.size.x, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // "Hair/Front" as a name is allowed, and its path could not be found up to 2.6.10.
        [TestCase("McpPathTest", "Hair/Front", "Bone")]
        [TestCase("Mcp/Path/Test", "a/b", "c")]
        [TestCase("/McpPathTest/", "b/", "/c")]
        public void NamesWithASlashAreFound(string top, string middle, string last)
        {
            GameObject root = new GameObject(top);
            try
            {
                Transform at = root.transform;
                foreach (string name in new[] { middle, last })
                {
                    Transform child = new GameObject(name).transform;
                    child.SetParent(at);
                    at = child;
                }
                for (Transform t = at; t != null; t = t.parent)
                {
                    Assert.AreSame(t.gameObject, HandlerUtil.FindSceneObjectByPath(HandlerUtil.GetHierarchyPath(t)));
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
