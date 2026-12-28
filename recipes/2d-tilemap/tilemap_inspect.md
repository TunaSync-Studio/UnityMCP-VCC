---
name: tilemap_inspect
old_tool: tilemap_inspect
request_type: tilemapInspect
description: "List the tilemaps in the open scenes, inactive ones included, with the number of tiles in each."
category: 2d-tilemap
tags: [tilemap, 2d, tiles]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEngine.Tilemaps
string At(Component c) { var t = c.transform; var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var found = UnityEngine.Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(t => new { path = At(t), tiles = t.size.x * t.size.y == 0 ? 0 : t.GetTilesRangeCount(t.cellBounds.min, t.cellBounds.max - Vector3Int.one), size = t.size.ToString() }).OrderBy(t => t.path).ToArray();
return new { success = true, tilemapCount = found.Length, totalTiles = found.Sum(t => t.tiles), tilemaps = found.Take(100).ToArray() };
```
