---
name: animator_state_create
old_tool: animator_state_create
request_type: animatorStateCreate
description: "Add a state to a layer of an Animator Controller, with an animation clip if you give one."
category: animation-animator
tags: [unity, animator, state]
params:
  - {name: controllerPath, type: string, required: true, desc: "Animator Controller, e.g. Assets/MyAvatar/FX.controller"}
  - {name: stateName, type: string, required: true, desc: "Name of the new state; must not exist in the layer yet"}
  - {name: layerIndex, type: integer, required: false, desc: "Layer number from the top, default 0"}
  - {name: clipPath, type: string, required: false, desc: "Animation clip, e.g. Assets/Anim/Idle.anim"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
string controllerPath = (string)args["controllerPath"];
var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
if (ac == null) return new { success = false, error = "controllerPath: no Animator Controller at '" + controllerPath + "'" };
int layerIndex = (int?)args["layerIndex"] ?? 0;
if (layerIndex < 0 || layerIndex >= ac.layers.Length) return new { success = false, error = "layerIndex: 0 to " + (ac.layers.Length - 1) };
string stateName = (string)args["stateName"], clipPath = (string)args["clipPath"];
if (string.IsNullOrEmpty(stateName)) return new { success = false, error = "stateName required" };
var clip = string.IsNullOrEmpty(clipPath) ? null : AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
if (clip == null && !string.IsNullOrEmpty(clipPath)) return new { success = false, error = "clipPath: no animation clip at '" + clipPath + "', nothing was added" };
var machine = ac.layers[layerIndex].stateMachine;
if (machine.states.Any(s => s.state.name == stateName)) return new { success = false, error = "the layer has a state with this name already: " + stateName };
var state = machine.AddState(stateName); state.motion = clip;
EditorUtility.SetDirty(ac); AssetDatabase.SaveAssetIfDirty(ac);
return new { success = true, controllerPath, layer = ac.layers[layerIndex].name, stateName = state.name, clip = clip != null ? clip.name : null, isDefaultState = machine.defaultState == state };
```
