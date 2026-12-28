---
name: physics_physics_auto_sync
old_tool: physics_physics_auto_sync
request_type: physicsPhysicsAutoSync
description: "Read or set whether physics sees moved Transforms at once (Auto Sync Transforms) in this project."
category: phase-13-physics
tags: [physics, project-settings, transform, sync]
params:
  - {name: value, type: boolean, required: false, desc: "true or false; omit to only read it"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
bool before = Physics.autoSyncTransforms; bool? value = (bool?)args["value"];
if (value != null) Physics.autoSyncTransforms = value.Value;
return new { success = true, autoSyncTransforms = Physics.autoSyncTransforms, before };
```
