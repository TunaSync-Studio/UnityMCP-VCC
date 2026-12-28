---
name: uitoolkit_u_x_m_l_template
old_tool: uitoolkit_u_x_m_l_template
request_type: uitoolkitUXMLTemplate
description: "Write a UXML document for UI Toolkit with a label and a button."
category: ui-ui-toolkit
tags: [ui, uitoolkit, uxml, layout, template]
params:
  - {name: outputPath, type: string, required: true, desc: "New .uxml file, like Assets/UI/Main.uxml"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string outputPath = (string)args["outputPath"];
if (string.IsNullOrEmpty(outputPath) || !outputPath.EndsWith(".uxml") || !outputPath.StartsWith("Assets/")) return new { success = false, error = "outputPath required: a new file like Assets/UI/Main.uxml" };
if (File.Exists(outputPath)) return new { success = false, error = outputPath + " exists already, nothing was written" };
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
File.WriteAllText(outputPath, @"<ui:UXML xmlns:ui=""UnityEngine.UIElements"" xmlns:uie=""UnityEditor.UIElements"">
    <ui:VisualElement>
        <ui:Label text=""Hello UI Toolkit"" />
        <ui:Button text=""Click me"" name=""my-button"" class=""button"" />
    </ui:VisualElement>
</ui:UXML>
");
AssetDatabase.ImportAsset(outputPath);
return new { success = AssetDatabase.LoadMainAssetAtPath(outputPath) != null, outputPath };
```
