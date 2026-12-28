---
name: misc_scene_list_export
old_tool: misc_scene_list_export
request_type: miscSceneListExport
description: "Count the scenes in the project and list the first 50 paths, packages included."
category: phase-13-misc
tags: [asset, scene, list]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { var guids = AssetDatabase.FindAssets("t:Scene"); return new { success = true, count = guids.Length, paths = guids.Take(50).Select(g => AssetDatabase.GUIDToAssetPath(g)).ToList() }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
