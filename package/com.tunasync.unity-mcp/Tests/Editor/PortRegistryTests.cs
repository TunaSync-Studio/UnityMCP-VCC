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
        public void ReadsThePid()
        {
            File.WriteAllText(_file, "{\"pid\":4321}");
            Assert.AreEqual(4321, PortRegistry.ReadPid(_file));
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
        public void MalformedEntryCountsAsDead()
        {
            File.WriteAllText(_file, "{not json");
            Assert.AreEqual(-1, PortRegistry.ReadPid(_file));
        }
    }
}
