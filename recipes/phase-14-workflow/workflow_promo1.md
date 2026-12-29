---
name: workflow_promo1
old_tool: workflow_promo1
request_type: workflowPromo1
description: "Save what the main camera sees as a 1920x1080 PNG. The camera_capture tool does more: it frames an object and shows changed poses."
category: phase-14-workflow
tags: [camera, screenshot, render, promo]
params:
  - {name: outputPath, type: string, required: false, desc: "PNG file. Default Temp/mcp-promo.png in the project"}
  - {name: overwrite, type: boolean, required: false, desc: "Set true to replace an existing PNG. Not needed in the project's Temp folder."}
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

Camera cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
if (cam == null) return new { success = false, error = "no active camera in the open scenes" };
string outputPath = (string)args["outputPath"];
if (string.IsNullOrWhiteSpace(outputPath)) outputPath = "Temp/mcp-promo.png";
return Capture(cam, outputPath, 1920, 1080);
```
