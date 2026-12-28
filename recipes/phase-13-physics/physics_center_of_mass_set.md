---
name: physics_center_of_mass_set
old_tool: physics_center_of_mass_set
request_type: physicsCenterOfMassSet
description: "Set the centre of mass of an object's Rigidbody, in local coordinates."
category: phase-13-physics
tags: [physics, rigidbody, center-of-mass]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: center, type: array, required: true, desc: "[x, y, z]"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
// --- injected helper shims (from Phase20RealHandler.cs) ---
Dictionary<string, object> Args() { try { return args.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>(); } catch { return new Dictionary<string, object>(); } }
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
try { var a = Args(); var go = Resolve(GetS(a, "targetName")); var arr = a.TryGetValue("center", out var cv) ? cv as Newtonsoft.Json.Linq.JArray : null; if (go == null) { return new { success = false, error = "targetName required, or select an object" };  } var rb = go.GetComponent<Rigidbody>(); if (rb == null || arr == null || arr.Count != 3) { return new { success = false, error = "Rigidbody + center[x,y,z] required" };  } Undo.RecordObject(rb, "MCP COM"); rb.centerOfMass = new Vector3(arr[0].ToObject<float>(), arr[1].ToObject<float>(), arr[2].ToObject<float>()); return new { success = true, centerOfMass = new[] { rb.centerOfMass.x, rb.centerOfMass.y, rb.centerOfMass.z } }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
