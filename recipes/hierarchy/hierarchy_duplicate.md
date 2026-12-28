---
name: hierarchy_duplicate
old_tool: hierarchy_duplicate
request_type: hierarchyDuplicate
description: "Duplicate a GameObject next to itself, like Ctrl+D: prefab instances stay linked. The copy is selected afterwards."
category: hierarchy
tags: [hierarchy, duplicate, copy]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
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
var go = Resolve((string)args["targetName"]);
if (go == null) return new { success = false, error = "targetName required, or select an object" };
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
Selection.activeGameObject = go; Unsupported.DuplicateGameObjectsUsingPasteboard();
var copy = Selection.activeGameObject;
if (copy == null || copy == go) return new { success = false, error = "Unity did not duplicate " + go.name };
return new { success = true, source = At(go.transform), copy = At(copy.transform), prefab = PrefabUtility.IsPartOfPrefabInstance(copy) ? PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(copy) : null };
```
