---
name: animator_state_inspect
old_tool: animator_state_inspect
request_type: animatorStateInspect
description: "List the layers, states and parameters of an Animator Controller, states in sub-state machines included, with their clips and the number of transitions."
category: animation
tags: [unity, animator, fsm, inspect]
params:
  - {name: controllerPath, type: string, required: true, desc: "Animator Controller, e.g. Assets/MyAvatar/FX.controller"}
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
IEnumerable<(string path, AnimatorState state)> States(AnimatorStateMachine m, string at) => m.states.Select(s => (at + s.state.name, s.state)).Concat(m.stateMachines.SelectMany(s => States(s.stateMachine, at + s.stateMachine.name + "/")));
int Transitions(AnimatorStateMachine m) => m.anyStateTransitions.Length + m.entryTransitions.Length + m.states.Sum(s => s.state.transitions.Length) + m.stateMachines.Sum(s => m.GetStateMachineTransitions(s.stateMachine).Length + Transitions(s.stateMachine));
var layers = ac.layers.Select((l, i) =>
{
    var states = States(l.stateMachine, "").ToList();
    return new { index = i, l.name, weight = i == 0 ? 1f : l.defaultWeight, blending = l.blendingMode.ToString(), mask = l.avatarMask != null ? l.avatarMask.name : null, syncedWith = l.syncedLayerIndex >= 0 ? ac.layers[l.syncedLayerIndex].name : null,
        defaultState = l.stateMachine.defaultState != null ? l.stateMachine.defaultState.name : null, stateCount = states.Count, transitionCount = Transitions(l.stateMachine), anyStateTransitions = l.stateMachine.anyStateTransitions.Length,
        states = states.Select(s => new { name = s.path, motion = s.state.motion != null ? s.state.motion.name + (s.state.motion is BlendTree ? " (blend tree)" : "") : null, s.state.speed, writeDefaults = s.state.writeDefaultValues, transitions = s.state.transitions.Length }).ToArray() };
}).ToArray();
var parameters = ac.parameters.Select(p => new { p.name, type = p.type.ToString(), defaultValue = p.type == AnimatorControllerParameterType.Bool ? p.defaultBool : p.type == AnimatorControllerParameterType.Float ? p.defaultFloat : p.type == AnimatorControllerParameterType.Int ? (object)p.defaultInt : null }).ToArray();
return new { success = true, controllerPath, layerCount = layers.Length, parameterCount = parameters.Length, layers, parameters };
```
