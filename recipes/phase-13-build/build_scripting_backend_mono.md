---
name: build_scripting_backend_mono
old_tool: build_scripting_backend_mono
request_type: buildScriptingBackendMono
description: "Set the scripting backend of desktop builds to Mono."
category: phase-13-build
tags: [build, scripting-backend, mono]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x); return new { success = true, backend = "Mono" }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
