---
name: vrc_quest_shader_audit
old_tool: vrc_quest_shader_audit
request_type: vrcQuestShaderAudit
description: "List the materials of an avatar whose shader VRChat does not allow on Android and iOS, by the list of the installed SDK."
category: vrchat-quest
tags: [vrchat, quest, shader]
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
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var avatar = Resolve((string)args["avatarName"]);
if (avatar == null) return new { success = false, error = "avatarName required, or select an object" };
var allowed = T("VRC.SDKBase.Validation.AvatarValidation")?.GetField("ShaderWhiteList")?.GetValue(null) as string[];
if (allowed == null) return new { success = false, error = "the VRChat SDK in this project has no list of mobile shaders" };
bool InBuild(Transform t) { for (; t != null; t = t.parent) if (t.CompareTag("EditorOnly")) return false; return true; }
var materials = avatar.GetComponentsInChildren<Renderer>(true).Where(x => InBuild(x.transform)).SelectMany(x => x.sharedMaterials).Where(m => m != null && m.shader != null).Distinct().ToList(); var bad = materials.Where(m => !allowed.Contains(m.shader.name)).ToList();
return new { success = true, avatar = avatar.name, ok = bad.Count == 0, materials = materials.Count, notAllowed = bad.Count, byShader = bad.GroupBy(m => m.shader.name).Select(g => new { shader = g.Key, materials = g.Select(m => m.name).ToArray() }).ToArray(), allowedShaders = allowed };
```
