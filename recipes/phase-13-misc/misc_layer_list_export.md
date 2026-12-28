---
name: misc_layer_list_export
old_tool: misc_layer_list_export
request_type: miscLayerListExport
description: "List the project's layer names."
category: phase-13-misc
tags: [project, layer, list]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { return new { success = true, layers = UnityEditorInternal.InternalEditorUtility.layers }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
