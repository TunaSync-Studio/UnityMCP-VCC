---
name: vrc_poly_count_audit
old_tool: vrc_poly_count_audit
request_type: vrcPolyCountAudit
description: "Count the triangles of an avatar or outfit, mesh by mesh, and the VRChat rank they give on PC and on Android/iOS. Objects tagged EditorOnly are left out."
category: vrchat-avatar
tags: [vrchat, polycount, triangles, rank, quest]
params:
  - {name: avatarName, type: string, required: false, desc: "Name or path of an active object: an avatar, or only an outfit; empty = the selected object"}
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
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var avatar = Resolve((string)args["avatarName"]);
if (avatar == null) return new { success = false, error = "avatarName required, or select an object" };
bool Ships(Transform t) { for (; t != null; t = t.parent) if (t.CompareTag("EditorOnly")) return false; return true; }
var meshes = avatar.GetComponentsInChildren<Renderer>(true).Where(x => Ships(x.transform)).Select(x => { var f = x.GetComponent<MeshFilter>(); return (x, mesh: x is SkinnedMeshRenderer s ? s.sharedMesh : x is MeshRenderer && f != null ? f.sharedMesh : null); }).Where(x => x.mesh != null)
    .Select(x => new { path = At(x.x.transform), triangles = Enumerable.Range(0, x.mesh.subMeshCount).Where(i => x.mesh.GetTopology(i) == MeshTopology.Triangles).Sum(i => (long)x.mesh.GetIndexCount(i)) / 3 }).OrderByDescending(m => m.triangles).ToList();
long total = meshes.Sum(m => m.triangles); string Rank(params int[] limits) { var names = new[] { "Excellent", "Good", "Medium", "Poor" }; for (int i = 0; i < 4; i++) if (total <= limits[i]) return names[i]; return "VeryPoor"; }
return new { success = true, avatar = avatar.name, triangles = total, pcRank = Rank(32000, 70000, 70000, 70000), mobileRank = Rank(7500, 10000, 15000, 20000), meshes = meshes.Take(50).ToArray(), note = "The rank of the whole avatar is the worst of all categories: see the tool vrc_avatar_audit." };
```
