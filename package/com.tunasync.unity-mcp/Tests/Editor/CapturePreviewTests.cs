using System;
using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TunaSync.UnityMCP.Editor.Tests
{
    public sealed class CaptureFileTests
    {
        private static readonly byte[] Png = { 137, 80, 78, 71, 13, 10, 26, 10, 1 };
        private string dir;

        [SetUp]
        public void SetUp() => dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())).FullName;

        [TearDown]
        public void TearDown() => Directory.Delete(dir, true);

        [Test]
        public void CanTakeAnotherPictureInTheSamePlace()
        {
            string file = CaptureHandlers.ResolveOutputPath(Path.Combine(dir, "Assets-old", "Test.PNG"));
            CaptureHandlers.SavePng(file, Png, false, dir);
            byte[] next = (byte[])Png.Clone();
            next[8] = 2;
            CaptureHandlers.SavePng(file, next, false, dir);
            CollectionAssert.AreEqual(next, File.ReadAllBytes(file));
        }

        [Test]
        public void RefusesOtherFilesEvenWithOverwrite()
        {
            string scene = Path.Combine(dir, "Room.unity");
            Assert.Throws<McpHandlerException>(() => CaptureHandlers.ResolveOutputPath(scene));
            string file = Path.Combine(dir, "Room.png");
            File.WriteAllText(file, "original");
            var request = new JObject { ["outputPath"] = file, ["overwrite"] = true };
            var task = CaptureHandlers.CameraCapture(request, new RequestContext("test", "capture", default, null));
            Assert.IsTrue(task.IsFaulted, "Refuse before waiting for the preview.");
            StringAssert.Contains("another file name", task.Exception.InnerException.Message);
            Assert.Throws<McpHandlerException>(() => CaptureHandlers.SavePng(file, Png, true, dir));
            Assert.AreEqual("original", File.ReadAllText(file));
        }

        /// <summary>A full disk, for example. What is left behind would not count as a PNG the next time.</summary>
        [Test]
        public void ASaveThatFailsLeavesNoFile()
        {
            string file = Path.Combine(dir, "Test.png");
            Assert.That(() => CaptureHandlers.SavePng(file, null, false, dir), Throws.Exception);
            CollectionAssert.IsEmpty(Directory.GetFileSystemEntries(dir));
            CaptureHandlers.SavePng(file, Png, false, dir);
            CollectionAssert.AreEqual(new[] { file }, Directory.GetFileSystemEntries(dir));
        }

        [TestCase("Assets")]
        [TestCase("Packages")]
        public void OnlyReplacementNeedsPermissionInProjectFolders(string folder)
        {
            string file = CaptureHandlers.ResolveOutputPath(Path.Combine(dir, folder, "Art", "Test.png"));
            CaptureHandlers.SavePng(file, Png, false, dir);
            var error = Assert.Throws<McpHandlerException>(() => CaptureHandlers.SavePng(file, Png, false, dir));
            StringAssert.Contains("another file name", error.Message);
            StringAssert.Contains("overwrite:true", error.Message);
            CaptureHandlers.SavePng(file, Png, true, dir);
            CollectionAssert.AreEqual(Png, File.ReadAllBytes(file));
        }
    }

    // The picture inside the answer of camera.capture. Clients refuse an answer
    // that is too large, so no picture may exceed the limit.
    public sealed class CapturePreviewTests
    {
        private Texture2D picture;

        [TearDown]
        public void DestroyPicture() => Object.DestroyImmediate(picture);

        [Test]
        public void KeepsShapeOrientationAndColour()
        {
            // red above, blue below; the pixels of a texture start at the bottom
            picture = Picture(1920, 1080, (x, y) => y >= 540 ? Color.red : Color.blue);
            Texture2D seen = Seen(out int chars);
            try
            {
                Assert.AreEqual(1024, seen.width);
                Assert.AreEqual(576, seen.height);
                Color top = seen.GetPixel(500, 500), bottom = seen.GetPixel(500, 70);
                Assert.Greater(top.r - top.b, 0.8f);
                Assert.Greater(bottom.b - bottom.r, 0.8f);
                Assert.Less(chars, 90000);
            }
            finally { Object.DestroyImmediate(seen); }
        }

        [Test]
        public void PictureThatDoesNotCompressIsMadeSmaller()
        {
            System.Random random = new System.Random(1);
            picture = Picture(1600, 1600, (x, y) =>
                new Color((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble()));
            Texture2D seen = Seen(out int chars);
            try
            {
                Assert.LessOrEqual(chars, 90000);
                Assert.AreEqual(seen.width, seen.height);
                Assert.GreaterOrEqual(seen.width, 200);
            }
            finally { Object.DestroyImmediate(seen); }
        }

        [Test]
        public void SmallPictureKeepsItsSize()
        {
            picture = Picture(64, 16, (x, y) => Color.green);
            Texture2D seen = Seen(out _);
            try
            {
                Assert.AreEqual(64, seen.width);
                Assert.AreEqual(16, seen.height);
            }
            finally { Object.DestroyImmediate(seen); }
        }

        private static Texture2D Picture(int width, int height, Func<int, int, Color> colour)
        {
            Texture2D made = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = colour(i % width, i / width);
            made.SetPixels(pixels);
            made.Apply();
            return made;
        }

        /// <summary>The picture as a client gets it.</summary>
        private Texture2D Seen(out int chars)
        {
            JObject preview = JObject.FromObject(CaptureHandlers.Preview(picture));
            string data = (string)preview["data"];
            chars = data.Length;
            Assert.AreEqual("image/jpeg", (string)preview["mimeType"]);
            Texture2D seen = new Texture2D(2, 2);
            Assert.IsTrue(seen.LoadImage(Convert.FromBase64String(data)));
            Assert.AreEqual((int)preview["width"], seen.width);
            Assert.AreEqual((int)preview["height"], seen.height);
            return seen;
        }
    }
}
