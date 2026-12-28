---
name: rigidbody_batch_set
old_tool: rigidbody_batch_set
request_type: rigidbodyBatchSet
description: "Set Is Kinematic, Use Gravity or the mass of every Rigidbody below an object. What you leave out stays as it is."
category: physics
tags: [unity, rigidbody, physics]
params:
  - {name: rootName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: kinematic, type: boolean, required: false, desc: "Is Kinematic; empty = unchanged"}
  - {name: useGravity, type: boolean, required: false, desc: "Use Gravity; empty = unchanged"}
  - {name: mass, type: number, required: false, desc: "Kilograms; empty = unchanged"}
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
var root = Resolve((string)args["rootName"]); bool? kinematic = (bool?)args["kinematic"], gravity = (bool?)args["useGravity"]; float? mass = (float?)args["mass"];
if (root == null) return new { success = false, error = "rootName required, or select an object" };
if (kinematic == null && gravity == null && mass == null) return new { success = false, error = "nothing to set: give kinematic, useGravity or mass" };
if (mass <= 0f) return new { success = false, error = "mass must be larger than 0" };
var bodies = root.GetComponentsInChildren<Rigidbody>(true);
foreach (var body in bodies) { Undo.RecordObject(body, "MCP rigidbodies"); if (kinematic != null) body.isKinematic = kinematic.Value; if (gravity != null) body.useGravity = gravity.Value; if (mass != null) body.mass = mass.Value; }
return new { success = bodies.Length > 0, error = bodies.Length > 0 ? null : "no Rigidbody below " + root.name, root = root.name, affected = bodies.Length };
```
