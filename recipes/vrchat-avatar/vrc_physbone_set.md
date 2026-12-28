---
name: vrc_physbone_set
old_tool: ""
request_type: ""
description: "Change the settings of PhysBones, of one object or of a whole outfit: pull, spring, stiffness, gravity, immobile, radius, limits. Hair, skirts, ears and tails get softer and sway longer with less pull and more spring, and stiffer with more pull. Answers with every value before and after."
category: vrchat-avatar
tags: [vrchat, physbone, hair, skirt, tail, sway, soft, swing, dynamics]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active object: the PhysBones on it and below it, and those that move bones there; empty = the selected object"}
  - {name: values, type: object, required: true, desc: "Fields of the PhysBone and their new values, e.g. {pull: 0.1, spring: 0.6}. x0.5 as text halves what is there: {pull: x0.5}"}
  - {name: nameContains, type: string, required: false, desc: "Only the PhysBones whose object or root bone has this in its name"}
kind: recipe
sync: sync
requires: [vrcsdk]
qa: clean
---
```csharp
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = T("VRC.SDK3.Dynamics.PhysBone.Components.VRCPhysBone"); if (type == null) return new { success = false, error = "the VRChat SDK in this project has no PhysBones" };
var target = Resolve((string)args["targetName"]); if (target == null) return new { success = false, error = "targetName required, or select an object" };
string part = (string)args["nameContains"] ?? ""; var values = args["values"] as Newtonsoft.Json.Linq.JObject;
Transform Root(Component pb) { var set = type.GetField("rootTransform").GetValue(pb) as Transform; return set != null ? set : pb.transform; }
bool Named(Transform t) => t.name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
var bones = target.transform.root.GetComponentsInChildren(type, true).Where(pb => (pb.transform.IsChildOf(target.transform) || Root(pb).IsChildOf(target.transform)) && (Named(pb.transform) || Named(Root(pb)))).ToArray();
if (bones.Length == 0) return new { success = false, error = "no PhysBone moves anything in " + target.name + (part == "" ? "" : " with '" + part + "' in its name") };
bool Known(SerializedProperty p) => p != null && new[] { SerializedPropertyType.Float, SerializedPropertyType.Integer, SerializedPropertyType.Boolean, SerializedPropertyType.Enum, SerializedPropertyType.String }.Contains(p.propertyType);
string Value(SerializedProperty p) => p.propertyType switch { SerializedPropertyType.Float => Math.Round(p.floatValue, 4).ToString(System.Globalization.CultureInfo.InvariantCulture), SerializedPropertyType.Integer => p.intValue.ToString(), SerializedPropertyType.Boolean => p.boolValue ? "true" : "false", SerializedPropertyType.Enum => p.enumValueIndex >= 0 && p.enumValueIndex < p.enumNames.Length ? p.enumNames[p.enumValueIndex] : p.intValue.ToString(), _ => p.stringValue };
var first = new SerializedObject(bones[0]); var names = new List<string>(); var walk = first.GetIterator(); for (bool into = true; walk.NextVisible(into); into = false) if (Known(walk) && !walk.name.StartsWith("foldout_")) names.Add(walk.name);
var wrong = values == null ? new string[0] : values.Properties().Select(v => v.Name).Where(n => !Known(first.FindProperty(n))).ToArray();
if (values == null || !values.HasValues || wrong.Length > 0) return new { success = false, error = wrong.Length > 0 ? "a PhysBone has no " + string.Join(", ", wrong) : "values required, e.g. {pull: 0.1}", fields = names.ToDictionary(n => n, n => Value(first.FindProperty(n))) };
float Within(string field, float v) { var range = type.GetField(field)?.GetCustomAttribute<RangeAttribute>(); return range == null ? v : Mathf.Clamp(v, range.min, range.max); }
var invariant = System.Globalization.CultureInfo.InvariantCulture; var writes = new List<(SerializedObject so, string bone, Dictionary<string, string> done)>();
foreach (var pb in bones)
{
    var so = new SerializedObject(pb); var done = new Dictionary<string, string>();
    foreach (var v in values.Properties())
    {
        var p = so.FindProperty(v.Name); string was = Value(p), text = Convert.ToString(((Newtonsoft.Json.Linq.JValue)v.Value).Value, invariant); bool times = text.StartsWith("x"); float number = 0;
        if ((p.propertyType == SerializedPropertyType.Float || p.propertyType == SerializedPropertyType.Integer) && !float.TryParse(times ? text.Substring(1) : text, System.Globalization.NumberStyles.Float, invariant, out number)) return new { success = false, error = "nothing was changed: " + v.Name + " is a number, not '" + text + "'" };
        if (p.propertyType == SerializedPropertyType.Float) p.floatValue = Within(v.Name, times ? p.floatValue * number : number);
        else if (p.propertyType == SerializedPropertyType.Integer) p.intValue = (int)Math.Round(times ? p.intValue * number : number);
        else if (p.propertyType == SerializedPropertyType.Boolean) { if (!bool.TryParse(text, out var yes)) return new { success = false, error = "nothing was changed: " + v.Name + " is true or false" }; p.boolValue = yes; }
        else if (p.propertyType == SerializedPropertyType.Enum) { int i = Array.FindIndex(p.enumNames, n => string.Equals(n, text, StringComparison.OrdinalIgnoreCase)); if (i < 0) return new { success = false, error = "nothing was changed: " + v.Name + " is one of " + string.Join(", ", p.enumNames) }; p.enumValueIndex = i; }
        else p.stringValue = text;
        done[v.Name] = was + " -> " + Value(p);
    }
    writes.Add((so, At(pb.transform), done));
}
foreach (var w in writes) w.so.ApplyModifiedProperties();
return new { success = true, target = target.name, physBones = writes.Count, changed = writes.Take(60).Select(w => new { physBone = w.bone, w.done }).ToArray(), next = "recipe vrc_avatar_dynamics_pose_test shows in play mode how far each strand hangs down now; how it sways has to be seen. Undo puts the old values back" };
```
