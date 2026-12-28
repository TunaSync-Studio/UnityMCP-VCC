---
name: animator_transition_create
old_tool: animator_transition_create
request_type: animatorTransitionCreate
description: "Add a transition between two states of an Animator Controller layer, with one condition. Without a condition it fires when the clip has ended (exit time), because Unity ignores a transition that has neither."
category: animation-animator
tags: [unity, animator, transition]
params:
  - {name: controllerPath, type: string, required: true, desc: "Animator Controller, e.g. Assets/MyAvatar/FX.controller"}
  - {name: fromState, type: string, required: true, desc: "Name of the state it starts from, or Any State"}
  - {name: toState, type: string, required: true, desc: "Name of the state it goes to, or Exit"}
  - {name: layerIndex, type: integer, required: false, desc: "Layer number from the top, default 0"}
  - {name: parameter, type: string, required: false, desc: "Parameter of the condition; empty = after the clip has ended"}
  - {name: mode, type: string, required: false, desc: "enum: If|IfNot|Greater|Less|Equals|NotEqual - default If for Bool and Trigger, Equals for Int, Greater for Float"}
  - {name: threshold, type: number, required: false, desc: "Number to compare with, default 0"}
  - {name: duration, type: number, required: false, desc: "Blend time in seconds; default 0 with a condition, 0.25 without"}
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
string fromState = (string)args["fromState"], toState = (string)args["toState"], parameter = (string)args["parameter"], modeName = (string)args["mode"];
IEnumerable<AnimatorState> States(AnimatorStateMachine m) => m.states.Select(s => s.state).Concat(m.stateMachines.SelectMany(s => States(s.stateMachine)));
var machine = ac.layers[layerIndex].stateMachine; var states = States(machine).ToList();
var from = states.FirstOrDefault(s => s.name == fromState); var to = states.FirstOrDefault(s => s.name == toState);
bool any = from == null && fromState == "Any State", exit = to == null && toState == "Exit";
if (from == null && !any || to == null && !exit || any && exit) return new { success = false, error = "fromState and toState: names of this layer's states, or from Any State, or to Exit", states = states.Select(s => s.name).ToArray() };
var mode = AnimatorConditionMode.If;
if (!string.IsNullOrEmpty(parameter))
{
    var p = ac.parameters.FirstOrDefault(x => x.name == parameter);
    if (p == null) return new { success = false, error = "the controller has no parameter " + parameter, parameters = ac.parameters.Select(x => x.name + " " + x.type).ToArray() };
    var allowed = p.type == AnimatorControllerParameterType.Float ? new[] { AnimatorConditionMode.Greater, AnimatorConditionMode.Less }
        : p.type == AnimatorControllerParameterType.Int ? new[] { AnimatorConditionMode.Equals, AnimatorConditionMode.NotEqual, AnimatorConditionMode.Greater, AnimatorConditionMode.Less }
        : p.type == AnimatorControllerParameterType.Trigger ? new[] { AnimatorConditionMode.If } : new[] { AnimatorConditionMode.If, AnimatorConditionMode.IfNot };
    mode = allowed[0];
    if (!string.IsNullOrEmpty(modeName) && (!Enum.TryParse(modeName, true, out mode) || !allowed.Contains(mode))) return new { success = false, error = "mode for a " + p.type + " parameter: " + string.Join(", ", allowed) };
}
bool condition = !string.IsNullOrEmpty(parameter);
if (any && !condition) return new { success = false, error = "a transition from Any State needs a parameter, or it would fire all the time" };
var t = any ? machine.AddAnyStateTransition(to) : exit ? from.AddExitTransition(!condition) : from.AddTransition(to, !condition);
if (condition) { t.hasExitTime = false; t.duration = 0f; t.AddCondition(mode, (float?)args["threshold"] ?? 0f, parameter); if (any) t.canTransitionToSelf = false; }
if (args["duration"] != null) t.duration = (float)args["duration"];
EditorUtility.SetDirty(t); EditorUtility.SetDirty(ac); AssetDatabase.SaveAssets();
return new { success = true, fromState, toState, condition = condition ? parameter + " " + mode + (mode == AnimatorConditionMode.If || mode == AnimatorConditionMode.IfNot ? "" : " " + t.conditions[0].threshold) : null, t.hasExitTime, exitTime = t.hasExitTime ? t.exitTime : (float?)null, t.duration };
```
