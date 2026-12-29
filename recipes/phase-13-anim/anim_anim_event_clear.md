---
name: anim_anim_event_clear
old_tool: anim_anim_event_clear
request_type: animAnimEventClear
description: "Remove all animation events from an AnimationClip asset."
category: phase-13-anim
tags: [animation, clip, event, clear]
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
if (!AssetDatabase.IsNativeAsset(clip)) return new { success = false, error = "this clip is inside a model file, a change would be lost at the next import: duplicate the clip first (Ctrl+D), or change it in the model's Animation tab" };
int removed = AnimationUtility.GetAnimationEvents(clip).Length;
AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);
EditorUtility.SetDirty(clip); AssetDatabase.SaveAssetIfDirty(clip);
return new { success = true, clipPath, removed };
```
