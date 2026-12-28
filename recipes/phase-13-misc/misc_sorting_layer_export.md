---
name: misc_sorting_layer_export
old_tool: misc_sorting_layer_export
request_type: miscSortingLayerExport
description: "List the project's sorting layers."
category: phase-13-misc
tags: [project, sorting-layer, list]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { return new { success = true, sortingLayers = SortingLayer.layers.Select(l => l.name).ToArray() }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
