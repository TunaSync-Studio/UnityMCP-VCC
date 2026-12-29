---
name: shader_batch_set_int_property
old_tool: shader_batch_set_int_property
request_type: shaderBatchSetIntProperty
description: "Set one whole-number shader property on every material in a folder that has it."
category: phase-13-shader
tags: [shader, property, batch, folder]
params:
  - {name: folder, type: string, required: true, desc: "e.g. Assets/MyAvatar - every material in it is changed"}
  - {name: name, type: string, required: true, desc: "Shader property, like _ZWrite"}
  - {name: value, type: integer, required: true, desc: "New value"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string folder = (string)args["folder"], name = (string)args["name"];
if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder.TrimEnd('/'))) return new { success = false, error = "folder required: an existing one, like Assets/MyAvatar. Every material in it is changed (Assets = all of them)" };
if (string.IsNullOrEmpty(name)) return new { success = false, error = "name required: a shader property, like _ZWrite" };
if (!int.TryParse((string)args["value"], out int value)) return new { success = false, error = "value required: a whole number" };
int affected = 0, withoutProperty = 0, inModels = 0;
foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { folder.TrimEnd('/') }))
{
    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
    if (m == null) continue;
    if (!AssetDatabase.IsNativeAsset(m)) { inModels++; continue; } // material inside an .fbx: a change would be lost at the next import
    if (m.HasInteger(name)) { Undo.RecordObject(m, "MCP " + name); m.SetInteger(name, value); }
    else if (m.HasFloat(name)) { Undo.RecordObject(m, "MCP " + name); m.SetFloat(name, value); }
    else { withoutProperty++; continue; }
    EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); affected++;
}
return new { success = affected > 0, error = affected > 0 ? null : "no material in this folder has the number property " + name, affected, withoutProperty, inModels };
```
