---
name: unitypackage_export
old_tool: ""
request_type: ""
description: "Write folders or assets into a .unitypackage: to hand them over or sell them, or as a backup before changes. Says which packages the receiver needs and which files outside of the folder are used. Unity saves unsaved assets first, but not scenes."
category: asset-publish
tags: [unitypackage, export, backup, copy, share, booth, distribute]
params:
  - {name: paths, type: array, required: true, desc: "Folders or files in Assets/, e.g. [Assets/MyAvatar]"}
  - {name: outputPath, type: string, required: false, desc: "New .unitypackage file; default UnityMcpBackup/ in the project folder, with date and time"}
  - {name: includeDependencies, type: boolean, required: false, desc: "true = also everything in Assets/ that these files use; default false"}
kind: recipe
sync: job
requires: []
qa: clean
---
```csharp
var paths = (args["paths"] as Newtonsoft.Json.Linq.JArray)?.Select(x => ((string)x ?? "").Replace('\\', '/').TrimEnd('/')).Distinct().ToArray() ?? new string[0]; bool all = (bool?)args["includeDependencies"] ?? false;
var wrong = paths.Where(p => p != "Assets" && !p.StartsWith("Assets/") || !AssetDatabase.IsValidFolder(p) && AssetDatabase.LoadMainAssetAtPath(p) == null).ToArray();
if (paths.Length == 0 || wrong.Length > 0) return new { success = false, error = paths.Length == 0 ? "paths required, e.g. [Assets/MyAvatar]" : "not in Assets/: " + string.Join(", ", wrong) };
string file = (string)args["outputPath"]; if (string.IsNullOrEmpty(file)) file = "UnityMcpBackup/" + paths[0].Split('/').Last() + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".unitypackage";
if (!file.EndsWith(".unitypackage") || File.Exists(file)) return new { success = false, error = "outputPath: a new file that ends in .unitypackage" };
var inside = paths.SelectMany(p => AssetDatabase.IsValidFolder(p) ? AssetDatabase.FindAssets("", new[] { p }).Select(AssetDatabase.GUIDToAssetPath) : new[] { p }).Where(p => !AssetDatabase.IsValidFolder(p)).Distinct().ToArray();
var outside = AssetDatabase.GetDependencies(inside, true).Except(inside).ToArray(); var more = outside.Where(p => p.StartsWith("Assets/")).OrderBy(p => p).ToArray();
var packages = outside.Where(p => p.StartsWith("Packages/")).Select(p => p.Split('/')[1]).Distinct().OrderBy(p => p).ToArray();
var changed = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i)).Where(s => s.isDirty && (inside.Contains(s.path) || all && more.Contains(s.path))).Select(s => s.path).ToArray();
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
AssetDatabase.ExportPackage(all ? paths.Concat(more).ToArray() : paths, file, ExportPackageOptions.Recurse);
if (!File.Exists(file)) return new { success = false, error = "Unity wrote no file; get_logs {level: error} may say why" };
return new { success = true, file = Path.GetFullPath(file).Replace('\\', '/'), sizeMB = Math.Round(new FileInfo(file).Length / 1048576.0, 1), assets = inside.Length + (all ? more.Length : 0), needsPackages = packages, usedButNotInside = all ? null : more.Take(50).ToArray(), usedButNotInsideCount = all ? 0 : more.Length, unsavedScenes = changed, note = changed.Length > 0 ? "these scenes have changes that are not saved: the package has them as they were saved last" : null, restore = "AssetDatabase.ImportPackage(file, false), or open the file with Unity: files that are there get the old content again, newer files stay" };
```
