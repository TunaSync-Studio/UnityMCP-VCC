---
name: misc_unity_version_get
old_tool: misc_unity_version_get
request_type: miscUnityVersionGet
description: "Read the Unity version and the editor's platform."
category: phase-13-misc
tags: [unity, version]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { return new { success = true, unityVersion = Application.unityVersion, platform = Application.platform.ToString() }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
