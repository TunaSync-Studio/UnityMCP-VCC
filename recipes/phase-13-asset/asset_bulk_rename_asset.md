---
name: asset_bulk_rename_asset
old_tool: asset_bulk_rename_asset
request_type: assetBulkRenameAsset
description: "Replace a text in the names of all assets and folders below a folder."
category: phase-13-asset
tags: [asset, rename, replace, batch, files]
params:
  - {name: folder, type: string, required: true, desc: "e.g. Assets/Textures"}
  - {name: find, type: string, required: true, desc: "Text to replace (case-sensitive)"}
  - {name: replace, type: string, required: false, desc: "default: remove the text"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

string folder = ((string)args["folder"])?.TrimEnd('/'), find = (string)args["find"], replace = (string)args["replace"] ?? "";
if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder)) return new { success = false, error = "folder required: an existing one, like Assets/Textures" };
if (string.IsNullOrEmpty(find)) return new { success = false, error = "find required: the text to replace" };
int renamed = 0; var failed = new List<string>();
// deepest first, so that a renamed folder does not change the paths that are still to come
foreach (var path in AssetDatabase.FindAssets("", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderByDescending(p => p.Length))
{
    var name = AssetDatabase.IsValidFolder(path) ? Path.GetFileName(path) : Path.GetFileNameWithoutExtension(path);
    if (!name.Contains(find)) continue;
    var guid = AssetDatabase.GUIDFromAssetPath(path); var problem = AssetDatabase.RenameAsset(path, name.Replace(find, replace));
    if (string.IsNullOrEmpty(problem)) { renamed++; AssetDatabase.SaveAssetIfDirty(guid); } else failed.Add(path + ": " + problem);
}
return new { success = failed.Count == 0, folder, find, replace, renamed, failed };
```
