using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using NUnit.Framework;

namespace TunaSync.UnityMCP.Editor.Tests
{
    public sealed class EvalCacheTests
    {
        private static string Print(string[] defines, params string[] modules)
        {
            return EvalEnv.BuildFingerprint(defines, new List<string>(modules));
        }

        [Test]
        public void KeyChangesWithDefinesAndProjectAssemblies()
        {
            const string code = "return 1;";
            string pc = EvalService.ComputeKey(code, Print(new[] { "UNITY_EDITOR", "UNITY_STANDALONE" }, "Game:aa"));
            string android = EvalService.ComputeKey(code, Print(new[] { "UNITY_EDITOR", "UNITY_ANDROID" }, "Game:aa"));
            string rebuilt = EvalService.ComputeKey(code, Print(new[] { "UNITY_EDITOR", "UNITY_STANDALONE" }, "Game:bb"));

            Assert.AreNotEqual(pc, android, "a build-target switch must not reuse the old dll");
            Assert.AreNotEqual(pc, rebuilt, "a rebuilt project assembly must not reuse the old dll");
            Assert.AreNotEqual(pc, EvalService.ComputeKey("return 2;",
                Print(new[] { "UNITY_EDITOR", "UNITY_STANDALONE" }, "Game:aa")));
        }

        [Test]
        public void KeyIgnoresOrder()
        {
            Assert.AreEqual(
                Print(new[] { "A", "B" }, "X:1", "Y:2"),
                Print(new[] { "B", "A" }, "Y:2", "X:1"));
        }

        [Test]
        public void CapturedFingerprintIsStableAndCoversThisAssembly()
        {
            string first = EvalEnv.CaptureOnMain().Fingerprint;
            Assert.AreEqual(first, EvalEnv.CaptureOnMain().Fingerprint);
            StringAssert.Contains("TunaSync.UnityMCP.Editor:", first);
            StringAssert.DoesNotContain("UnityEngine.CoreModule:", first);
        }

        [Test]
        public void ALibraryWithItsOwnNewtonsoftIsOutOfSight()
        {
            Assert.IsFalse(EvalEnv.HasSecondCopy(typeof(Newtonsoft.Json.Linq.JObject).Assembly));
            Assert.IsFalse(EvalEnv.HasSecondCopy(typeof(EvalEnv).Assembly));
            Assert.IsTrue(EvalEnv.HasSecondCopy(LibraryWith("Newtonsoft.Json.Linq.JObject", TypeAttributes.Public)));
            Assert.IsFalse(EvalEnv.HasSecondCopy(LibraryWith("Newtonsoft.Json.Linq.JObject", TypeAttributes.NotPublic)),
                "a copy that nobody else sees does no harm");
        }

        private static Assembly LibraryWith(string type, TypeAttributes visibility)
        {
            AssemblyBuilder library = AssemblyBuilder.DefineDynamicAssembly(
                new AssemblyName("Library" + Guid.NewGuid().ToString("N")), AssemblyBuilderAccess.Run);
            library.DefineDynamicModule("Main").DefineType(type, visibility | TypeAttributes.Class).CreateType();
            return library;
        }

        [Test]
        public void OnlyTheCopyOfAnOriginalIsHidden()
        {
            string net = typeof(object).Assembly.FullName;
            Assembly own = typeof(EvalEnv).Assembly, nunit = typeof(TestAttribute).Assembly;
            Diagnostic[] both(string a, string b) => new[] { new Diagnostic
            {
                CsCode = "CS0433", Severity = "error", Text = "The type 'Tuple' exists in both '" + a + "' and '" + b + "'",
            } };
            EvalEnv env = new EvalEnv { ReferencePaths = new[] { own.Location, nunit.Location } };

            Assert.IsFalse(env.HideSecondCopies(both(own.FullName, nunit.FullName)), "two libraries: the snippet has to say which");
            Assert.IsFalse(env.HideSecondCopies(both("Unknown, Version=1.0.0.0", net)));
            Assert.IsTrue(env.HideSecondCopies(both(nunit.FullName, net)));
            CollectionAssert.AreEqual(new[] { own.Location }, env.ReferencePaths);
            CollectionAssert.AreEqual(new[] { nunit.Location }, env.HiddenPaths);
            Assert.IsFalse(env.HideSecondCopies(both(nunit.FullName, net)), "hidden already: no endless loop");
        }

        [Test]
        public void PruneRemovesOnlyOldCacheFiles()
        {
            string dir = Path.Combine(Path.GetTempPath(), "umcp-evalcache-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                DateTime old = DateTime.UtcNow.AddDays(-EvalService.CacheMaxAgeDays - 1);
                foreach (string name in new[] { "old.dll", "old.cs", "old.txt", "__eval_shims.cs", "new.dll" })
                {
                    string p = Path.Combine(dir, name);
                    File.WriteAllText(p, "x");
                    if (name != "new.dll") File.SetLastWriteTimeUtc(p, old);
                }

                int removed = EvalService.PruneCache(dir, DateTime.UtcNow.AddDays(-EvalService.CacheMaxAgeDays));

                Assert.AreEqual(2, removed);
                Assert.IsFalse(File.Exists(Path.Combine(dir, "old.dll")));
                Assert.IsFalse(File.Exists(Path.Combine(dir, "old.cs")));
                Assert.IsTrue(File.Exists(Path.Combine(dir, "old.txt")), "unknown files are not ours to delete");
                Assert.IsTrue(File.Exists(Path.Combine(dir, "__eval_shims.cs")), "the shim is written once and shared");
                Assert.IsTrue(File.Exists(Path.Combine(dir, "new.dll")));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void PruneIgnoresAMissingFolder()
        {
            Assert.AreEqual(0, EvalService.PruneCache(
                Path.Combine(Path.GetTempPath(), "umcp-missing-" + Guid.NewGuid().ToString("N")), DateTime.UtcNow));
        }
    }
}
