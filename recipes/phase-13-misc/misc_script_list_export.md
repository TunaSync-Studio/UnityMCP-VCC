---
name: misc_script_list_export
old_tool: misc_script_list_export
request_type: miscScriptListExport
description: "Count the C# scripts in the project, packages included."
category: phase-13-misc
tags: [asset, count, script]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { var guids = AssetDatabase.FindAssets("t:MonoScript"); return new { success = true, count = guids.Length }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
