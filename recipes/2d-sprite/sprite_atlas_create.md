---
name: sprite_atlas_create
old_tool: sprite_atlas_create
request_type: spriteAtlasCreate
description: "Create a sprite atlas (.spriteatlas), optionally with all sprites of a folder."
category: 2d-sprite
tags: [2d, sprite, atlas, ui, create]
params:
  - {name: outputPath, type: string, required: true, desc: "New asset, like Assets/UI/Icons.spriteatlas"}
  - {name: spritesFolder, type: string, required: false, desc: "Folder whose sprites go into the atlas, like Assets/UI/Icons"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.U2D, UnityEngine.U2D
string outputPath = (string)args["outputPath"];
if (string.IsNullOrEmpty(outputPath) || !outputPath.EndsWith(".spriteatlas") || !outputPath.StartsWith("Assets/")) return new { success = false, error = "outputPath required: a new file like Assets/UI/Icons.spriteatlas" };
if (File.Exists(outputPath)) return new { success = false, error = outputPath + " exists already, nothing was written" };
string spritesFolder = (string)args["spritesFolder"];
var atlas = new SpriteAtlas();
if (spritesFolder != null)
{
    if (!AssetDatabase.IsValidFolder(spritesFolder)) return new { success = false, error = "no folder " + spritesFolder };
    atlas.Add(new[] { AssetDatabase.LoadMainAssetAtPath(spritesFolder) });
}
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
AssetDatabase.CreateAsset(atlas, outputPath);
return new { success = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(outputPath) != null, outputPath, spritesFolder };
```
