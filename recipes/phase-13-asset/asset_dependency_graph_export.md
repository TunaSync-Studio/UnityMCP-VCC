---
name: asset_dependency_graph_export
old_tool: asset_dependency_graph_export
request_type: assetDependencyGraphExport
description: "Write everything an asset depends on, directly or not, with file sizes to a JSON file."
category: phase-13-asset
tags: [asset, dependency, export, json, size]
params:
  - {name: assetPath, type: string, required: true, desc: "Asset path, for example of a scene or prefab"}
  - {name: outputPath, type: string, required: true, desc: "JSON file to write"}
  - {name: overwrite, type: boolean, required: false, desc: "Replace an existing file. Default false"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string assetPath = (string)args["assetPath"], outputPath = (string)args["outputPath"];
if (string.IsNullOrEmpty(assetPath) || AssetDatabase.LoadMainAssetAtPath(assetPath) == null) return new { success = false, error = "assetPath: no asset at '" + assetPath + "'" };
if (string.IsNullOrEmpty(outputPath)) return new { success = false, error = "outputPath required" };
if (File.Exists(outputPath) && !((bool?)args["overwrite"] ?? false)) return new { success = false, error = outputPath + " exists already; give another name or overwrite: true" };
var files = AssetDatabase.GetDependencies(assetPath, true).Where(p => p != assetPath)
    .Select(p => (path: p, file: FileUtil.GetPhysicalPath(p))) // files of a package may lie in Library/PackageCache
    .Select(p => new { p.path, sizeBytes = File.Exists(p.file) ? new FileInfo(p.file).Length : 0L }).OrderByDescending(f => f.sizeBytes).ToList();
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
File.WriteAllText(outputPath, JsonConvert.SerializeObject(new { root = assetPath, totalDependencies = files.Count, totalBytes = files.Sum(f => f.sizeBytes), dependencies = files }, Formatting.Indented));
return new { success = true, outputPath, totalDependencies = files.Count, totalBytes = files.Sum(f => f.sizeBytes) };
```
