---
name: navmesh_obstacle_setup
old_tool: navmesh_obstacle_setup
request_type: navMeshObstacleSetup
description: "Add NavMeshObstacle component to target."
category: navigation
tags: [unity, navmesh, obstacle]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEngine.AI
// --- injected helper shims (from UILayoutNavMeshHandler.cs) ---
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
    var go = Resolve(argd?.TryGetValue("targetName", out var tn) == true ? tn?.ToString() : null);
    if (go == null) { return new { success = false, error = "targetName required, or select an object" };  }
    if (go.GetComponent<NavMeshObstacle>() == null) Undo.AddComponent<NavMeshObstacle>(go);
    return new { success = true, target = go.name };
}
catch (Exception e) { return new { success = false, error = e.Message }; }
```
