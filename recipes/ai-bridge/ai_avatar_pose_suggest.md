---
name: ai_avatar_pose_suggest
old_tool: ai_avatar_pose_suggest
request_type: aiAvatarPoseSuggest
description: "How to pose a humanoid avatar by script and keep the pose as an animation clip."
category: ai-bridge
tags: [avatar, pose, humanoid, animation, clip, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
Look first: camera_capture {view:"scene", focus_target:"<avatar>"}. Turn bones and look again:
  Undo.RecordObject(bone, "Pose"); with bone = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm); bone.Rotate(0, 0, 70, Space.World);
As a clip: var pose = new HumanPose(); new HumanPoseHandler(animator.avatar, animator.transform).GetHumanPose(ref pose);
then one curve per muscle i with the value pose.muscles[i]:
  EditorCurveBinding.FloatCurve("", typeof(Animator), HumanTrait.MuscleName[i])
Fingers have other curve names: the muscle "Left Thumb 1 Stretched" is the curve "LeftHand.Thumb.1 Stretched".
VRChat plays hand poses in the Gesture layer and full body poses in the Action layer, not in FX.
```
