---
name: misc_shader_list_export
old_tool: misc_shader_list_export
request_type: miscShaderListExport
description: "Count the shaders in the project, packages included."
category: phase-13-misc
tags: [asset, count, shader]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { var guids = AssetDatabase.FindAssets("t:Shader"); return new { success = true, count = guids.Length }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
