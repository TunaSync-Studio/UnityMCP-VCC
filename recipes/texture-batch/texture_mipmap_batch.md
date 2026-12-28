---
name: texture_mipmap_batch
old_tool: texture_mipmap_batch
request_type: textureMipmapBatch
description: "Turn the mipmaps of all textures in a folder on or off and reimport those that change."
category: texture-batch
tags: [unity, texture, mipmap]
params:
  - {name: folder, type: string, required: true, desc: "e.g. Assets/MyAvatar - every texture in it is changed"}
  - {name: mipmapEnabled, type: boolean, required: true, desc: "true = on, false = off"}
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
bool? value = (bool?)args["mipmapEnabled"]; if (value == null) return new { success = false, error = "mipmapEnabled required: true or false" };
var todo = importers.Where(i => i.mipmapEnabled != value.Value).ToList();
try { AssetDatabase.StartAssetEditing(); foreach (var i in todo) { i.mipmapEnabled = value.Value; i.SaveAndReimport(); } } finally { AssetDatabase.StopAssetEditing(); }
return new { success = true, folder, mipmapEnabled = value.Value, changed = todo.Count, already = importers.Count - todo.Count };
```
