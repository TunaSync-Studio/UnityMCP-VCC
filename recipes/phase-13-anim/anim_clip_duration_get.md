---
name: anim_clip_duration_get
old_tool: anim_clip_duration_get
request_type: animClipDurationGet
description: "Read an AnimationClip's length, frame rate, frame count and loop setting."
category: phase-13-anim
tags: [animation, clip, length, duration, loop]
params:
  - {name: clipPath, type: string, required: true, desc: "Asset path of the .anim clip"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string clipPath = (string)args["clipPath"];
var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
if (clip == null) return new { success = false, error = "clipPath: no animation clip at '" + clipPath + "'" };
return new { success = true, clipPath, clip.length, clip.frameRate, frameCount = Mathf.RoundToInt(clip.length * clip.frameRate), loopTime = AnimationUtility.GetAnimationClipSettings(clip).loopTime };
```
