---
name: build_target_architecture_set
old_tool: build_target_architecture_set
request_type: buildTargetArchitectureSet
description: "Read the active build target. Does not change it."
category: phase-13-build
tags: [build, target, platform]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { return new { success = true, target = EditorUserBuildSettings.activeBuildTarget.ToString() }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
