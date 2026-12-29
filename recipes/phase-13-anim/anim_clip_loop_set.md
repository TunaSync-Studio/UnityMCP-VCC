---
name: anim_clip_loop_set
old_tool: anim_clip_loop_set
request_type: animClipLoopSet
description: "Turn Loop Time of an AnimationClip on or off."
category: phase-13-anim
tags: [animation, clip, loop]
params:
  - {name: clipPath, type: string, required: true, desc: "Asset path of the .anim clip"}
  - {name: loop, type: boolean, required: true, desc: "true = on, false = off"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string clipPath = (string)args["clipPath"];
var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
if (clip == null) return new { success = false, error = "clipPath: no animation clip at '" + clipPath + "'" };
if (args["loop"] == null) return new { success = false, error = "loop required: true or false" };
if (!AssetDatabase.IsNativeAsset(clip)) return new { success = false, error = "this clip is inside a model file, a change would be lost at the next import: duplicate the clip first (Ctrl+D), or change it in the model's Animation tab" };
var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = (bool)args["loop"];
AnimationUtility.SetAnimationClipSettings(clip, settings);
EditorUtility.SetDirty(clip); AssetDatabase.SaveAssetIfDirty(clip);
return new { success = true, clipPath, loop = settings.loopTime };
```
