---
name: tilemap_palette_create
old_tool: tilemap_palette_create
request_type: tilemapPaletteCreate
description: "List the tile palettes of the project (prefabs with a GridPalette). New ones are made in Window > 2D > Tile Palette."
category: 2d-tilemap
tags: [tilemap, 2d, palette]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var paths = AssetDatabase.FindAssets("t:Prefab").Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<GridPalette>().Any()).OrderBy(p => p).ToArray();
return new { success = true, count = paths.Length, palettes = paths };
```
