---
name: shader_property_add_color
old_tool: shader_property_add_color
request_type: shaderPropertyAddColor
description: "Set a color property of a material asset. The shader must have the property; none is added."
category: phase-13-shader
tags: [material, shader, property, color]
params:
  - {name: materialPath, type: string, required: true, desc: "Asset path of the material"}
  - {name: name, type: string, required: true, desc: "Shader property, e.g. _Color"}
  - {name: color, type: array, required: true, desc: "[r, g, b, a], 0 to 1"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string materialPath = (string)args["materialPath"], name = (string)args["name"];
var m = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
if (m == null) return new { success = false, error = "materialPath: no material at '" + materialPath + "'" };
if (string.IsNullOrEmpty(name) || !(m.HasColor(name))) return new { success = false, error = "the shader " + m.shader.name + " has no color property " + name };
var c = args["color"] as Newtonsoft.Json.Linq.JArray;
if (c == null || c.Count != 4) return new { success = false, error = "color required: four numbers" };
var value = new Color((float)c[0], (float)c[1], (float)c[2], (float)c[3]);
Undo.RecordObject(m, "MCP " + name); m.SetColor(name, value);
EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
return new { success = true, materialPath, name, color = "#" + ColorUtility.ToHtmlStringRGBA(m.GetColor(name)) };
```
