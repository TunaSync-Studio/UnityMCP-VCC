---
name: vrc_i_k_setup
old_tool: vrc_i_k_setup
request_type: vrcIKSetup
description: "Check the bones that VRChat's IK moves: which of hips, spine, chest, neck, head, shoulders, arms, hands, legs and feet are not mapped, and which optional ones are missing."
category: vrchat-ik
tags: [vrchat, avatar, ik, humanoid, bones, rig]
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
if (!animator.isHuman) return new { success = true, avatar = avatar.name, ok = false, humanoid = false, hint = "set Animation Type to Humanoid in the Rig tab of the model" };
var needed = new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head, HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot };
var optional = new[] { HumanBodyBones.UpperChest, HumanBodyBones.LeftToes, HumanBodyBones.RightToes, HumanBodyBones.LeftEye, HumanBodyBones.RightEye, HumanBodyBones.Jaw };
string[] Missing(HumanBodyBones[] bones) => bones.Where(b => animator.GetBoneTransform(b) == null).Select(b => b.ToString()).ToArray();
var missing = Missing(needed);
return new { success = true, avatar = avatar.name, ok = missing.Length == 0, humanoid = true, missing, optionalMissing = Missing(optional), fingers = Enumerable.Range((int)HumanBodyBones.LeftThumbProximal, 30).Count(i => animator.GetBoneTransform((HumanBodyBones)i) != null) + " of 30" };
```
