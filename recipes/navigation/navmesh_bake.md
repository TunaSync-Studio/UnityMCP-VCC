---
name: navmesh_bake
old_tool: navmesh_bake
request_type: navMeshBake
description: "Bake the NavMesh of the open scene with Unity's built-in baker. It uses only objects marked Navigation Static; scenes with NavMeshSurface components bake from there."
category: navigation
tags: [unity, navmesh]
params: []
kind: recipe
sync: job
requires: []
qa: review
---
```csharp
// requires-using: UnityEngine.AI

#pragma warning disable 618
UnityEditor.AI.NavMeshBuilder.BuildNavMesh();
#pragma warning restore 618
int triangles = NavMesh.CalculateTriangulation().indices.Length / 3;
return new { success = triangles > 0, error = triangles > 0 ? null : "the NavMesh is empty: mark the floors as Navigation Static first", triangles };
```
