---
name: menuitem_template_gen
old_tool: menuitem_template_gen
request_type: menuItemTemplateGen
description: "Write a static class with one menu entry ([MenuItem])."
category: codegen-editor
tags: [unity, menuitem, codegen]
params:
  - {name: outputPath, type: string, required: true, desc: "New .cs file inside an Editor folder, like Assets/Editor/Name.cs; the class gets the name of the file"}
  - {name: menuPath, type: string, required: false, desc: "Default: Tools/<class name>"}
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

string menu = (string)args["menuPath"];
if (menu != null && (menu.Contains("\"") || !menu.Contains("/"))) return new { success = false, error = "menuPath: a menu and an entry, like Tools/My Action" };
return WriteScript((string)args["outputPath"], name => $@"using UnityEditor;
using UnityEngine;

public static class {name}
{{
    [MenuItem(""{menu ?? "Tools/" + name}"")]
    public static void Run()
    {{
        Debug.Log(""{name} executed"");
    }}
}}
", null, true);
```
