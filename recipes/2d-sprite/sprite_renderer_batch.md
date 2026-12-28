---
name: sprite_renderer_batch
old_tool: sprite_renderer_batch
request_type: spriteRendererBatch
description: "List the SpriteRenderers in the open scenes, inactive ones included."
category: 2d-sprite
tags: [sprite, 2d, list]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string At(Component c) { var t = c.transform; var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var found = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
return new { success = true, count = found.Length, objects = found.Select(c => new { path = At(c), active = c.gameObject.activeInHierarchy }).OrderBy(c => c.path).Take(100).ToArray() };
```
