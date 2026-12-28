---
name: physics_collision_detection_mode
old_tool: physics_collision_detection_mode
request_type: physicsCollisionDetectionMode
description: "Set how an object's Rigidbody detects collisions."
category: phase-13-physics
tags: [physics, rigidbody, collision-detection]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: mode, type: string, required: true, desc: "Discrete, Continuous, ContinuousDynamic or ContinuousSpeculative"}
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
if (!Enum.TryParse<CollisionDetectionMode>((string)args["mode"], true, out var mode) || !Enum.IsDefined(typeof(CollisionDetectionMode), mode)) return new { success = false, error = "mode: Discrete, Continuous, ContinuousDynamic or ContinuousSpeculative" };
string before = body.collisionDetectionMode.ToString(); Undo.RecordObject(body, "MCP collisionDetectionMode"); body.collisionDetectionMode = mode;
return new { success = true, target = go.name, mode = body.collisionDetectionMode.ToString(), before };
```
