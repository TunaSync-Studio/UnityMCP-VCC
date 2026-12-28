---
name: misc_material_list_export
old_tool: misc_material_list_export
request_type: miscMaterialListExport
description: "Count the files that contain materials, packages included: a model with ten materials inside counts once."
category: phase-13-misc
tags: [asset, count, material]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { var guids = AssetDatabase.FindAssets("t:Material"); return new { success = true, count = guids.Length }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
