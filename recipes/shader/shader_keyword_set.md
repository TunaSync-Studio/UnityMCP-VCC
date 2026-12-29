---
name: shader_keyword_set
old_tool: shader_keyword_set
request_type: shaderKeywordSet
description: "Turn a shader keyword of one material on or off."
category: shader
tags: [shader, keyword, material]
params:
  - {name: materialPath, type: string, required: true, desc: "Asset path of the material"}
  - {name: keyword, type: string, required: true, desc: "Shader keyword, like _EMISSION"}
  - {name: enable, type: boolean, required: false, desc: "true = on; default false = off"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string materialPath = (string)args["materialPath"], keyword = (string)args["keyword"]; bool enable = (bool?)args["enable"] ?? false;
if (string.IsNullOrEmpty(keyword)) return new { success = false, error = "keyword required, like _EMISSION" };
var m = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
if (m == null) return new { success = false, error = "materialPath: no material at '" + materialPath + "'" };
if (enable && !m.shader.keywordSpace.FindKeyword(keyword).isValid) return new { success = false, error = "the shader " + m.shader.name + " has no keyword " + keyword };
Undo.RecordObject(m, "MCP " + keyword);
if (enable) m.EnableKeyword(keyword); else m.DisableKeyword(keyword);
EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
return new { success = true, materialPath, keyword, enabled = m.IsKeywordEnabled(keyword) };
```
