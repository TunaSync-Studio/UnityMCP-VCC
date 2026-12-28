---
name: anim_clip_frame_count_get
old_tool: anim_clip_frame_count_get
request_type: animClipFrameCountGet
description: "Read how many frames an AnimationClip has (length x frame rate)."
category: phase-13-anim
tags: [animation, clip, frames]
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
return new { success = true, clipPath, frames = Mathf.RoundToInt(clip.length * clip.frameRate), clip.frameRate };
```
