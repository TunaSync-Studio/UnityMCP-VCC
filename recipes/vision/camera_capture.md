---
name: camera_capture
old_tool: camera_capture
request_type: cameraCapture
description: "Save what the game or scene view camera sees as a PNG. The camera_capture tool does more: it frames an object and shows changed poses."
category: vision
tags: [screenshot, camera, render, png]
params:
  - {name: outputPath, type: string, required: false, desc: "PNG file. Default Temp/mcp-cam-capture.png in the project"}
  - {name: overwrite, type: boolean, required: false, desc: "Set true to replace an existing PNG. Not needed in the project's Temp folder."}
  - {name: view, type: string, required: false, desc: "enum: game (main camera, default)|scene (last scene view)"}
  - {name: width, type: number, required: false, desc: "Pixels. Default 1920"}
  - {name: height, type: number, required: false, desc: "Pixels. Default 1080"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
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

string view = (string)args["view"] ?? "game";
if (view != "game" && view != "scene") return new { success = false, error = "view: game or scene" };
Camera cam = view == "scene" ? SceneView.lastActiveSceneView?.camera : Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
if (cam == null) return new { success = false, error = "no camera for the " + view + " view" };
string outputPath = (string)args["outputPath"];
if (string.IsNullOrWhiteSpace(outputPath)) outputPath = "Temp/mcp-cam-capture.png";
return Capture(cam, outputPath, (int?)args["width"] ?? 1920, (int?)args["height"] ?? 1080);
```
