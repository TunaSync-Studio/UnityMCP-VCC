---
name: shader_graph_property_set
old_tool: shader_graph_property_set
request_type: shaderGraphPropertySet
description: "Set several properties of one material at once by their reference names: numbers, colors, vectors and textures. Says which names were skipped and why."
category: shader-vfx
tags: [unity, shadergraph, material]
params:
  - {name: materialPath, type: string, required: true, desc: "e.g. Assets/Materials/Water.mat"}
  - {name: properties, type: object, required: true, desc: "Reference name and value: a number, [r,g,b,a] or [x,y,z,w], or the asset path of a texture"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string materialPath = (string)args["materialPath"]; var m = AssetDatabase.LoadAssetAtPath<Material>(materialPath); var properties = args["properties"] as Newtonsoft.Json.Linq.JObject;
if (m == null) return new { success = false, error = "materialPath: no material at '" + materialPath + "'" };
if (properties == null || properties.Count == 0) return new { success = false, error = "properties required: reference names and values, like { _Smoothness: 0.5 }" };
if (!AssetDatabase.IsNativeAsset(m)) return new { success = false, error = "this material is inside a model file: extract it first (Materials tab of the model)" };
Undo.RecordObject(m, "MCP material properties"); var set = new List<string>(); var skipped = new Dictionary<string, string>();
foreach (var p in properties.Properties())
{
    string n = p.Name; var v = p.Value; var list = v as Newtonsoft.Json.Linq.JArray; bool number = v.Type == Newtonsoft.Json.Linq.JTokenType.Integer || v.Type == Newtonsoft.Json.Linq.JTokenType.Float;
    if (!m.HasProperty(n)) { int i = Enumerable.Range(0, m.shader.GetPropertyCount()).Where(k => m.shader.GetPropertyDescription(k) == n).DefaultIfEmpty(-1).First(); skipped[n] = i >= 0 ? "this is the display name; the reference name is " + m.shader.GetPropertyName(i) : "the shader has no such property"; continue; }
    if (number && m.HasInteger(n)) m.SetInteger(n, (int)v); else if (number && m.HasFloat(n)) m.SetFloat(n, (float)v);
    else if (list != null && (list.Count == 3 || list.Count == 4) && (m.HasColor(n) || m.HasVector(n))) { var x = new Vector4((float)list[0], (float)list[1], (float)list[2], list.Count == 4 ? (float)list[3] : m.HasColor(n) ? 1f : 0f); if (m.HasColor(n)) m.SetColor(n, x); else m.SetVector(n, x); }
    else if (v.Type == Newtonsoft.Json.Linq.JTokenType.String && m.HasTexture(n)) { var t = AssetDatabase.LoadAssetAtPath<Texture>((string)v); if (t == null) { skipped[n] = "no texture at " + v; continue; } m.SetTexture(n, t); }
    else { skipped[n] = "the value does not fit: the property is of type " + m.shader.GetPropertyType(m.shader.FindPropertyIndex(n)); continue; }
    set.Add(n);
}
if (set.Count > 0) { EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m); }
return new { success = skipped.Count == 0, error = skipped.Count == 0 ? null : "some properties were not set", materialPath, shader = m.shader.name, set, skipped };
```
