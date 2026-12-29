---
name: shader_keyword_enable_all
old_tool: shader_keyword_enable_all
request_type: shaderKeywordEnableAll
description: "Turn a shader keyword on in every material of a folder whose shader has it."
category: phase-13-shader
tags: [unity, phase13]
params:
  - {name: folder, type: string, required: true, desc: "e.g. Assets/MyAvatar - every material in it is changed"}
  - {name: keyword, type: string, required: true, desc: "Shader keyword"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string folder = (string)args["folder"], keyword = (string)args["keyword"];
if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder.TrimEnd('/'))) return new { success = false, error = "folder required: an existing one, like Assets/MyAvatar. Every material in it is changed (Assets = all of them)" };
if (string.IsNullOrEmpty(keyword)) return new { success = false, error = "keyword required, like _EMISSION" };
int affected = 0, withoutKeyword = 0, inModels = 0;
foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { folder.TrimEnd('/') }))
{
    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
    if (m == null) continue;
    if (!AssetDatabase.IsNativeAsset(m)) { inModels++; continue; } // material inside an .fbx: a change would be lost at the next import
    if (!m.shader.keywordSpace.FindKeyword(keyword).isValid) { withoutKeyword++; continue; }
    Undo.RecordObject(m, "MCP " + keyword); m.EnableKeyword(keyword);
    EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); affected++;
}
return new { success = affected > 0, error = affected > 0 ? null : "no shader of these materials has the keyword " + keyword, keyword, affected, withoutKeyword, inModels };
```
