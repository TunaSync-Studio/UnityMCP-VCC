---
name: vrc_avatar_handoff_audit
old_tool: vrc_avatar_handoff_audit
request_type: vrcAvatarHandoffAudit
description: "Look an avatar over before you give it to somebody: meshes, materials, bones, PhysBones, shaders, and what is broken - missing scripts, empty material slots, shaders that do not compile. For ranks use the tool vrc_avatar_audit."
category: vrchat-avatar
tags: [vrchat, audit, handoff, missing-script, vrcsdk]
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
var renderers = avatar.GetComponentsInChildren<Renderer>(true); var pbType = T("VRC.Dynamics.VRCPhysBoneBase");
var materials = renderers.SelectMany(x => x.sharedMaterials).Where(m => m != null).Distinct().ToList();
var broken = materials.Where(m => m.shader == null || m.shader.name == "Hidden/InternalErrorShader" || ShaderUtil.ShaderHasError(m.shader)).Select(m => m.name).ToArray();
var missing = avatar.GetComponentsInChildren<Transform>(true).Where(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0).Select(At).ToArray();
var empty = renderers.Where(x => !(x is ParticleSystemRenderer) && x.sharedMaterials.Any(m => m == null)).Select(x => At(x.transform)).ToArray();
var noMesh = avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.sharedMesh == null).Select(s => At(s.transform)).ToArray();
return new { success = true, avatar = avatar.name, ok = broken.Length + missing.Length + empty.Length + noMesh.Length == 0, skinnedMeshes = renderers.Count(x => x is SkinnedMeshRenderer), meshRenderers = renderers.Count(x => x is MeshRenderer), materials = materials.Count, bones = avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(s => s.bones).Where(b => b != null).Distinct().Count(), gameObjects = avatar.GetComponentsInChildren<Transform>(true).Length, physBones = pbType == null ? 0 : avatar.GetComponentsInChildren(pbType, true).Length,
    shaders = materials.Where(m => m.shader != null).GroupBy(m => m.shader.name).OrderByDescending(g => g.Count()).Select(g => new { shader = g.Key, materials = g.Count() }).ToArray(), brokenShaders = broken, missingScripts = missing.Take(50).ToArray(), emptyMaterialSlots = empty.Take(50).ToArray(), skinnedMeshesWithoutMesh = noMesh };
```
