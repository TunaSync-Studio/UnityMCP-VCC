---
name: physics_rigidbody_constraint_set
old_tool: physics_rigidbody_constraint_set
request_type: physicsRigidbodyConstraintSet
description: "Freeze all rotation of an object's Rigidbody, or read its constraints."
category: phase-13-physics
tags: [physics, rigidbody, constraints, freeze]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: freezeAllRotation, type: boolean, required: false, desc: "true = freeze; default false = only read"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
// --- injected helper shims (from Phase19RealHandler.cs) ---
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
    var rb = go.GetComponent<Rigidbody>();
    if (rb == null) { return new { success = false, error = "no Rigidbody" };  }
    bool freezeAllRotation = argd?.TryGetValue("freezeAllRotation", out var far) == true && bool.Parse(far?.ToString() ?? "false");
    Undo.RecordObject(rb, "MCP RB constraint");
    if (freezeAllRotation) rb.constraints |= RigidbodyConstraints.FreezeRotation;
    return new { success = true, target = go.name, constraints = rb.constraints.ToString() };
}
catch (Exception e) { return new { success = false, error = e.Message }; }
```
