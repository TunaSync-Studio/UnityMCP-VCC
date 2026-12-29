---
name: asset_orphan_finder
old_tool: asset_orphan_finder
request_type: assetOrphanFinder
description: "List assets in a folder that nothing uses, starting from the open scenes (as they are in the editor, also before they are saved) or from the scenes and prefabs you name. Scripts and everything in Editor or Resources folders are left out; assets that are only loaded by name look unused too."
category: audit
tags: [asset, unused, orphan, cleanup, find]
params:
  - {name: folder, type: string, required: false, desc: "Where to look, default Assets"}
  - {name: roots, type: array, required: false, desc: "Scenes and prefabs that count as used, e.g. Assets/MyAvatar/Avatar.prefab; default the open scenes"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string folder = (string)args["folder"]; folder = string.IsNullOrWhiteSpace(folder) ? "Assets" : folder.TrimEnd('/');
if (!AssetDatabase.IsValidFolder(folder)) return new { success = false, error = "folder: there is no folder '" + folder + "'" };
var given = (args["roots"] as Newtonsoft.Json.Linq.JArray)?.Select(x => (string)x).ToArray();
var open = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i)).Where(s => s.isLoaded && (!s.isSubScene || s.path.StartsWith("Assets/"))).ToArray(); // not the scene that a package keeps open for itself
var roots = given ?? open.Select(s => s.path).Where(p => p != "").ToArray();
var missing = roots.Where(p => AssetDatabase.LoadMainAssetAtPath(p) == null).ToArray(); if (missing.Length > 0) return new { success = false, error = "no asset at " + string.Join(", ", missing) };
var used = new HashSet<string>(AssetDatabase.GetDependencies(roots, true));
// The file of a scene does not know what was changed in the editor since it was saved.
var unsaved = open.Where(s => (s.isDirty || s.path == "") && (given == null || given.Contains(s.path))).ToArray();
// Scene roots omit the skybox and lighting data. Changing the active scene would run editor callbacks.
var other = unsaved.Where(s => s.isDirty && s != SceneManager.GetActiveScene()).Select(s => s.path == "" ? "(never saved)" : s.path).ToArray();
var objects = unsaved.SelectMany(s => s.GetRootGameObjects()).ToArray();
var held = EditorUtility.CollectDependencies(objects).Select(o => AssetDatabase.GetAssetPath(o)).Concat(objects.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Select(t => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject)));
if (unsaved.Contains(SceneManager.GetActiveScene())) held = held.Append(AssetDatabase.GetAssetPath(RenderSettings.skybox)).Append(AssetDatabase.GetAssetPath(Lightmapping.lightingDataAsset));
var inEditor = held.Where(p => p != null && (p.StartsWith("Assets/") || p.StartsWith("Packages/"))).Distinct().ToArray(); used.UnionWith(inEditor); used.UnionWith(AssetDatabase.GetDependencies(inEditor, true));
if (given == null && !used.Any(p => p.StartsWith("Assets/") && !roots.Contains(p))) return new { success = false, error = "the open scenes use nothing in Assets/, so everything would look unused. Open the scene with your work, or give roots" };
var skip = new System.Text.RegularExpressions.Regex(@"/(Editor|Resources|Editor Default Resources|Gizmos|StreamingAssets)/|\.(cs|asmdef|asmref|dll|unity|md|txt|pdf)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
var unused = AssetDatabase.FindAssets("", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(p => !AssetDatabase.IsValidFolder(p) && !used.Contains(p) && !skip.IsMatch(p) && File.Exists(p))
    .Select(p => new { path = p, sizeKB = new FileInfo(p).Length / 1024 }).OrderByDescending(f => f.sizeKB).ToList();
return new { success = true, folder, roots, unsavedScenes = unsaved.Length > 0 ? unsaved.Select(s => s.path == "" ? "(never saved)" : s.path).ToArray() : null, unusedCount = unused.Count, unusedMB = unused.Sum(f => f.sizeKB) / 1024, largest = unused.Take(200).ToArray(),
    incomplete = other.Length > 0, warning = other.Length == 0 ? null : "Unsaved lighting in " + string.Join(", ", other) + " can make assets in use look unused. Make each scene active and check again before deleting anything.",
    note = "Look at each one before deleting it: other scenes, prefabs and avatars may use it." };
```
