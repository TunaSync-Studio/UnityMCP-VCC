---
name: vrc_avatar_hand_pose_setup
old_tool: vrc_avatar_hand_pose_setup
request_type: vrcAvatarHandPoseSetup
description: "Check that a humanoid avatar has both hand bones. Changes nothing."
category: phase-13-vrcavatar
tags: [vrchat, avatar, humanoid, hand, check]
params:
  - {name: avatarName, type: string, required: false, desc: "Name or path of the active avatar root; empty = the selected object"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
// --- injected helper shims (from Phase19RealHandler.cs) ---
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
// --- end shims ---
try
{
    var argd = args.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>();
    var avatar = Resolve(argd?.TryGetValue("avatarName", out var an) == true ? an?.ToString() : null);
    if (avatar == null) { return new { success = false, error = "avatarName required, or select an object" };  }
    var anim = avatar.GetComponent<Animator>();
    if (anim == null || !anim.isHuman) { return new { success = false, error = "Animator not humanoid" };  }
    var leftHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
    var rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
    return new { success = true, avatar = avatar.name, leftHandBone = leftHand?.name, rightHandBone = rightHand?.name, ready = leftHand != null && rightHand != null };
}
catch (Exception e) { return new { success = false, error = e.Message }; }
```
