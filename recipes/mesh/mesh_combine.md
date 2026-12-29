---
name: mesh_combine
old_tool: mesh_combine
request_type: meshCombine
description: "Combine the active MeshRenderers below an object into one new mesh asset with one submesh per material, and put it on a new object. The originals stay visible so you can check the copy."
category: mesh
tags: [unity, mesh, combine]
params:
  - {name: rootName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: outputPath, type: string, required: true, desc: "New mesh asset, e.g. Assets/Meshes/Shelf.asset"}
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
var root = Resolve((string)args["rootName"]); string outputPath = (string)args["outputPath"];
if (root == null) return new { success = false, error = "rootName required, or select an object" };
if (string.IsNullOrEmpty(outputPath) || !outputPath.StartsWith("Assets/") || !outputPath.EndsWith(".asset")) return new { success = false, error = "outputPath required: a new file like Assets/Meshes/Shelf.asset" };
if (File.Exists(outputPath)) return new { success = false, error = outputPath + " exists already, nothing was written" };
var materials = new List<Material>(); var parts = new List<List<CombineInstance>>(); var locked = new List<string>(); int sources = 0;
var extra = new List<string>();
foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
{
    var filter = renderer.GetComponent<MeshFilter>(); var mesh = filter != null ? filter.sharedMesh : null;
    if (mesh == null || !renderer.enabled) continue;
    if (!mesh.isReadable) { locked.Add(renderer.name); continue; }
    var own = renderer.sharedMaterials; sources++;
    if (own.Length > mesh.subMeshCount) extra.Add(renderer.name); // Extra slots draw the last submesh again.
    for (int i = 0; i < mesh.subMeshCount; i++)
    {
        var material = own.Length == 0 ? null : own[Mathf.Min(i, own.Length - 1)]; int m = materials.IndexOf(material);
        if (m < 0) { m = materials.Count; materials.Add(material); parts.Add(new List<CombineInstance>()); }
        parts[m].Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = root.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix });
    }
}
if (locked.Count > 0) return new { success = false, error = "nothing was written: turn on Read/Write in the import settings of these meshes first", objects = locked };
if (sources < 2) return new { success = false, error = "fewer than two active MeshRenderers below " + root.name };
Mesh Merge(CombineInstance[] list, bool one) { var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.CombineMeshes(list, one, one); return m; }
var perMaterial = parts.Select(p => new CombineInstance { mesh = Merge(p.ToArray(), true) }).ToArray();
var combined = Merge(perMaterial, false); combined.name = Path.GetFileNameWithoutExtension(outputPath); combined.RecalculateBounds();
foreach (var p in perMaterial) UnityEngine.Object.DestroyImmediate(p.mesh);
Directory.CreateDirectory(Path.GetDirectoryName(outputPath)); AssetDatabase.CreateAsset(combined, outputPath); AssetDatabase.SaveAssetIfDirty(combined);
var go = new GameObject(root.name + " combined"); Undo.RegisterCreatedObjectUndo(go, "MCP combine meshes");
go.transform.SetParent(root.transform.parent, false); go.transform.SetPositionAndRotation(root.transform.position, root.transform.rotation); go.transform.localScale = root.transform.localScale;
go.AddComponent<MeshFilter>().sharedMesh = combined; go.AddComponent<MeshRenderer>().sharedMaterials = materials.ToArray();
return new { success = true, outputPath, newObject = go.name, sourceRenderers = sources, combined.vertexCount, submeshes = materials.Select(m => m != null ? m.name : "(none)").ToArray(),
    warning = extra.Count == 0 ? null : "The combined copy lacks the extra material passes on " + string.Join(", ", extra) + ". Keep the originals visible until you check the copy." };
```
