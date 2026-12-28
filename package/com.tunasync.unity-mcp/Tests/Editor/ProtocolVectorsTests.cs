using System.IO;
using NUnit.Framework;

namespace TunaSync.UnityMCP.Editor.Tests
{
    public sealed class ProtocolVectorsTests
    {
        // Server and plugin find each other through these values: both sides
        // must compute the same ones. protocol.test.ts has the same table.
        [TestCase("C:\\Projects\\My Avatar\\", "c:/projects/my avatar", 47723, "aed3a597.json")]
        [TestCase("D:/VRChat/プロジェクト Ａ", "d:/vrchat/プロジェクト ａ", 47706, "fcf59106.json")]
        [TestCase("/Users/dev/World", "/users/dev/world", 47745, "944ebb6d.json")]
        public void PathHashIsTheServersPathHash(string projectPath, string normalized, int port, string file)
        {
            Assert.AreEqual(normalized, Protocol.NormalizeProjectPath(projectPath));
            Assert.AreEqual(port, Protocol.PreferredPort(projectPath));
            Assert.AreEqual(file, Protocol.RegistryFileName(projectPath));
        }

        [Test]
        public void FirstFrameIsSmall()
        {
            byte[] header = { 0, 1, 0, 1 }; // 64 KiB + 1
            Assert.AreEqual(Protocol.MaxHelloBytes + 1, FrameCodec.ParseLength(header));
            Assert.Throws<InvalidDataException>(
                () => FrameCodec.ReadPayload(Stream.Null, header, Protocol.MaxHelloBytes));
        }
    }
}
