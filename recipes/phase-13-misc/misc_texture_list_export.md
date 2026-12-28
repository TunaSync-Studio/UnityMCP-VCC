---
name: misc_texture_list_export
old_tool: misc_texture_list_export
request_type: miscTextureListExport
description: "Count the 2D textures in the project, packages included."
category: phase-13-misc
tags: [asset, count, texture]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { var guids = AssetDatabase.FindAssets("t:Texture2D"); return new { success = true, count = guids.Length }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
