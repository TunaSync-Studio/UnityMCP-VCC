---
name: misc_mesh_list_export
old_tool: misc_mesh_list_export
request_type: miscMeshListExport
description: "Count the assets that contain meshes in the project, packages included."
category: phase-13-misc
tags: [asset, count, mesh, model]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { var guids = AssetDatabase.FindAssets("t:Mesh"); return new { success = true, count = guids.Length }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
