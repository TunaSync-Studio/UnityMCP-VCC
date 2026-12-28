---
name: misc_prefab_list_export
old_tool: misc_prefab_list_export
request_type: miscPrefabListExport
description: "Count the prefabs in the project, packages included."
category: phase-13-misc
tags: [asset, count, prefab]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { var guids = AssetDatabase.FindAssets("t:Prefab"); return new { success = true, count = guids.Length }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
