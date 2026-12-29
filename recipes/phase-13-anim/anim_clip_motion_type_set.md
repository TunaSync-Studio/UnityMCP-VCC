---
name: anim_clip_motion_type_set
old_tool: anim_clip_motion_type_set
request_type: animClipMotionTypeSet
description: "Which AnimationClipSettings fields hold a clip's root motion offsets, and how to save them."
category: phase-13-anim
tags: [animation, clip, root-motion, settings, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
var s = AnimationUtility.GetAnimationClipSettings(clip);
s.cycleOffset, s.orientationOffsetY and s.level are the root motion offsets (cycle, rotation, height);
s.keepOriginalOrientation / keepOriginalPositionY / keepOriginalPositionXZ choose "Original" in the Inspector.
AnimationUtility.SetAnimationClipSettings(clip, s); EditorUtility.SetDirty(clip); AssetDatabase.SaveAssetIfDirty(clip);
```
