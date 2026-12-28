---
name: sprite_packer_audit
old_tool: sprite_packer_audit
request_type: spritePackerAudit
description: "List the sprite atlases of the project with their number of sprites, and say whether Unity packs atlases at all."
category: 2d-sprite
tags: [unity, sprite, atlas]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEngine.U2D
var list = AssetDatabase.FindAssets("t:SpriteAtlas").Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p).Select(p => (p, a: AssetDatabase.LoadAssetAtPath<SpriteAtlas>(p))).Where(x => x.a != null).Select(x => new { path = x.p, sprites = x.a.spriteCount, x.a.isVariant }).ToArray();
return new { success = true, packing = EditorSettings.spritePackerMode.ToString(), count = list.Length, atlases = list };
```
