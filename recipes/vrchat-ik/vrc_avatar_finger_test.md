---
name: vrc_avatar_finger_test
old_tool: vrc_avatar_finger_test
request_type: vrcAvatarFingerTest
description: "List the finger bones that the humanoid rig of an avatar does not know. Those fingers do not move with hand signs."
category: vrchat-ik
tags: [vrchat, avatar, finger, bone, humanoid]
params:
  - {name: avatarName, type: string, required: false, desc: "Name or path of the active avatar root; empty = the selected object"}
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
var avatar = Resolve((string)args["avatarName"]); if (avatar == null) return new { success = false, error = "avatarName required, or select an object" };
var animator = avatar.GetComponent<Animator>(); if (animator == null || !animator.isHuman) return new { success = false, error = avatar.name + (animator == null ? " has no Animator" : " is not a humanoid: set Animation Type to Humanoid in the Rig tab of the model") };
var missing = Enumerable.Range((int)HumanBodyBones.LeftThumbProximal, 30).Select(i => (HumanBodyBones)i).Where(b => animator.GetBoneTransform(b) == null).Select(b => b.ToString()).ToArray();
return new { success = true, avatar = avatar.name, ok = missing.Length == 0, found = 30 - missing.Length, expected = 30, missing };
```
