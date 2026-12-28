using System;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TunaSync.UnityMCP.Editor.Tests
{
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
