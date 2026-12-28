---
name: anim_anim_event_list
old_tool: anim_anim_event_list
request_type: animAnimEventList
description: "List the animation events of an AnimationClip: time, function name and arguments."
category: phase-13-anim
tags: [animation, clip, event, list]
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
var events = AnimationUtility.GetAnimationEvents(clip).Select(e => new { e.time, e.functionName, e.stringParameter, e.floatParameter, e.intParameter, objectParameter = e.objectReferenceParameter != null ? AssetDatabase.GetAssetPath(e.objectReferenceParameter) : null }).ToArray();
return new { success = true, count = events.Length, events };
```
