---
name: physics_angular_drag_set
old_tool: physics_angular_drag_set
request_type: physicsAngularDragSet
description: "Set the angular drag of an object's Rigidbody (angular damping in Unity 6)."
category: phase-13-physics
tags: [physics, rigidbody, angular-drag, damping]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: value, type: number, required: false, desc: "default 0"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
// --- injected helper shims (from Phase20RealHandler.cs) ---
Dictionary<string, object> Args() { try { return args.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>(); } catch { return new Dictionary<string, object>(); } }
float GetF(Dictionary<string, object> a, string k, float def = 0) { var s = GetS(a, k); if (s != null && float.TryParse(s, out var f)) return f; return def; }
string GetS(Dictionary<string, object> a, string k) { if (a != null && a.TryGetValue(k, out var v) && v != null) return v.ToString(); return null; }
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
// --- end shims ---
try { var a = Args(); var go = Resolve(GetS(a, "targetName")); var v = GetF(a, "value"); if (go == null) { return new { success = false, error = "targetName required, or select an object" };  } var rb = go.GetComponent<Rigidbody>(); if (rb == null) { return new { success = false, error = "no Rigidbody" };  } Undo.RecordObject(rb, "MCP angular drag");
// Unity 6 renamed Rigidbody.angularDrag to angularDamping.
#if UNITY_6000_0_OR_NEWER
rb.angularDamping = v; return new { success = true, angularDrag = rb.angularDamping };
#else
rb.angularDrag = v; return new { success = true, angularDrag = rb.angularDrag };
#endif
} catch (Exception e) { return new { success = false, error = e.Message }; }
```
