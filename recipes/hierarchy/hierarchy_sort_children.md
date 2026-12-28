---
name: hierarchy_sort_children
old_tool: hierarchy_sort_children
request_type: hierarchySortChildren
description: "Sort root's direct children alphabetically by name (case-insensitive)."
category: hierarchy
tags: [unity, hierarchy, sort]
params:
  - {name: rootName, type: string, required: false, desc: "Name or path of an active GameObject whose direct children are sorted; empty = the selected one"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// --- injected helper shims (from HierarchyOpsHandler.cs) ---
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
// --- end shims ---
try
{
    var argd = args.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>();
    var root = Resolve(argd?.TryGetValue("rootName", out var rn) == true ? rn?.ToString() : null);
    if (root == null) { return new { success = false, error = "rootName required, or select an object" };  }

    var children = new List<Transform>();
    for (int i = 0; i < root.transform.childCount; i++) children.Add(root.transform.GetChild(i));
    children.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
    for (int i = 0; i < children.Count; i++) { Undo.SetTransformParent(children[i], root.transform, "MCP sort"); children[i].SetSiblingIndex(i); }

    return new { success = true, root = root.name, sortedCount = children.Count };
}
catch (Exception e) { return new { success = false, error = e.Message }; }
```
