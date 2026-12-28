---
name: vrc_blendshape_match
old_tool: vrc_blendshape_match
request_type: vrcBlendshapeMatch
description: "Copy the blend shape weights of one mesh to another by name, for example from the old face to the new one. Lists the shapes that the target does not have. Undo brings the old weights back."
category: vrchat-avatar
tags: [vrchat, blendshape, chimera]
params:
  - {name: sourceName, type: string, required: true, desc: "Active object to copy from; give a path like AvatarA/Body when both have the same name"}
  - {name: targetName, type: string, required: true, desc: "Active object to copy to, like AvatarB/Body"}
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
string sourceName = (string)args["sourceName"], targetName = (string)args["targetName"];
SkinnedMeshRenderer Find(string n) { var g = Named(n); var s = g != null ? g.GetComponent<SkinnedMeshRenderer>() : null; if (s == null || s.sharedMesh == null) throw new ArgumentException("no active object with a skinned mesh named '" + n + "'"); return s; }
var source = Find(sourceName); var to = Find(targetName);
if (source == to) return new { success = false, error = "both names lead to the same object, " + source.name + ": give paths like AvatarA/Body and AvatarB/Body" };
Undo.RecordObject(to, "MCP blend shape weights");
int matched = 0, changed = 0; var missing = new List<string>();
for (int i = 0; i < source.sharedMesh.blendShapeCount; i++)
{
    string name = source.sharedMesh.GetBlendShapeName(i); int k = to.sharedMesh.GetBlendShapeIndex(name); float weight = source.GetBlendShapeWeight(i);
    if (k < 0) { missing.Add(name); continue; }
    matched++; if (to.GetBlendShapeWeight(k) != weight) { to.SetBlendShapeWeight(k, weight); changed++; }
}
return new { success = matched > 0, error = matched > 0 ? null : "the two meshes have no blend shape name in common", source = source.name, target = to.name, matched, changed, missingCount = missing.Count, missingOnTarget = missing.Take(100).ToArray() };
```
