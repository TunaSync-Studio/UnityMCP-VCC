---
name: texture_compress_quest
old_tool: texture_compress_quest
request_type: textureCompressQuest
description: "Set the largest size of all textures in a folder: for Android or iOS together with the format, to get an avatar or world under the mobile limits, or for PC, to save video memory (VRAM) and download size. Smaller textures are never made larger."
category: texture
tags: [unity, texture, quest, android, astc, pc, vram, size, reduce]
params:
  - {name: folderFilter, type: string, required: true, desc: "e.g. Assets/MyAvatar - every texture in it is changed"}
  - {name: maxSize, type: integer, required: false, desc: "Largest side in pixels, a power of two; default 1024"}
  - {name: format, type: string, required: false, desc: "Android and iOS: name of a TextureImporterFormat, default ASTC_6x6; ASTC_8x8 is smaller, ASTC_4x4 better"}
  - {name: platform, type: string, required: false, desc: "enum: android|ios|both|pc - default android; both = the two mobile ones, whose PC settings stay. pc also counts for a platform without settings of its own"}
kind: recipe
sync: job
requires: []
qa: clean
---
```csharp
string folder = ((string)args["folderFilter"])?.TrimEnd('/');
if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder)) return new { success = false, error = "folderFilter required: an existing folder. Every texture in it is changed (Assets = all of them)" };
var importers = AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(p => AssetDatabase.IsOpenForEdit(p)).Select(p => AssetImporter.GetAtPath(p) as TextureImporter).Where(i => i != null).ToList();
if (importers.Count == 0) return new { success = false, error = "no texture files that can be changed in " + folder };
int maxSize = (int?)args["maxSize"] ?? 1024; string formatName = (string)args["format"] ?? "ASTC_6x6", platform = (string)args["platform"] ?? "android"; bool pc = platform == "pc";
if (pc && args["format"] != null) return new { success = false, error = "format is for android and ios: on PC the textures keep theirs" };
if (maxSize < 32 || maxSize > 8192 || !Mathf.IsPowerOfTwo(maxSize)) return new { success = false, error = "maxSize: a power of two from 32 to 8192" };
if (!Enum.TryParse<TextureImporterFormat>(formatName, true, out var format) || !Enum.IsDefined(typeof(TextureImporterFormat), format)) return new { success = false, error = "format: Automatic, " + string.Join(", ", Enum.GetNames(typeof(TextureImporterFormat)).Where(n => System.Text.RegularExpressions.Regex.IsMatch(n, @"^ASTC_\d+x\d+$"))) };
var names = platform == "android" ? new[] { "Android" } : platform == "ios" ? new[] { "iPhone" } : platform == "both" ? new[] { "Android", "iPhone" } : pc ? new string[0] : null; if (names == null) return new { success = false, error = "platform: android, ios, both or pc" };
int changed = 0;
try
{
    AssetDatabase.StartAssetEditing();
    foreach (var i in importers)
    {
        bool other = false; var own = pc ? i.GetPlatformTextureSettings("Standalone") : null;
        if (pc && own.overridden && own.maxTextureSize > maxSize) { own.maxTextureSize = maxSize; i.SetPlatformTextureSettings(own); other = true; }
        if (pc && !own.overridden && i.maxTextureSize > maxSize) { i.maxTextureSize = maxSize; other = true; }
        foreach (var name in names)
        {
            var s = i.GetPlatformTextureSettings(name); int size = Mathf.Min(s.overridden ? s.maxTextureSize : i.maxTextureSize, maxSize);
            if (s.overridden && s.maxTextureSize == size && s.format == format) continue;
            s.overridden = true; s.maxTextureSize = size; s.format = format; i.SetPlatformTextureSettings(s); other = true;
        }
        if (other) { i.SaveAndReimport(); changed++; }
    }
}
finally { AssetDatabase.StopAssetEditing(); }
return new { success = true, folder, platform, maxSize, format = pc ? null : format.ToString(), changed, already = importers.Count - changed };
```
