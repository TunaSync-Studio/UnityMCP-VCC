---
name: vrc_avatar_eye_test
old_tool: vrc_avatar_eye_test
request_type: vrcAvatarEyeTest
description: "Check whether the eyes of an avatar can move in VRChat: the eye bones of the humanoid rig and the eye look settings of the avatar descriptor."
category: vrchat-ik
tags: [vrchat, avatar, eye, eyelook, bone]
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
var animator = avatar.GetComponent<Animator>(); bool human = animator != null && animator.isHuman; string Bone(HumanBodyBones b) { var t = human ? animator.GetBoneTransform(b) : null; return t != null ? t.name : null; }
var descriptor = avatar.GetComponents<MonoBehaviour>().FirstOrDefault(c => c != null && c.GetType().Name == "VRCAvatarDescriptor"); if (descriptor == null) return new { success = true, avatar = avatar.name, ok = false, humanoid = human, leftEyeBone = Bone(HumanBodyBones.LeftEye), rightEyeBone = Bone(HumanBodyBones.RightEye), hint = "no VRChat avatar descriptor on this object" };
var so = new SerializedObject(descriptor); string Eye(string side) { var t = so.FindProperty("customEyeLookSettings." + side)?.objectReferenceValue as Transform; return t != null ? t.name : null; }
bool on = so.FindProperty("enableEyeLook")?.boolValue ?? false; string left = Eye("leftEye"), right = Eye("rightEye");
return new { success = true, avatar = avatar.name, ok = on && left != null && right != null, humanoid = human, leftEyeBone = Bone(HumanBodyBones.LeftEye), rightEyeBone = Bone(HumanBodyBones.RightEye), eyeLookOn = on, eyeLookLeft = left, eyeLookRight = right, hint = !on ? "Eye Look is off in the avatar descriptor: the eyes stay still" : left == null || right == null ? "Eye Look has no transform for " + (left == null ? right == null ? "both eyes" : "the left eye" : "the right eye") : null };
```
