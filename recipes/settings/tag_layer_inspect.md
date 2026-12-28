---
name: tag_layer_inspect
old_tool: tag_layer_inspect
request_type: tagLayerInspect
description: "List the tags, the layers with their numbers and the sorting layers of the project."
category: settings
tags: [unity, tag, layer, sorting-layer]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
return new { success = true, tags = UnityEditorInternal.InternalEditorUtility.tags, layers = Enumerable.Range(0, 32).Where(i => LayerMask.LayerToName(i) != "").Select(i => i + ": " + LayerMask.LayerToName(i)).ToArray(), sortingLayers = SortingLayer.layers.Select(l => l.name).ToArray() };
```
