---
name: anim_parameter_rename
old_tool: anim_parameter_rename
request_type: animParameterRename
description: "Rename an AnimatorController parameter, also in its transitions, blend trees, synced layers, state settings, VRChat parameter drivers and Play Audio behaviours. Expression parameters, menus and animation clips keep the old name."
category: phase-13-anim
tags: [animator, controller, parameter, rename, vrchat]
params:
  - {name: controllerPath, type: string, required: true, desc: "Asset path of the .controller"}
  - {name: oldName, type: string, required: true, desc: "Current name"}
  - {name: newName, type: string, required: true, desc: "New name; must not exist yet"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
// --- injected helper shims (from Phase20RealHandler.cs) ---
Dictionary<string, object> Args() { try { return args.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>(); } catch { return new Dictionary<string, object>(); } }
string GetS(Dictionary<string, object> a, string k) { if (a != null && a.TryGetValue(k, out var v) && v != null) return v.ToString(); return null; }
AnimatorController LoadAC(string p) => AssetDatabase.LoadAssetAtPath<AnimatorController>(p);
// --- end shims ---
try
{
    var a = Args(); var controllerPath = GetS(a, "controllerPath"); var ac = LoadAC(controllerPath); var oldN = GetS(a, "oldName"); var newN = GetS(a, "newName");
    if (ac == null || string.IsNullOrEmpty(oldN) || string.IsNullOrEmpty(newN)) return new { success = false, error = "controllerPath, oldName and newName required" };
    var ps = ac.parameters;
    if (!ps.Any(p => p.name == oldN)) return new { success = false, error = "parameter not found: " + oldN };
    if (ps.Any(p => p.name == newN)) return new { success = false, error = "there is a parameter with this name already: " + newN };
    foreach (var p in ps) if (p.name == oldN) p.name = newN;
    ac.parameters = ps;

    int uses = 0, otherAssets = 0;
    string Swap(string s) { if (s != oldN) return s; uses++; return newN; }
    void Conditions(AnimatorTransitionBase t)
    {
        var cs = t.conditions;
        if (!cs.Any(c => c.parameter == oldN)) return;
        for (int i = 0; i < cs.Length; i++) cs[i].parameter = Swap(cs[i].parameter);
        t.conditions = cs; EditorUtility.SetDirty(t);
    }
    void Tree(Motion m)
    {
        var bt = m as BlendTree; if (bt == null) return;
        if (AssetDatabase.GetAssetPath(bt) != AssetDatabase.GetAssetPath(ac)) { otherAssets++; return; }
        bt.blendParameter = Swap(bt.blendParameter); bt.blendParameterY = Swap(bt.blendParameterY);
        var ch = bt.children; bool direct = ch.Any(c => c.directBlendParameter == oldN);
        for (int i = 0; i < ch.Length; i++) { ch[i].directBlendParameter = Swap(ch[i].directBlendParameter); Tree(ch[i].motion); }
        if (direct) bt.children = ch;
        EditorUtility.SetDirty(bt);
    }
    void Behaviours(StateMachineBehaviour[] bs)
    {
        // VRCAvatarParameterDriver: parameters[].name / .source; VRCAnimatorPlayAudio: ParameterName
        foreach (var b in bs) { if (b == null) continue; var so = new SerializedObject(b); var it = so.GetIterator(); while (it.Next(true)) if (it.propertyType == SerializedPropertyType.String && (it.propertyPath == "ParameterName" || it.propertyPath.StartsWith("parameters.") && (it.name == "name" || it.name == "source"))) it.stringValue = Swap(it.stringValue); so.ApplyModifiedProperties(); }
    }
    void Machine(AnimatorStateMachine sm)
    {
        foreach (var t in sm.anyStateTransitions) Conditions(t);
        foreach (var t in sm.entryTransitions) Conditions(t);
        Behaviours(sm.behaviours);
        foreach (var child in sm.states)
        {
            var s = child.state;
            foreach (var t in s.transitions) Conditions(t);
            s.speedParameter = Swap(s.speedParameter); s.mirrorParameter = Swap(s.mirrorParameter);
            s.cycleOffsetParameter = Swap(s.cycleOffsetParameter); s.timeParameter = Swap(s.timeParameter);
            Tree(s.motion); Behaviours(s.behaviours); EditorUtility.SetDirty(s);
        }
        foreach (var sub in sm.stateMachines) { foreach (var t in sm.GetStateMachineTransitions(sub.stateMachine)) Conditions(t); Machine(sub.stateMachine); }
    }
    IEnumerable<AnimatorState> States(AnimatorStateMachine m) => m.states.Select(s => s.state).Concat(m.stateMachines.SelectMany(s => States(s.stateMachine)));
    var layers = ac.layers;
    foreach (var l in layers)
        if (l.syncedLayerIndex < 0) Machine(l.stateMachine);
        else foreach (var s in States(layers[l.syncedLayerIndex].stateMachine)) { Tree(l.GetOverrideMotion(s)); Behaviours(l.GetOverrideBehaviours(s) ?? new StateMachineBehaviour[0]); }
    EditorUtility.SetDirty(ac); AssetDatabase.SaveAssets();
    return new { success = true, oldName = oldN, newName = newN, usesRenamed = uses, blendTreesInOtherAssets = otherAssets };
}
catch (Exception e) { return new { success = false, error = e.Message }; }
```
