---
name: material_swap_shader
old_tool: material_swap_shader
request_type: materialSwapShader
description: "Give every material of a folder another shader, or only those that use a given one, or only the broken ones, which are pink (magenta) because their shader is missing. Values with the same property name stay. Materials inside model files are only counted."
category: material
tags: [unity, material, shader, batch, pink, magenta, broken, repair]
params:
  - {name: targetShader, type: string, required: true, desc: "New shader, e.g. lilToon"}
  - {name: fromShader, type: string, required: false, desc: "Change only materials with this shader; broken = the pink ones, whose shader is not in the project or does not compile"}
  - {name: folderFilter, type: string, required: true, desc: "e.g. Assets/MyAvatar - every matching material in it is changed"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string targetShader = (string)args["targetShader"], fromShader = (string)args["fromShader"], folder = (string)args["folderFilter"];
if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder.TrimEnd('/'))) return new { success = false, error = "folderFilter required: an existing folder. Every matching material in it is changed (Assets = all of them)" };
var shader = string.IsNullOrEmpty(targetShader) ? null : Shader.Find(targetShader);
if (shader == null) return new { success = false, error = "targetShader: no shader named '" + targetShader + "'" };
bool Wanted(Material m) => string.IsNullOrEmpty(fromShader) || m.shader != null && m.shader.name == fromShader || fromShader == "broken" && (m.shader == null || m.shader.name == "Hidden/InternalErrorShader" || ShaderUtil.ShaderHasError(m.shader));
int leftAlone = 0, inModels = 0; var changed = new List<string>();
foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { folder.TrimEnd('/') }).Distinct())
{
    string path = AssetDatabase.GUIDToAssetPath(g); var m = AssetDatabase.LoadAssetAtPath<Material>(path);
    if (m == null) continue;
    if (m.shader == shader || !Wanted(m)) { leftAlone++; continue; }
    if (!AssetDatabase.IsNativeAsset(m)) { inModels++; continue; } // material inside an .fbx: extract it first
    Undo.RecordObject(m, "MCP shader swap"); m.shader = shader;
    EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); changed.Add(path);
}
return new { success = true, targetShader, fromShader, affected = changed.Count, materials = changed.Take(50).ToArray(), leftAlone, inModels };
```
