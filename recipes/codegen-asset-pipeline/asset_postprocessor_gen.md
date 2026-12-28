---
name: asset_postprocessor_gen
old_tool: asset_postprocessor_gen
request_type: assetPostprocessorGen
description: "Write an editor script that changes import settings of textures and models (AssetPostprocessor)."
category: codegen-asset-pipeline
tags: [unity, assetpostprocessor, codegen]
params:
  - {name: outputPath, type: string, required: true, desc: "New .cs file inside an Editor folder, like Assets/Editor/Name.cs; the class gets the name of the file"}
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

return WriteScript((string)args["outputPath"], name => $@"using UnityEditor;

// Runs for every import in the project: check assetPath before you change anything.
public class {name} : AssetPostprocessor
{{
    private const string Folder = ""Assets/MyFolder/"";

    private void OnPreprocessTexture()
    {{
        if (!assetPath.StartsWith(Folder)) return;
        var importer = (TextureImporter)assetImporter;
        importer.mipmapEnabled = true;
    }}

    private void OnPreprocessModel()
    {{
        if (!assetPath.StartsWith(Folder)) return;
        var importer = (ModelImporter)assetImporter;
        importer.isReadable = false;
    }}
}}
", null, true);
```
