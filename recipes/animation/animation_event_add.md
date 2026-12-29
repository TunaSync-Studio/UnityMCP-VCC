---
name: animation_event_add
old_tool: animation_event_add
request_type: animationEventAdd
description: "Add an animation event (a function call at a time) to an animation clip."
category: animation
tags: [unity, animation, event]
params:
  - {name: clipPath, type: string, required: true, desc: "Asset path of the .anim clip"}
  - {name: functionName, type: string, required: true, desc: "Function to call on the scripts of the animated object"}
  - {name: time, type: number, required: false, desc: "Seconds from the start, default 0"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string clipPath = (string)args["clipPath"];
var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
if (clip == null) return new { success = false, error = "clipPath: no animation clip at '" + clipPath + "'" };
string functionName = (string)args["functionName"]; float time = (float?)args["time"] ?? 0f;
if (string.IsNullOrEmpty(functionName)) return new { success = false, error = "functionName required" };
if (time < 0f || time > clip.length) return new { success = false, error = "time: 0 to " + clip.length + " seconds, the length of the clip" };
if (!AssetDatabase.IsNativeAsset(clip)) return new { success = false, error = "this clip is inside a model file, a change would be lost at the next import: duplicate the clip first (Ctrl+D), or change it in the model's Animation tab" };
var events = AnimationUtility.GetAnimationEvents(clip).ToList();
events.Add(new AnimationEvent { time = time, functionName = functionName });
AnimationUtility.SetAnimationEvents(clip, events.OrderBy(e => e.time).ToArray());
EditorUtility.SetDirty(clip); AssetDatabase.SaveAssetIfDirty(clip);
return new { success = true, clipPath, functionName, time, totalEvents = events.Count };
```
