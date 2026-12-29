---
name: shader_blend_mode_set
old_tool: shader_blend_mode_set
request_type: shaderBlendModeSet
description: "Set the blend mode of every Standard material in a folder: _Mode 0 Opaque, 1 Cutout, 2 Fade, 3 Transparent, with the blend factors, keywords and render queue that belong to it. Any other whole-number property is set as it is."
category: phase-13-shader
tags: [unity, phase13]
params:
  - {name: folder, type: string, required: true, desc: "e.g. Assets/MyAvatar - every material in it is changed"}
  - {name: name, type: string, required: true, desc: "_Mode for Standard materials, or another whole-number property"}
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
if (name == "_Mode" && (value < 0 || value > 3)) return new { success = false, error = "_Mode: 0 Opaque, 1 Cutout, 2 Fade, 3 Transparent" };
// _Mode alone only changes what the Inspector shows; this is what the Inspector sets with it
void Standard(Material m)
{
    m.SetOverrideTag("RenderType", new[] { "", "TransparentCutout", "Transparent", "Transparent" }[value]);
    m.SetFloat("_SrcBlend", (float)(value == 2 ? UnityEngine.Rendering.BlendMode.SrcAlpha : UnityEngine.Rendering.BlendMode.One));
    m.SetFloat("_DstBlend", (float)(value >= 2 ? UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : UnityEngine.Rendering.BlendMode.Zero));
    m.SetFloat("_ZWrite", value >= 2 ? 0 : 1);
    var keywords = new[] { "_ALPHATEST_ON", "_ALPHABLEND_ON", "_ALPHAPREMULTIPLY_ON" };
    for (int i = 0; i < 3; i++) if (value == i + 1) m.EnableKeyword(keywords[i]); else m.DisableKeyword(keywords[i]);
    m.renderQueue = value == 0 ? -1 : value == 1 ? 2450 : 3000;
}
int affected = 0, withoutProperty = 0, inModels = 0;
foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { folder.TrimEnd('/') }))
{
    var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
    if (m == null) continue;
    if (!AssetDatabase.IsNativeAsset(m)) { inModels++; continue; } // material inside an .fbx: a change would be lost at the next import
    if (m.HasInteger(name)) { Undo.RecordObject(m, "MCP " + name); m.SetInteger(name, value); }
    else if (m.HasFloat(name)) { Undo.RecordObject(m, "MCP " + name); m.SetFloat(name, value); }
    else { withoutProperty++; continue; }
    if (name == "_Mode" && m.shader.name.StartsWith("Standard")) Standard(m);
    EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); affected++;
}
return new { success = affected > 0, error = affected > 0 ? null : "no material in this folder has the number property " + name, affected, withoutProperty, inModels };
```
