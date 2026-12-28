---
name: uitoolkit_u_s_s_template
old_tool: uitoolkit_u_s_s_template
request_type: uitoolkitUSSTemplate
description: "Write a USS style sheet for UI Toolkit with a label and a button style."
category: ui-ui-toolkit
tags: [ui, uitoolkit, uss, style, template]
params:
  - {name: outputPath, type: string, required: true, desc: "New .uss file, like Assets/UI/Main.uss"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string outputPath = (string)args["outputPath"];
if (string.IsNullOrEmpty(outputPath) || !outputPath.EndsWith(".uss") || !outputPath.StartsWith("Assets/")) return new { success = false, error = "outputPath required: a new file like Assets/UI/Main.uss" };
if (File.Exists(outputPath)) return new { success = false, error = outputPath + " exists already, nothing was written" };
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
File.WriteAllText(outputPath, @"Label {
    color: white;
    font-size: 16px;
}

.button {
    background-color: rgb(50, 100, 200);
    border-radius: 4px;
}

.button:hover {
    background-color: rgb(70, 120, 220);
}
");
AssetDatabase.ImportAsset(outputPath);
return new { success = AssetDatabase.LoadMainAssetAtPath(outputPath) != null, outputPath };
```
