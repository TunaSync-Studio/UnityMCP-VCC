#if UNITY_2022_3
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor.Tests
{
    // Unity drops what is changed in an asset after CreateAsset when an older one
    // was in its place. Snippets that make the same assets again must not see that.
    public sealed class RemadeAssetsTests
    {
        private const string Folder = "Assets/UnityMcpRemadeAssetsTest";

        [SetUp]
        public void StartSnippet()
        {
            AssetDatabase.CreateFolder("Assets", "UnityMcpRemadeAssetsTest");
            RemadeAssets.Begin();
        }

        [TearDown]
        public void EndSnippet()
        {
            RemadeAssets.End();
            AssetDatabase.DeleteAsset(Folder);
        }

        [Test]
        public void ChangesAfterCreateAssetStay([Values("new", "overwritten", "deleted")] string place)
        {
            string path = Folder + "/Clip.anim";
            if (place != "new")
            {
                MakeClip(path, 24);
                AssetDatabase.SaveAssets();
                if (place == "deleted") AssetDatabase.DeleteAsset(path);
            }
            AnimationClip clip = MakeClip(path, 30);
            MakeClip(Folder + "/Next.anim", 12);
            Assert.AreEqual(30f, clip.frameRate);
        }

        [Test]
        public void ReferencesToObjectsNotSavedYetStay()
        {
            string path = Folder + "/Skin.guiskin";
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<GUISkin>(), path);
            GUISkin skin = ScriptableObject.CreateInstance<GUISkin>();
            Texture2D texture = new Texture2D(4, 4);
            skin.box.normal.background = texture;
            AssetDatabase.CreateAsset(skin, path);
            AssetDatabase.AddObjectToAsset(texture, skin);
            MakeClip(Folder + "/Next.anim", 12);
            Assert.AreSame(texture, skin.box.normal.background);
        }

        private static AnimationClip MakeClip(string path, float frameRate)
        {
            AnimationClip clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, path);
            clip.frameRate = frameRate;
            return clip;
        }
    }
}
#endif
