---
name: assetdatabase_move
old_tool: assetdatabase_move
request_type: assetDatabaseMove
description: "Move or rename one asset or folder; everything that uses it keeps working. Missing folders are created."
category: asset
tags: [unity, asset, move]
params:
  - {name: fromPath, type: string, required: true, desc: "e.g. Assets/Old/Skin.mat"}
  - {name: toPath, type: string, required: true, desc: "New path with the file name, e.g. Assets/New/Skin.mat"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

string fromPath = ((string)args["fromPath"])?.Replace('\\', '/'), toPath = ((string)args["toPath"])?.Replace('\\', '/');
if (string.IsNullOrEmpty(fromPath) || AssetDatabase.LoadMainAssetAtPath(fromPath) == null) return new { success = false, error = "fromPath: no asset at '" + fromPath + "'" };
if (string.IsNullOrEmpty(toPath) || !toPath.StartsWith("Assets/")) return new { success = false, error = "toPath required: a path in Assets/ with the new file name" };
if (AssetDatabase.IsValidFolder(toPath) || File.Exists(toPath)) return new { success = false, error = toPath + " exists already; toPath is the new path of the asset itself, with its file name" };
void Ensure(string f) { if (AssetDatabase.IsValidFolder(f)) return; string up = Path.GetDirectoryName(f).Replace('\\', '/'); Ensure(up); AssetDatabase.CreateFolder(up, Path.GetFileName(f)); }
Ensure(Path.GetDirectoryName(toPath).Replace('\\', '/'));
var problem = AssetDatabase.MoveAsset(fromPath, toPath);
if (!string.IsNullOrEmpty(problem)) return new { success = false, error = problem };
AssetDatabase.SaveAssetIfDirty(AssetDatabase.GUIDFromAssetPath(toPath)); // the name inside the file has changed as well
return new { success = true, fromPath, toPath };
```
