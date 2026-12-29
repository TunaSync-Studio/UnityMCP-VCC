using System.IO;
using NUnit.Framework;

namespace TunaSync.UnityMCP.Editor.Tests
{
    // The startup sweep deletes entries of dead editors. An entry that is only
    // locked for a moment (its editor is touching it) is no evidence of death.
    public sealed class PortRegistryTests
    {
        private string _file;

        [SetUp]
        public void CreateFile()
        {
            _file = Path.Combine(Path.GetTempPath(), "unitymcp-registry-" + Path.GetRandomFileName() + ".json");
        }

        [TearDown]
        public void DeleteFile()
        {
            if (File.Exists(_file)) File.Delete(_file);
        }

        [Test]
        public void SweepDeletesOnlyIdentifiableDeadEditors()
        {
            string dir = Directory.CreateDirectory(_file + ".dir").FullName;
            try
            {
                string Entry(string name, int pid, int schema = 1)
                {
                    string project = Path.Combine(dir, name);
                    string file = Path.Combine(dir, Protocol.RegistryFileName(project));
                    File.WriteAllText(file, Protocol.Serialize(new RegistryEntry
                    {
                        ProjectName = name, ProjectPath = project, Port = 47700, Pid = pid, SchemaVersion = schema,
                    }));
                    return file;
                }
                string own = Entry("own", int.MaxValue);
                string live = Entry("live", System.Diagnostics.Process.GetCurrentProcess().Id);
                string dead = Entry("dead", int.MaxValue);
                string other = Entry("other", int.MaxValue, 2);
                string missing = Entry("missing", -1);
                string preset = Path.Combine(dir, "manifest.json");
                string malformed = Path.Combine(dir, "abcd1234.json");
                string mismatch = Path.Combine(dir, "12345678.json");
                File.WriteAllText(preset, "{\"colour\":\"blue\"}");
                File.WriteAllText(malformed, "{\"pid\":2147483647}");
                File.Copy(dead, mismatch);
                PortRegistry.SweepDeadSiblings(dir, own);
                foreach (string file in new[] { preset, malformed, mismatch, own, live, other, missing })
                    Assert.IsTrue(File.Exists(file), file);
                Assert.IsFalse(File.Exists(dead));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void ReadsThePid()
        {
            File.WriteAllText(_file, "{\"pid\":4321}");
            Assert.AreEqual(4321, PortRegistry.ReadPid(_file));
        }

        [Test]
        public void HeartbeatReplacesAStaleEntryAfterFailedPublication()
        {
            string dir = Directory.CreateDirectory(_file + ".dir").FullName;
            try
            {
                string path = Path.Combine(dir, "12345678.json");
                File.WriteAllText(path, "{\"pid\":11}");
                const string current = "{\"pid\":22,\"port\":47722}";
                bool published = false;
                if (System.Environment.OSVersion.Platform == System.PlatformID.Win32NT)
                {
                    using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                        Assert.Catch<IOException>(() => PortRegistry.Refresh(path, current, ref published));
                    Assert.IsFalse(published);
                }
                PortRegistry.Refresh(path, current, ref published);
                Assert.AreEqual(current, File.ReadAllText(path));
                Assert.IsTrue(published);
                Assert.IsEmpty(Directory.GetFiles(dir, "*.tmp"));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void LockedEntryIsUnreadableNotDead()
        {
            File.WriteAllText(_file, "{\"pid\":4321}");
            using (new FileStream(_file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.AreEqual(PortRegistry.PidUnreadable, PortRegistry.ReadPid(_file));
            }
        }

        [Test]
        public void MalformedEntryHasNoPid()
        {
            File.WriteAllText(_file, "{not json");
            Assert.AreEqual(-1, PortRegistry.ReadPid(_file));
        }
    }
}
