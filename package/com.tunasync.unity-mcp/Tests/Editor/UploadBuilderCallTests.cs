#if MCP_VRCSDK3_AVATARS || MCP_VRCSDK3_WORLDS
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace TunaSync.UnityMCP.Editor.Tests
{
    // Which BuildAndUpload overload is called must not depend on the order in
    // which reflection happens to list them.
    public sealed class UploadBuilderCallTests
    {
        private struct Content { }

        private interface ISignatureFirst
        {
            Task BuildAndUpload(Content world, string signature, string thumbnailPath = null,
                CancellationToken cancellationToken = default);
            Task BuildAndUpload(Content world, string thumbnailPath = null,
                CancellationToken cancellationToken = default);
        }

        private interface IRenamedThumbnail
        {
            Task BuildAndUpload(Content world, string image = null);
        }

        private interface IWithoutContent
        {
            Task BuildAndUpload(string thumbnailPath);
        }

        [Test]
        public void PlainOverloadIsPickedWhateverTheOrder()
        {
            MethodInfo picked = VrcUploadExecutor.PickBuildAndUpload(typeof(ISignatureFirst), typeof(Content));
            CollectionAssert.AreEqual(
                new[] { "world", "thumbnailPath", "cancellationToken" },
                picked.GetParameters().Select(p => p.Name).ToArray());
        }

        [Test]
        public void UnknownShapesAreNotCalled()
        {
            Assert.IsNull(VrcUploadExecutor.PickBuildAndUpload(typeof(IRenamedThumbnail), typeof(Content)));
            Assert.IsNull(VrcUploadExecutor.PickBuildAndUpload(typeof(IWithoutContent), typeof(Content)));
        }

        [Test]
        public void RealUploadsAreOffOnUnitySix()
        {
            Assert.IsNull(VrcUploadExecutor.UnitySixRefusal("2022.3.22f1"));
            StringAssert.Contains("Unity 2022", VrcUploadExecutor.UnitySixRefusal("6000.0.67f1"));
            Assert.IsNotNull(VrcUploadExecutor.UnitySixRefusal("7000.0.0b1"));
        }
    }
}
#endif
