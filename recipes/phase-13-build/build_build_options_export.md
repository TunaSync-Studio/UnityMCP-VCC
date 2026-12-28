---
name: build_build_options_export
old_tool: build_build_options_export
request_type: buildBuildOptionsExport
description: "Read the active build target, the development flags and the enabled scenes of the Build Settings."
category: phase-13-build
tags: [build, settings, scenes, target]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { return new { success = true, target = EditorUserBuildSettings.activeBuildTarget.ToString(), development = EditorUserBuildSettings.development, allowDebugging = EditorUserBuildSettings.allowDebugging, scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray() }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
