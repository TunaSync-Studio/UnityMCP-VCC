---
name: skinned_mesh_weight_paint_copy
old_tool: skinned_mesh_weight_paint_copy
request_type: skinnedMeshWeightPaintCopy
description: "Compare the bones of two skinned meshes by name: which ones both use and which ones only one of them has, for example before a weight transfer. Changes nothing; weights are transferred in Blender (Data Transfer)."
category: mesh-bone
tags: [unity, skin, weight, bone, compare, blender]
params:
  - {name: sourceName, type: string, required: true, desc: "Name or path of the active object with the skinned mesh to compare from"}
  - {name: targetName, type: string, required: true, desc: "Name or path of the active object with the other skinned mesh"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
GameObject Named(string n)
{
    if (string.IsNullOrEmpty(n)) return null;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
SkinnedMeshRenderer Skin(string key) { var g = Named((string)args[key]); if (g == null) throw new ArgumentException(key + " required"); return g.TryGetComponent(out SkinnedMeshRenderer s) ? s : throw new ArgumentException(key + ": " + g.name + " has no Skinned Mesh Renderer"); }
var a = Skin("sourceName"); var b = Skin("targetName");
string[] Bones(SkinnedMeshRenderer s) => s.bones.Where(t => t != null).Select(t => t.name).Distinct().ToArray();
var x = Bones(a); var y = Bones(b);
return new { success = true, source = a.name, target = b.name, sourceBones = a.bones.Length, targetBones = b.bones.Length, inBoth = x.Intersect(y).Count(), onlyInSource = x.Except(y).Take(100).ToArray(), onlyInTarget = y.Except(x).Take(100).ToArray(), emptyBones = a.bones.Count(t => t == null) + b.bones.Count(t => t == null),
    note = "Nothing was changed. For the weights use Blender's Data Transfer modifier (vertex groups by name) and export the mesh again." };
```
