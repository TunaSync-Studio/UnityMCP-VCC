---
name: asset_batch_import_f_b_x
old_tool: asset_batch_import_f_b_x
request_type: assetBatchImportFBX
description: "Reimport every .fbx below a folder with its current import settings."
category: phase-13-asset
tags: [asset, fbx, model, reimport, batch]
params:
  - {name: folder, type: string, required: true, desc: "e.g. Assets/Models"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string folder = ((string)args["folder"])?.TrimEnd('/');
if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder)) return new { success = false, error = "folder required: an existing one, like Assets/Models" };
var paths = AssetDatabase.FindAssets("t:Model", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)).ToList();
foreach (var path in paths) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
return new { success = true, folder, reimported = paths.Count };
```
