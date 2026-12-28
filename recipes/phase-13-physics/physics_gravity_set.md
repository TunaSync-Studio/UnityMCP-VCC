---
name: physics_gravity_set
old_tool: physics_gravity_set
request_type: physicsGravitySet
description: "Read or set the project's gravity."
category: phase-13-physics
tags: [physics, project-settings, gravity]
params:
  - {name: gravity, type: array, required: false, desc: "[x, y, z], e.g. [0, -9.81, 0]; omit to only read it"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var g = args["gravity"]; var before = Physics.gravity;
if (g != null && g.Type != Newtonsoft.Json.Linq.JTokenType.Null)
{
    var a = g as Newtonsoft.Json.Linq.JArray;
    if (a == null || a.Count != 3) return new { success = false, error = "gravity: three numbers, like [0, -9.81, 0]" };
    Physics.gravity = new Vector3((float)a[0], (float)a[1], (float)a[2]);
}
return new { success = true, gravity = new[] { Physics.gravity.x, Physics.gravity.y, Physics.gravity.z }, before = new[] { before.x, before.y, before.z } };
```
