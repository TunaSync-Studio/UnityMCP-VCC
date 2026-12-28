---
name: vrc_physbone_audit
old_tool: vrc_physbone_audit
request_type: vrcPhysBoneAudit
description: "List the PhysBones of an avatar with the number of transforms each one moves, as VRChat counts them, with its colliders and how it treats forks. For the performance rank use the tool vrc_avatar_audit."
category: vrchat-avatar
tags: [vrchat, physbone, audit, vrcsdk]
params:
  - {name: avatarName, type: string, required: false, desc: "Name or path of an active object: an avatar, or only an outfit; empty = the selected object"}
kind: recipe
sync: sync
requires: [vrcsdk]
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
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var avatar = Resolve((string)args["avatarName"]);
if (avatar == null) return new { success = false, error = "avatarName required, or select an object" };
var type = T("VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBone");
if (type == null) return new { success = false, error = "the VRChat SDK in this project has no PhysBones" };
object Get(object o, string n) => o.GetType().GetField(n)?.GetValue(o);
var list = avatar.GetComponentsInChildren(type, true).Select(pb =>
{
    var set = Get(pb, "rootTransform") as Transform; var root = set != null ? set : pb.transform;
    type.GetMethod("InitTransforms").Invoke(pb, new object[] { true }); // the SDK counts the same way
    var colliders = ((System.Collections.IEnumerable)Get(pb, "colliders"))?.Cast<UnityEngine.Object>().ToList() ?? new List<UnityEngine.Object>();
    return new { path = At(pb.transform), root = At(root), transforms = ((System.Collections.ICollection)Get(pb, "bones")).Count, startsWithSeveralChains = root.childCount > 1, multiChildType = Get(pb, "multiChildType")?.ToString(), colliders = colliders.Count(c => c != null), missingColliders = colliders.Count(c => c == null), grabbable = Get(pb, "allowGrabbing")?.ToString(), parameter = Get(pb, "parameter") as string };
}).OrderByDescending(p => p.transforms).ToList();
var colliderType = T("VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBoneCollider");
return new { success = true, avatar = avatar.name, physBones = list.Count, transforms = list.Sum(p => p.transforms), colliders = colliderType == null ? 0 : avatar.GetComponentsInChildren(colliderType, true).Length,
    sameRoot = list.GroupBy(p => p.root).Where(g => g.Count() > 1).Select(g => new { root = g.Key, physBones = g.Select(p => p.path).ToArray() }).ToArray(), list = list.Take(100).ToArray(), note = "multiChildType Ignore keeps the bone at a fork still; First or Average let it move." };
```
