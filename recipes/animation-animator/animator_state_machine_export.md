---
name: animator_state_machine_export
old_tool: animator_state_machine_export
request_type: animatorStateMachineExport
description: "Draw one layer of an Animator Controller as a Mermaid state diagram: every state, sub-state machine and transition with its conditions, also from Any State, Entry and to Exit."
category: animation-animator
tags: [unity, animator, mermaid, export]
params:
  - {name: controllerPath, type: string, required: true, desc: "Animator Controller, e.g. Assets/MyAvatar/FX.controller"}
  - {name: layerIndex, type: integer, required: false, desc: "Layer number from the top, default 0"}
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
var sb = new StringBuilder("stateDiagram-v2\n"); var ids = new Dictionary<UnityEngine.Object, string>(); int transitions = 0, states = 0;
string Quote(string s) => s.Replace("\"", "'").Replace(":", "-").Replace("\n", " ");
void Declare(AnimatorStateMachine m, string indent)
{
    foreach (var c in m.states) { ids[c.state] = "s" + ids.Count; states++; sb.AppendLine(indent + "state \"" + Quote(c.state.name) + "\" as " + ids[c.state]); }
    foreach (var c in m.stateMachines) { ids[c.stateMachine] = "s" + ids.Count; sb.AppendLine(indent + "state \"" + Quote(c.stateMachine.name) + "\" as " + ids[c.stateMachine] + " {"); Declare(c.stateMachine, indent + "    "); sb.AppendLine(indent + "}"); }
}
string When(AnimatorTransitionBase t)
{
    var parts = t.conditions.Select(c => c.mode == AnimatorConditionMode.If ? c.parameter : c.mode == AnimatorConditionMode.IfNot ? "not " + c.parameter : c.parameter + " " + c.mode + " " + c.threshold).ToList();
    if (t is AnimatorStateTransition s && s.hasExitTime) parts.Insert(0, "after " + s.exitTime.ToString("0.##") + " of the clip");
    return (t.mute ? " (muted)" : "") + (parts.Count > 0 ? " : " + Quote(string.Join(" and ", parts)) : "");
}
void Arrow(string from, AnimatorTransitionBase t)
{
    var to = t.isExit ? "[*]" : t.destinationState != null ? ids[t.destinationState] : t.destinationStateMachine != null ? ids[t.destinationStateMachine] : null;
    if (to == null) return; transitions++; sb.AppendLine("    " + from + " --> " + to + When(t));
}
void Arrows(AnimatorStateMachine m, bool top)
{
    if (top && m.defaultState != null) sb.AppendLine("    [*] --> " + ids[m.defaultState]);
    foreach (var t in m.entryTransitions) Arrow("[*]", t);
    foreach (var t in m.anyStateTransitions) Arrow("AnyState", t);
    foreach (var c in m.states) foreach (var t in c.state.transitions) Arrow(ids[c.state], t);
    foreach (var c in m.stateMachines) { foreach (var t in m.GetStateMachineTransitions(c.stateMachine)) Arrow(ids[c.stateMachine], t); Arrows(c.stateMachine, false); }
}
var layer = ac.layers[layerIndex]; int synced = layer.syncedLayerIndex;
var root = synced >= 0 ? ac.layers[synced].stateMachine : layer.stateMachine;
Declare(root, "    "); Arrows(root, true);
return new { success = true, layer = layer.name, syncedWith = synced >= 0 ? ac.layers[synced].name : null, stateCount = states, transitionCount = transitions, mermaid = sb.ToString() };
```
