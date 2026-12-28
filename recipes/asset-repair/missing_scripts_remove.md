---
name: missing_scripts_remove
old_tool: ""
request_type: ""
description: "Find the lost scripts (missing scripts, The referenced script is missing) on the objects of the open scenes, or of one object and everything below it, and remove them with fix: true. Undo brings them back."
category: asset-repair
tags: [missing-script, lost, component, cleanup, repair, scene, avatar]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active object, e.g. the avatar; empty = everything in the open scenes"}
  - {name: fix, type: boolean, required: false, desc: "true = remove them; default false = only list them"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
string target = (string)args["targetName"]; bool fix = (bool?)args["fix"] ?? false;
var roots = string.IsNullOrEmpty(target) ? Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i)).Where(s => s.isLoaded && (!s.isSubScene || s.path.StartsWith("Assets/"))).SelectMany(s => s.GetRootGameObjects()).ToArray() : new[] { Resolve(target) };
int Lost(GameObject g) => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g);
var found = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => (go: t.gameObject, at: At(t), count: Lost(t.gameObject))).Where(x => x.count > 0).ToArray();
// Undo forgets a lost script when only its object is registered: it takes the hierarchy, once for objects in one another
if (fix) foreach (var x in found.Where(x => !found.Any(y => y.go != x.go && x.go.transform.IsChildOf(y.go.transform)))) Undo.RegisterFullObjectHierarchyUndo(x.go, "MCP remove missing scripts");
if (fix) foreach (var x in found) { GameObjectUtility.RemoveMonoBehavioursWithMissingScript(x.go); EditorUtility.SetDirty(x.go); }
var left = fix ? found.Where(x => Lost(x.go) > 0).ToArray() : found;
var prefabs = left.Select(x => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(x.go)).Where(p => !string.IsNullOrEmpty(p)).Distinct().ToArray();
return new { success = true, missingScripts = found.Sum(x => x.count), removed = fix ? found.Sum(x => x.count) - left.Sum(x => Lost(x.go)) : 0, objects = found.Take(100).Select(x => new { x.at, x.count }).ToArray(), stillThere = fix ? left.Select(x => x.at).Take(100).ToArray() : null, inPrefabs = prefabs, note = found.Length == 0 ? null : (prefabs.Length > 0 ? "Those of a prefab are taken out in the prefab itself: recipe unity_yaml_repair {filePath, repair: true}. " : "") + "A script is often lost because its package is not in the project: with the package back the component works again" };
```
