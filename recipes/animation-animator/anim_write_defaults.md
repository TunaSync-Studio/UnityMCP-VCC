---
name: anim_write_defaults
old_tool: ""
request_type: ""
description: "Write Defaults of the animator controllers of an avatar: which states have it on or off, and where the two are mixed, which makes toggles and expressions stick in VRChat. set makes all states the same."
category: animation-animator
tags: [animator, write-defaults, controller, state, vrchat, avatar, mixed, fx]
params:
  - {name: avatarName, type: string, required: false, desc: "Name of the avatar's active object, or of any object in it; empty = the selected object"}
  - {name: controllerPath, type: string, required: false, desc: "Only this .controller, instead of those of the avatar"}
  - {name: set, type: string, required: false, desc: "enum: on|off|majority (what most states of the controller have) - empty = only report"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
GameObject Avatar(string n)
{
    var type = T("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor"); if (type == null) throw new ArgumentException("the VRChat Avatars SDK is not in this project");
    var g = Selection.activeGameObject; if (string.IsNullOrEmpty(n) && g == null) throw new ArgumentException("avatarName required, or select the avatar");
    if (!string.IsNullOrEmpty(n))
    {
        var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
        if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
        if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
        g = same[0].t.gameObject;
    }
    var d = g.GetComponentInParent(type, true); if (d == null) throw new ArgumentException(g.name + " is not part of an avatar: there is no VRCAvatarDescriptor on it or above it"); return d.gameObject;
}
string set = (string)args["set"], one = (string)args["controllerPath"];
if (string.IsNullOrWhiteSpace(set)) set = "";
if (!new[] { "", "on", "off", "majority" }.Contains(set)) return new { success = false, error = "set: on, off or majority" };
UnityEditor.Animations.AnimatorController Controller(UnityEngine.Object o) => o as UnityEditor.Animations.AnimatorController ?? (o as AnimatorOverrideController)?.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
object Shared(AnimatorOverrideController over)
{
    string path = AssetDatabase.GetAssetPath(over.runtimeAnimatorController);
    return new { success = false, error = string.IsNullOrEmpty(path) ? "Assign a base controller to this override first." : "Overrides share Write Defaults. To change all users, set controllerPath to " + path };
}
var controllers = new List<(string layer, UnityEditor.Animations.AnimatorController controller)>();
if (!string.IsNullOrWhiteSpace(one))
{
    var asset = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(one);
    if (set != "" && asset is AnimatorOverrideController over) return Shared(over);
    var c = Controller(asset);
    if (c == null) return new { success = false, error = "controllerPath: no animator controller at '" + one + "'" };
    controllers.Add((null, c));
}
else
{
    var descriptor = Avatar((string)args["avatarName"]).GetComponent(T("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor")); object Field(object o, string n) => o.GetType().GetField(n)?.GetValue(o);
    foreach (var list in new[] { "baseAnimationLayers", "specialAnimationLayers" }) foreach (var layer in Field(descriptor, list) as Array ?? new object[0])
    {
        if ((bool)Field(layer, "isDefault")) continue;
        var asset = Field(layer, "animatorController") as UnityEngine.Object;
        if (set != "" && asset is AnimatorOverrideController over) return Shared(over);
        var c = Controller(asset);
        if (c != null) controllers.Add((Field(layer, "type").ToString(), c));
    }
    if (controllers.Count == 0) return new { success = true, controllers = new object[0], note = "the avatar has no animator controllers of its own, only VRChat's. Tools like Modular Avatar add theirs in the build" };
}
IEnumerable<UnityEditor.Animations.AnimatorState> States(UnityEditor.Animations.AnimatorStateMachine m) => m == null ? new UnityEditor.Animations.AnimatorState[0] : m.states.Select(s => s.state).Concat(m.stateMachines.SelectMany(s => States(s.stateMachine)));
bool Direct(Motion m) => m is UnityEditor.Animations.BlendTree b && (b.blendType == UnityEditor.Animations.BlendTreeType.Direct || b.children.Any(c => Direct(c.motion)));
int changed = 0; bool emptied = false;
var report = controllers.GroupBy(c => c.controller).Select(g =>
{
    var layers = g.Key.layers.Where(l => l.syncedLayerIndex < 0).Select(l => { var s = States(l.stateMachine).ToArray(); return (l.name, states: s, always: l.blendingMode == UnityEditor.Animations.AnimatorLayerBlendingMode.Additive ? "additive layer" : s.Any(x => Direct(x.motion)) ? "direct blend tree" : null); }).ToArray();
    var usual = layers.Where(l => l.always == null).ToArray(); var needed = layers.Where(l => l.always != null && l.states.Any(s => !s.writeDefaultValues)).Select(l => new { layer = l.name, why = l.always, off = l.states.Count(s => !s.writeDefaultValues) }).ToArray();
    int on = usual.Sum(l => l.states.Count(s => s.writeDefaultValues)), off = usual.Sum(l => l.states.Length) - on, empty = usual.Sum(l => l.states.Count(s => s.motion == null)); bool mostlyOn = on >= off;
    string path = AssetDatabase.GetAssetPath(g.Key), skipped = null; int here = 0;
    if (set != "" && path.StartsWith("Packages/")) skipped = "it belongs to a package: give the avatar a copy of it";
    else if (set != "")
    {
        bool want = set == "majority" ? mostlyOn : set == "on";
        foreach (var l in layers) foreach (var s in l.states) if (s.writeDefaultValues != (want || l.always != null)) { Undo.RecordObject(s, "MCP write defaults"); s.writeDefaultValues = want || l.always != null; EditorUtility.SetDirty(s); here++; }
        if (here > 0) AssetDatabase.SaveAssetIfDirty(g.Key); changed += here; emptied |= !want && empty > 0 && here > 0;
    }
    return new { usedAs = string.Join(", ", g.Select(x => x.layer).Where(x => x != null)), controller = path, on, off, mixed = on > 0 && off > 0, different = on > 0 && off > 0 ? usual.Where(l => l.states.Any(s => s.writeDefaultValues != mostlyOn)).Take(40).Select(l => new { layer = l.name, on = l.states.Count(s => s.writeDefaultValues), off = l.states.Count(s => !s.writeDefaultValues) }).ToArray() : null, mustBeOn = needed.Length > 0 ? needed : null, statesWithoutAnimation = empty, changedStates = here, skipped };
}).ToArray();
return new { success = true, set, changed, controllers = report, note = (set == "" ? "on and off are the numbers before anything is built. " : "on, off and mixed say how it was before. ") + (emptied ? "With Write Defaults off a state without an animation puts nothing back: give such states a clip that sets the normal values, or use set: on. " : "") + "Layers with a direct blend tree and additive layers need it on in any case and are left out of on and off" };
```
