---
name: vrc_humanoid_avatar_check
old_tool: vrc_humanoid_avatar_check
request_type: vrcHumanoidAvatarCheck
description: "Check that an avatar's Animator has a valid humanoid Avatar, which VRChat needs for full-body avatars."
category: vrchat-ik
tags: [vrchat, avatar, humanoid, rig, bones, full-body]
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
var avatar = Resolve((string)args["avatarName"]);
if (avatar == null) return new { success = false, error = "avatarName required, or select an object" };
var animator = avatar.GetComponent<Animator>();
if (animator == null) return new { success = false, error = avatar.name + " has no Animator" };
var a = animator.avatar; bool ok = a != null && a.isValid && a.isHuman;
return new { success = true, avatar = avatar.name, ok, avatarAsset = a != null ? AssetDatabase.GetAssetPath(a) : null, valid = a != null && a.isValid, humanoid = a != null && a.isHuman, hint = ok ? null : a == null ? "assign an Avatar to the Animator: set the model's Rig to Humanoid" : "set Animation Type to Humanoid in the Rig tab of the model" };
```
