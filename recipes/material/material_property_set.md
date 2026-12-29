---
name: material_property_set
old_tool: material_property_set
request_type: materialPropertySet
description: "Set several shader properties on several materials, or on copies of them: a colour variant of clothes, hair or a body, also from materials that a package holds. A property that the shader does not have, or a value of the wrong kind, is listed as skipped."
category: material
tags: [unity, material, lilToon, batch, color, copy, duplicate, variant, recolor]
params:
  - {name: materialPaths, type: array, required: true, desc: "Asset paths of the materials"}
  - {name: properties, type: object, required: true, desc: "Property names with their values: a number, #RRGGBB or [r, g, b, a] for a color, four numbers for a vector, e.g. {_Glossiness: 0.2, _Color: #FFD0E0}"}
  - {name: copyTo, type: string, required: false, desc: "Folder below Assets: change copies there, the materials themselves stay as they are"}
  - {name: suffix, type: string, required: false, desc: "For copyTo: goes behind the names of the copies, e.g. _Pink"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var paths = (args["materialPaths"] as Newtonsoft.Json.Linq.JArray)?.Select(x => (string)x).ToList();
var properties = args["properties"] as Newtonsoft.Json.Linq.JObject; string copyTo = ((string)args["copyTo"])?.TrimEnd('/'), suffix = (string)args["suffix"] ?? "";
if (paths == null || paths.Count == 0) return new { success = false, error = "materialPaths required: a list of asset paths" };
if (properties == null || properties.Count == 0) return new { success = false, error = "properties required: names with their values" };
if (copyTo != null && copyTo != "Assets" && !copyTo.StartsWith("Assets/", StringComparison.Ordinal)) return new { success = false, error = "copyTo: a folder below Assets" };
void Folder(string f) { if (AssetDatabase.IsValidFolder(f)) return; string above = Path.GetDirectoryName(f).Replace('\\', '/'); Folder(above); AssetDatabase.CreateFolder(above, Path.GetFileName(f)); }
int affected = 0; var report = new List<object>();
foreach (var path in paths)
{
    var m = AssetDatabase.LoadAssetAtPath<Material>(path); string copy = m == null || copyTo == null ? null : copyTo + "/" + m.name + suffix + ".mat";
    if (m == null) { report.Add(new { path, error = "no material there" }); continue; }
    if (copy != null && (File.Exists(copy) || Directory.Exists(copy) || AssetDatabase.LoadMainAssetAtPath(copy) != null)) { report.Add(new { path, error = copy + " exists already: to change it, give its own path and no copyTo" }); continue; }
    var set = new List<string>(); var skipped = new List<string>();
    if (copy != null) m = new Material(m); else Undo.RecordObject(m, "MCP material properties");
    foreach (var p in properties.Properties())
    {
        var v = p.Value; bool isNumber = v.Type == Newtonsoft.Json.Linq.JTokenType.Integer || v.Type == Newtonsoft.Json.Linq.JTokenType.Float;
        var four = v is Newtonsoft.Json.Linq.JArray a && a.Count == 4 ? a.Select(x => (float)x).ToArray() : null;
        if (isNumber && m.HasInteger(p.Name)) m.SetInteger(p.Name, Mathf.RoundToInt((float)v));
        else if (isNumber && m.HasFloat(p.Name)) m.SetFloat(p.Name, (float)v);
        else if (four != null && m.HasColor(p.Name)) m.SetColor(p.Name, new Color(four[0], four[1], four[2], four[3]));
        else if (v.Type == Newtonsoft.Json.Linq.JTokenType.String && m.HasColor(p.Name) && ColorUtility.TryParseHtmlString((string)v, out var html)) { if (((string)v).Length < 9) html.a = m.GetColor(p.Name).a; m.SetColor(p.Name, html); }
        else if (four != null && m.HasVector(p.Name)) m.SetVector(p.Name, new Vector4(four[0], four[1], four[2], four[3]));
        else { skipped.Add(p.Name + (m.HasProperty(p.Name) ? ": wrong kind of value" : ": the shader has no such property")); continue; }
        set.Add(p.Name);
    }
    if (set.Count > 0)
    {
        if (copy != null) { Folder(copyTo); AssetDatabase.CreateAsset(m, copy); }
        else EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssetIfDirty(m); affected++;
    }
    else if (copy != null) { UnityEngine.Object.DestroyImmediate(m); copy = null; }
    report.Add(new { path, copy, set, skipped });
}
return new { success = affected > 0, materials = paths.Count, affected, report };
```
