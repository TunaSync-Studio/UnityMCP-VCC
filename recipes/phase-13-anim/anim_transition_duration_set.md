---
name: anim_transition_duration_set
old_tool: anim_transition_duration_set
request_type: animTransitionDurationSet
description: "Set the duration of all transitions between states of an Animator Controller, in every layer and in sub-state machines. Transitions from Any State stay as they are."
category: phase-13-anim
tags: [animator, controller, transition, duration, blend]
params:
  - {name: controllerPath, type: string, required: true, desc: "Asset path of the .controller"}
  - {name: duration, type: number, required: false, desc: "default 0.25: seconds where Fixed Duration is on, otherwise a part of the clip"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
string controllerPath = (string)args["controllerPath"]; float duration = (float?)args["duration"] ?? 0.25f;
var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
if (ac == null) return new { success = false, error = "controllerPath: no Animator Controller at '" + controllerPath + "'" };
if (duration < 0f) return new { success = false, error = "duration: 0 or more" };
IEnumerable<AnimatorState> States(AnimatorStateMachine m) => m.states.Select(s => s.state).Concat(m.stateMachines.SelectMany(s => States(s.stateMachine)));
var all = ac.layers.Where(l => l.syncedLayerIndex < 0).SelectMany(l => States(l.stateMachine)).SelectMany(s => s.transitions).ToArray();
if (all.Length == 0) return new { success = false, error = "this controller has no transition between states" };
foreach (var t in all) { t.duration = duration; EditorUtility.SetDirty(t); }
EditorUtility.SetDirty(ac); AssetDatabase.SaveAssetIfDirty(ac);
return new { success = true, controllerPath, affected = all.Length, duration, inSeconds = all.Count(t => t.hasFixedDuration) };
```
