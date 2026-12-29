---
name: shader_property_add_float
old_tool: shader_property_add_float
request_type: shaderPropertyAddFloat
description: "Set a float property of a material asset. The shader must have the property; none is added."
category: phase-13-shader
tags: [material, shader, property, float]
params:
  - {name: materialPath, type: string, required: true, desc: "Asset path of the material"}
  - {name: name, type: string, required: true, desc: "Shader property, e.g. _Glossiness"}
  - {name: value, type: number, required: true, desc: "New value"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string materialPath = (string)args["materialPath"], name = (string)args["name"];
var m = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
if (m == null) return new { success = false, error = "materialPath: no material at '" + materialPath + "'" };
if (string.IsNullOrEmpty(name) || !(m.HasFloat(name) || m.HasInteger(name))) return new { success = false, error = "the shader " + m.shader.name + " has no number property " + name };
if (args["value"] == null) return new { success = false, error = "value required: a number" };
float value = (float)args["value"];
Undo.RecordObject(m, "MCP " + name); if (m.HasInteger(name)) m.SetInteger(name, Mathf.RoundToInt(value)); else m.SetFloat(name, value);
EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
return new { success = true, materialPath, name, value = m.HasInteger(name) ? m.GetInteger(name) : m.GetFloat(name) };
```
