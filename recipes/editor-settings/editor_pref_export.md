---
name: editor_pref_export
old_tool: editor_pref_export
request_type: editorPrefExport
description: "Write the values of the named EditorPrefs keys to a JSON file."
category: editor-settings
tags: [editorprefs, settings, export, json]
params:
  - {name: keys, type: array, required: true, desc: "Names of the keys"}
  - {name: outputPath, type: string, required: true, desc: "JSON file to write"}
  - {name: overwrite, type: boolean, required: false, desc: "Replace an existing file. Default false"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string outputPath = (string)args["outputPath"];
var keys = args["keys"] as JArray;
if (string.IsNullOrEmpty(outputPath) || keys == null || keys.Count == 0) return new { success = false, error = "keys and outputPath required" };
if (File.Exists(outputPath) && !((bool?)args["overwrite"] ?? false)) return new { success = false, error = outputPath + " exists already; give another name or overwrite: true" };
// EditorPrefs does not tell the type: reading with another type gives the default back
object Read(string key)
{
    string text = EditorPrefs.GetString(key, "\u0001");
    if (text != "\u0001") return text;
    int number = EditorPrefs.GetInt(key, int.MinValue);
    if (number != int.MinValue) return number;
    float real = EditorPrefs.GetFloat(key, float.NaN);
    return float.IsNaN(real) ? null : (object)real;
}
var values = new Dictionary<string, object>();
var missing = new List<string>();
foreach (string key in keys.Select(k => (string)k)) { if (EditorPrefs.HasKey(key)) values[key] = Read(key); else missing.Add(key); }
if (values.Count == 0) return new { success = false, error = "none of these keys exists", missing };
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
File.WriteAllText(outputPath, JsonConvert.SerializeObject(values, Formatting.Indented));
return new { success = true, outputPath, exported = values.Count, missing };
```
