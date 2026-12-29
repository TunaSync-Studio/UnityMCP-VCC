---
name: vrc_avatar_thumbnail
old_tool: vrc_avatar_thumbnail
request_type: vrcAvatarThumbnail
description: "Save a camera view as a PNG in the size of a VRChat thumbnail (1200x900), for vrc_upload or the SDK panel. Right after a change to an avatar with Modular Avatar or another NDMF tool take the tool camera_capture with width 1200 and height 900: it waits until NDMF has drawn the change."
category: vrchat-vision
tags: [vrchat, avatar, world, thumbnail, screenshot, png]
params:
  - {name: outputPath, type: string, required: false, desc: "PNG file. Default: a new file Temp/mcp-avatar-thumb-<number>.png in the project"}
  - {name: overwrite, type: boolean, required: false, desc: "Set true to replace an existing PNG. Not needed in the project's Temp folder."}
  - {name: sourceCamera, type: string, required: false, desc: "Name of an active camera object. Default: the main camera"}
  - {name: width, type: number, required: false, desc: "Pixels. Default 1200"}
  - {name: height, type: number, required: false, desc: "Pixels. Default 900"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
GameObject Named(string n)
{
    if (string.IsNullOrEmpty(n)) return null;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
object Capture(Camera cam, string outputPath, int width, int height)
{
    int max = SystemInfo.maxTextureSize;
    if (width < 1 || height < 1 || width > max || height > max) return new { success = false, error = "width and height: 1 to " + max };
    outputPath = Path.GetFullPath(outputPath); bool exists = File.Exists(outputPath);
    bool Inside(string dir) => outputPath.StartsWith(Path.GetFullPath(dir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    if (!outputPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return new { success = false, error = "Choose a .png file." };
    if (exists) using (var file = File.OpenRead(outputPath)) if (new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }.Any(b => file.ReadByte() != b)) return new { success = false, error = "This is not a PNG. Choose another name." };
    if (exists && !Inside("Temp") && !(args["overwrite"] is JValue { Value: true })) return new { success = false, error = outputPath + " exists already; give another name or overwrite: true" };
    Directory.CreateDirectory(Path.GetDirectoryName(outputPath));
    var target = new RenderTexture(width, height, 24) { antiAliasing = 4 };
    var image = new Texture2D(width, height, TextureFormat.RGB24, false);
    var targetBefore = cam.targetTexture;
    var activeBefore = RenderTexture.active;
    try
    {
        cam.targetTexture = target;
        cam.Render();
        RenderTexture.active = target;
        image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        image.Apply();
        byte[] png = image.EncodeToPNG();
        File.WriteAllBytes(outputPath, png);
        return new { success = true, outputPath, cameraName = cam.name, width, height, bytes = png.Length };
    }
    finally
    {
        cam.targetTexture = targetBefore;
        RenderTexture.active = activeBefore;
        UnityEngine.Object.DestroyImmediate(target);
        UnityEngine.Object.DestroyImmediate(image);
    }
}

string sourceCamera = (string)args["sourceCamera"];
Camera cam = sourceCamera != null ? Named(sourceCamera)?.GetComponent<Camera>() : Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
if (cam == null) return new { success = false, error = sourceCamera != null ? "no active camera object named '" + sourceCamera + "'" : "no active camera in the open scenes" };
string outputPath = (string)args["outputPath"];
for (int n = 1; string.IsNullOrWhiteSpace(outputPath); n++) if (!File.Exists("Temp/mcp-avatar-thumb-" + n + ".png")) outputPath = "Temp/mcp-avatar-thumb-" + n + ".png";
return Capture(cam, outputPath, (int?)args["width"] ?? 1200, (int?)args["height"] ?? 900);
```
