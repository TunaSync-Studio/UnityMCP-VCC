---
name: build_subtarget_set
old_tool: build_subtarget_set
request_type: buildSubtargetSet
description: "Read whether desktop builds are for Player or Server. Does not change it."
category: phase-13-build
tags: [build, target, subtarget, server]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { return new { success = true, currentSubtarget = EditorUserBuildSettings.standaloneBuildSubtarget.ToString() }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
