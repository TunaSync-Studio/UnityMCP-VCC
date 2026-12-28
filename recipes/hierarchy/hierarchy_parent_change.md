---
name: hierarchy_parent_change
old_tool: hierarchy_parent_change
request_type: hierarchyParentChange
description: "Give a GameObject another parent, or move it to the top of the scene. It keeps its place in the world."
category: hierarchy
tags: [unity, hierarchy, parent]
params:
  - {name: childName, type: string, required: true, desc: "Name or path of the active object to move"}
  - {name: newParentName, type: string, required: false, desc: "Name or path of the active new parent; empty = the top of the scene"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
GameObject Named(string n)
{
    if (string.IsNullOrEmpty(n)) return null;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
string childName = (string)args["childName"], parentName = (string)args["newParentName"];
var child = Named(childName);
if (child == null) return new { success = false, error = "childName required" };
var parent = Named(parentName);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var to = parent != null ? parent.transform : null; string before = At(child.transform);
if (to != null && to.IsChildOf(child.transform)) return new { success = false, error = "the new parent is the object itself or below it" };
if (child.transform.parent != to) Undo.SetTransformParent(child.transform, to, "MCP parent change");
bool moved = child.transform.parent == to; // Unity refuses to move an object out of a prefab instance and only logs it
return new { success = moved, error = moved ? null : "Unity did not move it: it belongs to a prefab instance (" + PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(child) + "). Unpack the prefab first, or change the prefab itself", before, path = At(child.transform) };
```
