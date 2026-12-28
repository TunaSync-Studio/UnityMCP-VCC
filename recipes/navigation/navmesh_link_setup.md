---
name: navmesh_link_setup
old_tool: navmesh_link_setup
request_type: navMeshLinkSetup
description: "Add a NavMeshLink to a GameObject. Needs the package com.unity.ai.navigation."
category: navigation
tags: [unity, navmesh, link]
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
var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Unity.AI.Navigation.NavMeshLink")).FirstOrDefault(t => t != null);
if (type == null) return new { success = false, error = "the package com.unity.ai.navigation is not in this project" };
var go = Resolve((string)args["targetName"]);
if (go == null) return new { success = false, error = "targetName required, or select an object" };
bool had = go.GetComponent(type) != null; if (!had) Undo.AddComponent(go, type);
return new { success = true, target = go.name, added = !had };
```
