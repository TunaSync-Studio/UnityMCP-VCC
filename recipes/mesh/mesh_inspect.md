---
name: mesh_inspect
old_tool: mesh_inspect
request_type: meshInspect
description: "Read a mesh of a GameObject (SkinnedMeshRenderer or MeshFilter): vertices, triangles, submeshes, blend shapes, bones and size."
category: mesh
tags: [unity, mesh]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
var go = Resolve((string)args["targetName"]);
if (go == null) return new { success = false, error = "targetName required, or select an object" };
var skinned = go.GetComponent<SkinnedMeshRenderer>(); var filter = go.GetComponent<MeshFilter>();
var mesh = skinned != null ? skinned.sharedMesh : filter != null ? filter.sharedMesh : null;
if (mesh == null) return new { success = false, error = go.name + " has no mesh" };
return new { success = true, name = mesh.name, asset = AssetDatabase.GetAssetPath(mesh), mesh.vertexCount, triangleCount = Enumerable.Range(0, mesh.subMeshCount).Sum(i => (long)mesh.GetIndexCount(i)) / 3, submeshCount = mesh.subMeshCount, blendshapeCount = mesh.blendShapeCount,
    boneCount = skinned != null ? skinned.bones.Length : 0, readable = mesh.isReadable, size = new[] { mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z } };
```
