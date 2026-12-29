#if MCP_VRCSDK3_AVATARS || MCP_VRCSDK3_WORLDS
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace TunaSync.UnityMCP.Editor.Tests
{
    // An upload counts only when VRChat's record lists a content file it did
    // not list before: the SDK also returns normally after a network timeout.
    public sealed class UploadProofTests
    {
        // Structs with properties, like the SDK's VRCWorld / VRCUnityPackage.
        private struct Package
        {
            public string AssetUrl { get; set; }
            public string Platform { get; set; }
        }

        private struct Record
        {
            public List<Package> UnityPackages { get; set; }
        }

        private static HashSet<string> Files(params string[] urls)
        {
            Record record = new Record { UnityPackages = new List<Package>() };
            foreach (string url in urls) record.UnityPackages.Add(new Package { AssetUrl = url });
            return VrcUploadExecutor.ContentFiles(record);
        }

        [Test]
        public void ReadsTheContentFilesOfARecord()
        {
            CollectionAssert.AreEquivalent(
                new[] { "file_a/3/file", "file_b/1/file" }, Files("file_a/3/file", null, "", "file_b/1/file"));
        }

        [Test]
        public void ANewRecordHasNone()
        {
            Assert.IsEmpty(VrcUploadExecutor.ContentFiles(new Record()));
            Assert.IsEmpty(VrcUploadExecutor.ContentFiles(null));
        }

        [Test]
        public void OnlyANewFileProvesAnUpload()
        {
            HashSet<string> before = Files("pc/3/file", "android/2/file");
            Assert.IsTrue(Files("pc/3/file", "android/2/file").IsSubsetOf(before));
            Assert.IsTrue(Files().IsSubsetOf(Files()), "a reserved avatar ID without content");
            Assert.IsFalse(Files("pc/4/file", "android/2/file").IsSubsetOf(before));
            Assert.IsFalse(Files("pc/1/file").IsSubsetOf(Files()));
        }

        private static HashSet<string> Of(string platform, string pc, string quest)
            => VrcUploadExecutor.ContentFiles(new Record
            {
                UnityPackages = new List<Package>
                {
                    new Package { AssetUrl = pc, Platform = "standalonewindows" },
                    new Package { AssetUrl = quest, Platform = "android" },
                    new Package { AssetUrl = "unknown/1/file" },
                },
            }, platform);

        [Test]
        public void AFileForAnotherPlatformIsNoProof()
        {
            string pc = VrcUploadExecutor.RecordPlatform(UnityEditor.BuildTarget.StandaloneWindows64);
            string quest = VrcUploadExecutor.RecordPlatform(UnityEditor.BuildTarget.Android);
            CollectionAssert.AreEquivalent(new[] { "pc/3", "unknown/1/file" }, Of(pc, "pc/3", "quest/2"));
            Assert.IsTrue(Of(pc, "pc/3", "quest/3").IsSubsetOf(Of(pc, "pc/3", "quest/2")), "only the one for Quest is new");
            Assert.IsFalse(Of(quest, "pc/3", "quest/3").IsSubsetOf(Of(quest, "pc/3", "quest/2")));
            Assert.IsFalse(Of(pc, "pc/4", "quest/2").IsSubsetOf(Of(pc, "pc/3", "quest/2")));
        }

        [Test]
        public void AnotherPictureAtTheSamePathIsNoticed()
        {
            string file = Path.GetTempFileName();
            try
            {
                File.WriteAllText(file, "the hat");
                string hat = VrcUploadExecutor.PictureMark(file);
                Assert.AreEqual(hat, VrcUploadExecutor.PictureMark(file));
                File.WriteAllText(file, "the bag");
                Assert.AreNotEqual(hat, VrcUploadExecutor.PictureMark(file));
            }
            finally
            {
                File.Delete(file);
            }
            Assert.IsNull(VrcUploadExecutor.PictureMark(file));
            Assert.IsNull(VrcUploadExecutor.PictureMark(null));
        }

        // The wait for the SDK's builder comes after the look at the permission.
        [Test]
        public void ThePermissionIsNotForAnotherSceneOpenedMeanwhile()
        {
            JObject room = new JObject { ["target"] = "world", ["scene"] = "Assets/A.unity", ["id"] = "wrld_a" };
            JObject other = new JObject { ["target"] = "world", ["scene"] = "Assets/B.unity", ["id"] = "wrld_b" };
            Assert.IsNull(VrcUploadExecutor.OtherThanPermitted(room, (JObject)room.DeepClone()));
            StringAssert.StartsWith("scene and id changed", VrcUploadExecutor.OtherThanPermitted(room, other));
        }
    }
}
#endif
