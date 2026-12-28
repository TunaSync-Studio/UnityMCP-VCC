---
name: shader_shader_l_o_d
old_tool: shader_shader_l_o_d
request_type: shaderShaderLOD
description: "Count the project's shaders. Reads no LOD values."
category: phase-13-shader
tags: [shader, count]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
// alias: HandleShaderShaderLOD delegates to HandleShaderLOD in legacy code
try { var guids = AssetDatabase.FindAssets("t:Shader"); return new { success = true, totalShaders = guids.Length }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
