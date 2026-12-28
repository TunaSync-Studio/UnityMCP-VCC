---
name: shader_variant_collection
old_tool: shader_variant_collection
request_type: shaderVariantCollection
description: "List the Shader Variant Collections of the project with their number of shaders and variants."
category: shader
tags: [unity, shader, variant]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var list = AssetDatabase.FindAssets("t:ShaderVariantCollection").Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p).Select(p => (p, c: AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(p))).Where(x => x.c != null).Select(x => new { path = x.p, shaders = x.c.shaderCount, variants = x.c.variantCount }).ToArray();
return new { success = true, count = list.Length, collections = list };
```
