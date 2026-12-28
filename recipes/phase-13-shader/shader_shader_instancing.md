---
name: shader_shader_instancing
old_tool: shader_shader_instancing
request_type: shaderShaderInstancing
description: "Count the materials in Assets with GPU instancing on and off, by shader."
category: phase-13-shader
tags: [material, shader, instancing, count]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var materials = AssetDatabase.FindAssets("t:Material", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(p => p.EndsWith(".mat")).Select(p => AssetDatabase.LoadAssetAtPath<Material>(p)).Where(m => m != null && m.shader != null).ToList();
return new { success = true, materials = materials.Count, instancingOn = materials.Count(m => m.enableInstancing), byShader = materials.GroupBy(m => m.shader.name).OrderByDescending(g => g.Count()).Take(50).Select(g => new { shader = g.Key, on = g.Count(m => m.enableInstancing), off = g.Count(m => !m.enableInstancing) }).ToArray() };
```
