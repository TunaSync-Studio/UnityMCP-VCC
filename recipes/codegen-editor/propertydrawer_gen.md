---
name: propertydrawer_gen
old_tool: propertydrawer_gen
request_type: propertyDrawerGen
description: "Write an attribute for fields together with its drawer (PropertyAttribute and PropertyDrawer)."
category: codegen-editor
tags: [unity, propertydrawer, codegen]
params:
  - {name: outputPath, type: string, required: true, desc: "New .cs file NOT inside an Editor folder, like Assets/Scripts/NoteAttribute.cs; the attribute gets the name of the file"}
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

return WriteScript((string)args["outputPath"], name => $@"using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// Use it as [{(name.EndsWith("Attribute") ? name.Substring(0, name.Length - 9) : name)}] above a serialized field.
public class {name} : PropertyAttribute
{{
}}

#if UNITY_EDITOR
[CustomPropertyDrawer(typeof({name}))]
public class {name}Drawer : PropertyDrawer
{{
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {{
        return EditorGUI.GetPropertyHeight(property, label, true);
    }}

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {{
        EditorGUI.PropertyField(position, property, label, true);
    }}
}}
#endif
");
```
