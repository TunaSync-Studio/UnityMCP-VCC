---
name: animator_clip_replace
old_tool: animator_clip_replace
request_type: animatorClipReplace
description: "Replace an animation clip everywhere in an Animator Controller: states, sub-state machines, blend trees and synced layers. Blend trees that are assets of their own are left alone."
category: animation-animator
tags: [animator, clip, swap, motion]
params:
  - {name: controllerPath, type: string, required: true, desc: "Animator Controller, e.g. Assets/MyAvatar/FX.controller"}
  - {name: oldClipName, type: string, required: true, desc: "Name of the clip to replace"}
  - {name: newClipPath, type: string, required: true, desc: "Asset path of the new clip"}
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
string oldClipName = (string)args["oldClipName"], newClipPath = (string)args["newClipPath"];
var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(newClipPath);
if (clip == null) return new { success = false, error = "newClipPath: no animation clip at '" + newClipPath + "'" };
if (string.IsNullOrEmpty(oldClipName)) return new { success = false, error = "oldClipName required" };
IEnumerable<AnimatorState> States(AnimatorStateMachine m) => m.states.Select(s => s.state).Concat(m.stateMachines.SelectMany(s => States(s.stateMachine)));
int replaced = 0; var seen = new HashSet<string>();
Motion Swap(Motion m)
{
    if (m is AnimationClip c) { seen.Add(c.name); if (c.name != oldClipName || c == clip) return m; replaced++; return clip; }
    if (m is BlendTree tree && AssetDatabase.GetAssetPath(tree) == AssetDatabase.GetAssetPath(ac))
    {
        var children = tree.children; int before = replaced;
        for (int i = 0; i < children.Length; i++) children[i].motion = Swap(children[i].motion);
        if (replaced > before) { tree.children = children; EditorUtility.SetDirty(tree); }
    }
    return m;
}
var layers = ac.layers;
foreach (var l in layers)
{
    if (l.syncedLayerIndex < 0) foreach (var s in States(l.stateMachine)) { var m = Swap(s.motion); if (m != s.motion) { s.motion = m; EditorUtility.SetDirty(s); } }
    else foreach (var s in States(layers[l.syncedLayerIndex].stateMachine)) { var m = l.GetOverrideMotion(s); if (m == null) continue; var n = Swap(m); if (n != m) l.SetOverrideMotion(s, n); }
}
if (replaced == 0) return new { success = false, error = "no clip named " + oldClipName + " in this controller", clips = seen.OrderBy(n => n).Take(100).ToArray() };
ac.layers = layers; EditorUtility.SetDirty(ac); AssetDatabase.SaveAssetIfDirty(ac);
return new { success = true, replaced, newClip = clip.name };
```
