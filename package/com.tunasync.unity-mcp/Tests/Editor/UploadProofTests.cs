#if MCP_VRCSDK3_AVATARS || MCP_VRCSDK3_WORLDS
using System.Collections.Generic;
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
    }
}
#endif
