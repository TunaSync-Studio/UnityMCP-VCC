---
name: terrain_paint_heightmap
old_tool: terrain_paint_heightmap
request_type: terrainPaintHeightmap
description: "List the terrains of the open scenes, inactive ones included, with size, resolutions, layers and highest point. Changes nothing."
category: terrain
tags: [unity, terrain, heightmap]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var list = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(t => { var d = t.terrainData; return new { path = At(t.transform), active = t.gameObject.activeInHierarchy, data = d != null ? AssetDatabase.GetAssetPath(d) : null, size = d != null ? d.size.ToString() : null, highest = d != null ? d.bounds.max.y : 0f, heightmapResolution = d != null ? d.heightmapResolution : 0, alphamapResolution = d != null ? d.alphamapResolution : 0, layers = d != null ? d.terrainLayers.Select(l => l != null ? l.name : null).ToArray() : null }; }).ToArray();
return new { success = true, count = list.Length, terrains = list };
```
