---
name: tilemap_layer_setup
old_tool: tilemap_layer_setup
request_type: tilemapLayerSetup
description: "List the Grid components (the parents of tilemaps) in the open scenes, inactive ones included."
category: 2d-tilemap
tags: [tilemap, 2d, grid]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string At(Component c) { var t = c.transform; var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var found = UnityEngine.Object.FindObjectsByType<Grid>(FindObjectsInactive.Include, FindObjectsSortMode.None);
return new { success = true, count = found.Length, objects = found.Select(c => new { path = At(c), active = c.gameObject.activeInHierarchy }).OrderBy(c => c.path).Take(100).ToArray() };
```
