---
name: physics_layer_collision_matrix_get
old_tool: physics_layer_collision_matrix_get
request_type: physicsLayerCollisionMatrixGet
description: "Read which layers collide with each other: the number of pairs and the first 50, as layer numbers."
category: phase-13-physics
tags: [physics, project-settings, layer, collision-matrix]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { var matrix = new List<object>(); for (int i = 0; i < 32; i++) for (int k = i; k < 32; k++) if (!Physics.GetIgnoreLayerCollision(i, k)) matrix.Add(new { layerA = i, layerB = k }); return new { success = true, activePairs = matrix.Count, sample = matrix.Take(50).ToList() }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
