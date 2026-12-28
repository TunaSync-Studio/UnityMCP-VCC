---
name: terrain_tree_scatter
old_tool: terrain_tree_scatter
request_type: terrainTreeScatter
description: "Read the trees and grass of one terrain: which prototypes it has and how many trees of each are placed. Changes nothing."
category: terrain
tags: [unity, terrain, tree]
params:
  - {name: terrainName, type: string, required: false, desc: "Name of the active terrain object; empty = the only one in the open scenes"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string terrainName = (string)args["terrainName"]; var all = UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None);
var fits = string.IsNullOrEmpty(terrainName) ? all : all.Where(t => t.name == terrainName).ToArray();
if (fits.Length != 1) return new { success = false, error = fits.Length == 0 ? "no terrain" + (string.IsNullOrEmpty(terrainName) ? "" : " named '" + terrainName + "'") + " in the open scenes" : "several terrains fit, give the name of one", terrains = all.Select(t => t.name).ToArray() };
var terrain = fits[0]; var data = terrain.terrainData; if (data == null) return new { success = false, error = terrain.name + " has no terrain data" };
var placed = data.treeInstances.GroupBy(i => i.prototypeIndex).ToDictionary(g => g.Key, g => g.Count());
return new { success = true, terrain = terrain.name, treeInstances = data.treeInstanceCount, trees = data.treePrototypes.Select((p, i) => new { prefab = p.prefab != null ? p.prefab.name : null, placed = placed.TryGetValue(i, out var n) ? n : 0 }).ToArray(), details = data.detailPrototypes.Select(p => p.prototype != null ? p.prototype.name : p.prototypeTexture != null ? p.prototypeTexture.name : null).ToArray() };
```
