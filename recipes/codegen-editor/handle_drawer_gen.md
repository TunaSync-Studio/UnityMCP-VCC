---
name: handle_drawer_gen
old_tool: handle_drawer_gen
request_type: handleDrawerGen
description: "Write a custom inspector that shows a position handle for a component in the scene view (OnSceneGUI)."
category: codegen-editor
tags: [unity, handles, codegen]
params:
  - {name: outputPath, type: string, required: true, desc: "New .cs file inside an Editor folder, like Assets/Editor/Name.cs; the class gets the name of the file"}
  - {name: componentName, type: string, required: true, desc: "The component that gets the handle, like MyComponent or Some.Namespace.MyComponent; it must exist already"}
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

string target = (string)args["componentName"] ?? "";
var type = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => { try { return a.GetTypes(); } catch { return new Type[0]; } }).FirstOrDefault(x => (x.FullName == target || x.Name == target) && typeof(Component).IsAssignableFrom(x));
if (type == null) return new { success = false, error = "componentName: no component named '" + target + "'" };
return WriteScript((string)args["outputPath"], name => $@"using UnityEditor;
using UnityEngine;

[CustomEditor(typeof({type.FullName.Replace('+', '.')}))]
public class {name} : Editor
{{
    private void OnSceneGUI()
    {{
        var t = ((Component)target).transform;
        EditorGUI.BeginChangeCheck();
        Vector3 position = Handles.PositionHandle(t.position, t.rotation);
        if (!EditorGUI.EndChangeCheck()) return;
        Undo.RecordObject(t, ""Move {type.Name}"");
        t.position = position;
    }}
}}
", null, true);
```
