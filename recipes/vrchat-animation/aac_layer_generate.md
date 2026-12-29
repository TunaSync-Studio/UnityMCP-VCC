---
name: aac_layer_generate
old_tool: aac_layer_generate
request_type: aacLayerGenerate
description: "Write an editor script for an on/off layer with Animator As Code V1 (dev.hai-vr.animator-as-code.v1). Each run makes a new controller to assign. Older menus still delete the previous controller. Generate the script under a new name and use its new menu."
category: vrchat-animation
tags: [vrchat, aac, animator, toggle, on-off, codegen]
params:
  - {name: outputPath, type: string, required: true, desc: "New .cs file inside an Editor folder, like Assets/Editor/Name.cs; the class gets the name of the file"}
  - {name: layerName, type: string, required: false, desc: "Name of the layer and of its bool parameter. Default: the class name"}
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
    if (File.Exists(path)) return new { success = false, error = path + " exists already, nothing was written. Older menus delete the previous controller. Generate under a new name and use the new menu." };
    if (needs != null && !AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType(needs) != null)) return new { success = false, error = needs + " is not in this project, the script would not compile. Install its package first" };
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
    File.WriteAllText(path, code(name), Encoding.UTF8);
    AssetDatabase.Refresh();
    string p = path.Replace('\\', '/');
    bool breaksBuilds = editorOnly && p.StartsWith("Assets/") && !p.Contains("/Editor/");
    return new { success = true, outputPath = path, className = name, warning = breaksBuilds ? "not inside an Editor folder: builds and uploads fail as long as the file is there" : null };
}

string layerName = (string)args["layerName"];
if (string.IsNullOrWhiteSpace(layerName)) layerName = null;
else if (!System.Text.RegularExpressions.Regex.IsMatch(layerName, @"^[\w \-]+$")) return new { success = false, error = "layerName: only letters, digits, spaces, _ and -" };
return WriteScript((string)args["outputPath"], name => $@"using AnimatorAsCode.V1;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class {name}
{{
    private const string ContainerPath = ""Assets/{layerName ?? name}_generated.controller"";

    [MenuItem(""Tools/{name}"")]
    public static void Generate()
    {{
        Transform root = Selection.activeTransform;
        if (root == null)
        {{
            Debug.LogError(""Select the avatar root first"");
            return;
        }}

        // Keep earlier controllers and their sub-assets, including on a second run.
        string path = AssetDatabase.GenerateUniqueAssetPath(ContainerPath);
        var container = new AnimatorController();
        AssetDatabase.CreateAsset(container, path);

        var aac = AacV1.Create(new AacConfiguration
        {{
            SystemName = ""{layerName ?? name}"",
            AnimatorRoot = root,
            DefaultValueRoot = root,
            AssetKey = ""{layerName ?? name}"",
            AssetContainer = container,
            ContainerMode = AacConfiguration.Container.Everything,
            DefaultsProvider = new AacDefaultsProvider(true)
        }});
        AacFlController controller = aac.NewAnimatorController();
        AacFlLayer layer = controller.NewLayer();
        AacFlBoolParameter on = layer.BoolParameter(""{layerName ?? name}"");
        AacFlState offState = layer.NewState(""Off"");
        AacFlState onState = layer.NewState(""On"");
        offState.TransitionsTo(onState).When(on.IsTrue());
        onState.TransitionsTo(offState).When(on.IsFalse());

        AssetDatabase.SaveAssetIfDirty(container);
        Debug.Log(""Generated "" + path + "": a new file, so assign it again where you use it"", controller.AnimatorController);
    }}
}}
", "AnimatorAsCode.V1.AacV1", true);
```
