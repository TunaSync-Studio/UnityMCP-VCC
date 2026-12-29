---
name: shader_property_add_vector
old_tool: shader_property_add_vector
request_type: shaderPropertyAddVector
description: "Set a vector property of a material asset. The shader must have the property; none is added."
category: phase-13-shader
tags: [material, shader, property, vector]
params:
  - {name: materialPath, type: string, required: true, desc: "Asset path of the material"}
  - {name: name, type: string, required: true, desc: "Shader property, e.g. _MainTex_ST"}
  - {name: value, type: array, required: true, desc: "[x, y, z, w]"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string materialPath = (string)args["materialPath"], name = (string)args["name"];
var m = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
if (m == null) return new { success = false, error = "materialPath: no material at '" + materialPath + "'" };
if (string.IsNullOrEmpty(name) || !(m.HasVector(name))) return new { success = false, error = "the shader " + m.shader.name + " has no vector property " + name };
var c = args["value"] as Newtonsoft.Json.Linq.JArray;
if (c == null || c.Count != 4) return new { success = false, error = "value required: four numbers" };
var value = new Vector4((float)c[0], (float)c[1], (float)c[2], (float)c[3]);
Undo.RecordObject(m, "MCP " + name); m.SetVector(name, value);
EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
return new { success = true, materialPath, name, value = m.GetVector(name).ToString() };
```
