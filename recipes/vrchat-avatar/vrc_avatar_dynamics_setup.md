---
name: vrc_avatar_dynamics_setup
old_tool: vrc_avatar_dynamics_setup
request_type: vrcAvatarDynamicsSetup
description: "Count PhysBones, colliders, contacts and constraints of an avatar, or replace its Unity constraints by VRChat constraints the way the SDK does. Undo brings them back."
category: vrchat-avatar
tags: [vrchat, physbone, constraint, dynamics, vrcsdk]
params:
  - {name: avatarName, type: string, required: false, desc: "Name of the avatar's active object, or of any object in it; empty = the selected object"}
  - {name: mode, type: string, required: false, desc: "enum: report|convert - default report"}
  - {name: convertClips, type: boolean, required: false, desc: "For convert: also change the avatar's animation clips that drive the replaced constraints, default true"}
kind: recipe
sync: sync
requires: [vrcsdk]
qa: review
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
GameObject Avatar(string n)
{
    var type = T("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor"); if (type == null) throw new ArgumentException("the VRChat Avatars SDK is not in this project");
    var g = Selection.activeGameObject; if (string.IsNullOrEmpty(n) && g == null) throw new ArgumentException("avatarName required, or select the avatar");
    if (!string.IsNullOrEmpty(n))
    {
        var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
        if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
        if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
        g = same[0].t.gameObject;
    }
    var d = g.GetComponentInParent(type, true); if (d == null) throw new ArgumentException(g.name + " is not part of an avatar: there is no VRCAvatarDescriptor on it or above it"); return d.gameObject;
}
var avatar = Avatar((string)args["avatarName"]);
string mode = (string)args["mode"] ?? "report"; int N(string type) { var t = T(type); return t == null ? 0 : avatar.GetComponentsInChildren(t, true).Length; }
if (mode != "report" && mode != "convert") return new { success = false, error = "mode: report or convert" };
UnityEngine.Animations.IConstraint[] Unity() => avatar.GetComponentsInChildren<UnityEngine.Animations.IConstraint>(true);
object Count() => new { physBones = N("VRC.Dynamics.VRCPhysBoneBase"), physBoneColliders = N("VRC.Dynamics.VRCPhysBoneColliderBase"), contacts = N("VRC.Dynamics.ContactBase"), vrcConstraints = N("VRC.Dynamics.VRCConstraintBase"), unityConstraints = Unity().Length };
var before = Count(); var old = Unity();
if (mode == "report" || old.Length == 0) return new { success = true, avatar = avatar.name, mode, converted = 0, now = before };
var convert = T("VRC.SDK3.Avatars.AvatarDynamicsSetup")?.GetMethod("DoConvertUnityConstraints");
if (convert == null) return new { success = false, error = "this SDK cannot convert constraints: it needs 3.7.0 or newer" };
bool issues = (bool)convert.Invoke(null, new object[] { old, avatar.GetComponent(T("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor")), (bool?)args["convertClips"] ?? true });
int left = Unity().Length;
return new { success = left == 0, error = left == 0 ? null : left + " Unity constraints are left, see the console", avatar = avatar.name, mode, converted = old.Length - left, before, now = Count(), warning = issues ? "the SDK reported issues in the console, for example two constraints of one type on the same object" : null };
```
