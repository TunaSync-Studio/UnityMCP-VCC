---
name: texture_format_batch
old_tool: texture_format_batch
request_type: textureFormatBatch
description: "Turn crunch compression of all textures in a folder on or off and reimport those that change. Crunch makes the download smaller, not the size in memory."
category: texture-batch
tags: [unity, texture, crunch]
params:
  - {name: folder, type: string, required: true, desc: "e.g. Assets/MyAvatar - every texture in it is changed"}
  - {name: crunchCompression, type: boolean, required: true, desc: "true = on, false = off"}
kind: recipe
sync: job
requires: []
qa: clean
---
```csharp
string folder = ((string)args["folder"])?.TrimEnd('/');
if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder)) return new { success = false, error = "folder required: an existing folder. Every texture in it is changed (Assets = all of them)" };
var importers = AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(p => AssetDatabase.IsOpenForEdit(p)).Select(p => AssetImporter.GetAtPath(p) as TextureImporter).Where(i => i != null).ToList();
if (importers.Count == 0) return new { success = false, error = "no texture files that can be changed in " + folder };
bool? value = (bool?)args["crunchCompression"]; if (value == null) return new { success = false, error = "crunchCompression required: true or false" };
var todo = importers.Where(i => i.crunchedCompression != value.Value).ToList();
try { AssetDatabase.StartAssetEditing(); foreach (var i in todo) { i.crunchedCompression = value.Value; i.SaveAndReimport(); } } finally { AssetDatabase.StopAssetEditing(); }
return new { success = true, folder, crunchCompression = value.Value, changed = todo.Count, already = importers.Count - todo.Count };
```
