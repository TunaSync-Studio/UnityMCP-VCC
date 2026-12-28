---
name: script_template_generate
old_tool: script_template_generate
request_type: scriptTemplateGenerate
description: "Write a C# script from a template: MonoBehaviour, ScriptableObject or custom inspector."
category: codegen
tags: [unity, script, template]
params:
  - {name: outputPath, type: string, required: true, desc: "New .cs file in the project, like Assets/Scripts/Name.cs; the class gets the name of the file"}
  - {name: templateType, type: string, required: false, desc: "enum: monobehaviour (default)|scriptableobject|editor (inspector; put it into an Editor folder)"}
  - {name: className, type: string, required: false, desc: "Only for editor: the component that gets the inspector. Default: the file name without Editor at the end"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
object WriteScript(string path, Func<string, string> code, string needs = null, bool editorOnly = false)
{
    if (string.IsNullOrEmpty(path) || !path.EndsWith(".cs") || !System.Text.RegularExpressions.Regex.IsMatch(path.Replace('\\', '/'), "^(Assets|Packages)/")) return new { success = false, error = "outputPath required: a new .cs file in Assets/ or in a package under Packages/" };
    string name = Path.GetFileNameWithoutExtension(path);
    if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^[A-Za-z_]\w*$")) return new { success = false, error = "the file name must be a valid class name: " + name };
    if (File.Exists(path)) return new { success = false, error = path + " exists already, nothing was written" };
    if (needs != null && !AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType(needs) != null)) return new { success = false, error = needs + " is not in this project, the script would not compile. Install its package first" };
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
    File.WriteAllText(path, code(name), Encoding.UTF8);
    AssetDatabase.Refresh();
    string p = path.Replace('\\', '/');
    bool breaksBuilds = editorOnly && p.StartsWith("Assets/") && !p.Contains("/Editor/");
    return new { success = true, outputPath = path, className = name, warning = breaksBuilds ? "not inside an Editor folder: builds and uploads fail as long as the file is there" : null };
}

string outputPath = (string)args["outputPath"], kind = (string)args["templateType"] ?? "monobehaviour";
if (kind == "scriptableobject") return WriteScript(outputPath, name => $@"using UnityEngine;

[CreateAssetMenu(fileName = ""{name}"", menuName = ""{name}"")]
public class {name} : ScriptableObject
{{
    public int value;
}}
");
if (kind == "editor")
{
    string file = Path.GetFileNameWithoutExtension(outputPath ?? "");
    string target = (string)args["className"] ?? (file.EndsWith("Editor") ? file.Substring(0, file.Length - 6) : "");
    var type = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => { try { return a.GetTypes(); } catch { return new Type[0]; } }).FirstOrDefault(x => (x.FullName == target || x.Name == target) && typeof(UnityEngine.Object).IsAssignableFrom(x));
    if (type == null) return new { success = false, error = "no component or asset type named '" + target + "'; give it as className" };
    if (file == type.Name) return new { success = false, error = "the file needs another name than the component, like " + file + "Editor.cs" };
    return WriteScript(outputPath, name => $@"using UnityEditor;
using UnityEngine;

[CustomEditor(typeof({type.FullName.Replace('+', '.')}))]
public class {name} : Editor
{{
    public override void OnInspectorGUI()
    {{
        DrawDefaultInspector();
    }}
}}
", null, true);
}
if (kind != "monobehaviour") return new { success = false, error = "templateType: monobehaviour, scriptableobject or editor" };
return WriteScript(outputPath, name => $@"using UnityEngine;

public class {name} : MonoBehaviour
{{
    private void Start()
    {{
    }}

    private void Update()
    {{
    }}
}}
");
```
