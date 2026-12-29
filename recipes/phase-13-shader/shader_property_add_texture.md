---
name: shader_property_add_texture
old_tool: shader_property_add_texture
request_type: shaderPropertyAddTexture
description: "Set a texture property of a material asset. The shader must have the property; none is added."
category: phase-13-shader
tags: [material, shader, property, texture]
params:
  - {name: materialPath, type: string, required: true, desc: "Asset path of the material"}
  - {name: name, type: string, required: true, desc: "Shader property, e.g. _MainTex"}
  - {name: texturePath, type: string, required: false, desc: "Asset path of the texture; empty = remove the present one"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string materialPath = (string)args["materialPath"], name = (string)args["name"];
var m = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
if (m == null) return new { success = false, error = "materialPath: no material at '" + materialPath + "'" };
if (string.IsNullOrEmpty(name) || !(m.HasTexture(name))) return new { success = false, error = "the shader " + m.shader.name + " has no texture property " + name };
string texturePath = (string)args["texturePath"];
var texture = string.IsNullOrEmpty(texturePath) ? null : AssetDatabase.LoadAssetAtPath<Texture>(texturePath);
if (texture == null && !string.IsNullOrEmpty(texturePath)) return new { success = false, error = "texturePath: no texture at '" + texturePath + "', nothing was changed" };
Undo.RecordObject(m, "MCP " + name); m.SetTexture(name, texture);
EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
return new { success = true, materialPath, name, texturePath, removed = texture == null };
```
