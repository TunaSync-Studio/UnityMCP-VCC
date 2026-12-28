---
name: physics_interpolation_set
old_tool: physics_interpolation_set
request_type: physicsInterpolationSet
description: "Set the interpolation of an object's Rigidbody."
category: phase-13-physics
tags: [physics, rigidbody, interpolation]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: mode, type: string, required: true, desc: "None, Interpolate or Extrapolate"}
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
var body = go.GetComponent<Rigidbody>();
if (body == null) return new { success = false, error = go.name + " has no Rigidbody" };
if (!Enum.TryParse<RigidbodyInterpolation>((string)args["mode"], true, out var mode) || !Enum.IsDefined(typeof(RigidbodyInterpolation), mode)) return new { success = false, error = "mode: None, Interpolate or Extrapolate" };
string before = body.interpolation.ToString(); Undo.RecordObject(body, "MCP interpolation"); body.interpolation = mode;
return new { success = true, target = go.name, mode = body.interpolation.ToString(), before };
```
