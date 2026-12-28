---
name: build_scripting_backend_i_l2_c_p_p
old_tool: build_scripting_backend_i_l2_c_p_p
request_type: buildScriptingBackendIL2CPP
description: "Set the scripting backend of desktop builds to IL2CPP."
category: phase-13-build
tags: [build, scripting-backend, il2cpp]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.IL2CPP); return new { success = true, backend = "IL2CPP" }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
