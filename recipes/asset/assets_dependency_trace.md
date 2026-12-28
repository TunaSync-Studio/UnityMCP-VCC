---
name: assets_dependency_trace
old_tool: assets_dependency_trace
request_type: assetsDependencyTrace
description: "List what an asset uses: directly, or with everything below. Up to 500 paths."
category: asset
tags: [asset, dependency, uses]
params:
  - {name: assetPath, type: string, required: true, desc: "e.g. Assets/MyAvatar/Avatar.prefab"}
  - {name: recursive, type: boolean, required: false, desc: "true = also what the used assets use; default false = direct ones only"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string assetPath = (string)args["assetPath"]; bool recursive = (bool?)args["recursive"] ?? false;
if (string.IsNullOrEmpty(assetPath) || AssetDatabase.LoadMainAssetAtPath(assetPath) == null) return new { success = false, error = "assetPath: no asset at '" + assetPath + "'" };
var paths = AssetDatabase.GetDependencies(assetPath, recursive).Where(p => p != assetPath).OrderBy(p => p).ToList();
return new { success = true, assetPath, recursive, count = paths.Count, truncated = paths.Count > 500, dependencies = paths.Take(500).ToArray() };
```
