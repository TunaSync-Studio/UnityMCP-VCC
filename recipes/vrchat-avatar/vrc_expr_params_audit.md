---
name: vrc_expr_params_audit
old_tool: vrc_expr_params_audit
request_type: vrcExprParamsAudit
description: "Expression parameters of an avatar: the synced bits against VRChat's limit of 256, every parameter with its type and bits as the SDK counts them, and the unused ones, which no menu, animator or component of the avatar needs. remove takes unused parameters out of the list to save synced bits."
category: vrchat-avatar
tags: [vrchat, expressions, parameters, synced, bits, unused, remove, audit]
params:
  - {name: avatarName, type: string, required: false, desc: "Name or path of the avatar's active object, or of any object in it; empty = the selected object"}
  - {name: remove, type: array, required: false, desc: "Names of unused parameters to take out of the avatar's parameter list"}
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
object Field(object o, string n) => o == null || (o is UnityEngine.Object u && u == null) ? null : o.GetType().GetField(n)?.GetValue(o);
IEnumerable<object> Items(object o, string n) => (Field(o, n) as System.Collections.IEnumerable)?.Cast<object>().Where(x => x != null) ?? new object[0];
var avatar = Avatar((string)args["avatarName"]); var descriptor = avatar.GetComponent(T("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor"));
var list = Field(descriptor, "expressionParameters") as UnityEngine.Object; if (list == null) return new { success = false, error = "expressionParameters not assigned: the avatar has no parameter list of its own" };
// SDK 3.10.6+ lets an Int or Float use fewer bits; older SDKs have no such method.
int Bits(object p) { var width = p.GetType().GetMethod("GetBitWidthByType", Type.EmptyTypes); return width != null ? Convert.ToInt32(width.Invoke(p, null)) : Field(p, "valueType")?.ToString() == "Bool" ? 1 : 8; }
int bitLimit = list.GetType().GetField("MAX_PARAMETER_COST")?.GetRawConstantValue() as int? ?? 256;

// Every name that something on the avatar mentions. Rather one too many: what is called unused has to be that.
var used = new HashSet<string>(); void Use(object name) { if (name is string s && s != "") used.Add(s); }
bool Animation(object o) => o is RuntimeAnimatorController || o is UnityEditor.Animations.AnimatorStateMachine || o is UnityEditor.Animations.AnimatorState || o is UnityEditor.Animations.AnimatorTransitionBase || o is UnityEditor.Animations.BlendTree;
var todo = new Stack<UnityEngine.Object>(EditorUtility.CollectDependencies(new UnityEngine.Object[] { avatar })); var done = new HashSet<UnityEngine.Object>();
while (todo.Count > 0) // CollectDependencies knows a controller, but not the states and transitions in it
{
    var o = todo.Pop(); if (o == null || o == list || !done.Add(o)) continue;
    if (o.GetType().Name == "VRCExpressionsMenu") { foreach (var c in Items(o, "controls")) { Use(Field(Field(c, "parameter"), "name")); foreach (var s in Items(c, "subParameters")) Use(Field(s, "name")); } continue; }
    if (!(Animation(o) || o is MonoBehaviour || o is ScriptableObject)) continue;
    bool names = !(o is RuntimeAnimatorController); // to be in a controller's own list is not a use
    var p = new SerializedObject(o).GetIterator(); var seen = new HashSet<long>();
    for (bool into = true; p.Next(into); into = p.propertyType == SerializedPropertyType.ManagedReference ? seen.Add(p.managedReferenceId) : p.propertyType == SerializedPropertyType.Generic && !(p.isArray && p.arraySize > 2000)) 
        if (p.propertyType == SerializedPropertyType.String) { if (names && p.name != "m_Name") Use(p.stringValue); }
        else if (p.propertyType == SerializedPropertyType.ObjectReference && (Animation(p.objectReferenceValue) || p.objectReferenceValue is StateMachineBehaviour)) todo.Push(p.objectReferenceValue);
}
// a PhysBone named Tail in its settings sets Tail_Angle and so on
bool Used(string name) => used.Contains(name) || new[] { "_IsGrabbed", "_IsPosed", "_Angle", "_Stretch", "_Squish" }.Any(end => name.EndsWith(end) && used.Contains(name.Substring(0, name.Length - end.Length)));
bool Own(string layer) => (Field(descriptor, "customizeAnimationLayers") as bool? ?? true) && Items(descriptor, "baseAnimationLayers").Any(l => Field(l, "type")?.ToString() == layer && !(Field(l, "isDefault") as bool? ?? false));
if (!Own("Action")) Use("VRCEmote"); if (!Own("FX")) { Use("VRCFaceBlendH"); Use("VRCFaceBlendV"); } // VRChat's own controllers

string path = AssetDatabase.GetAssetPath(list); var remove = (args["remove"] as Newtonsoft.Json.Linq.JArray)?.Select(x => (string)x).ToArray() ?? new string[0];
if (remove.Length > 0)
{
    var names = Items(list, "parameters").Select(p => Field(p, "name") as string).ToHashSet(); var no = remove.Where(n => !names.Contains(n)).ToArray(); var needed = remove.Where(Used).ToArray();
    if (no.Length + needed.Length > 0) return new { success = false, error = "nothing was changed: " + (no.Length > 0 ? "not in the list: " + string.Join(", ", no) + ". " : "") + (needed.Length > 0 ? "the avatar uses " + string.Join(", ", needed) : "") };
    if (path.StartsWith("Packages/")) return new { success = false, error = "nothing was changed: the list belongs to a package (" + path + "); give the avatar a copy of it" };
    var field = list.GetType().GetField("parameters"); var old = (Array)field.GetValue(list); var kept = old.Cast<object>().Where(p => !remove.Contains(Field(p, "name") as string)).ToArray(); var now = Array.CreateInstance(old.GetType().GetElementType(), kept.Length); Array.Copy(kept, now, kept.Length);
    Undo.RecordObject(list, "MCP remove parameters"); field.SetValue(list, now); EditorUtility.SetDirty(list); AssetDatabase.SaveAssetIfDirty(list);
}
var details = Items(list, "parameters").Select(p => { bool synced = Field(p, "networkSynced") as bool? ?? true; string name = Field(p, "name") as string ?? ""; return new { name, type = Field(p, "valueType")?.ToString(), synced, bits = synced ? Bits(p) : 0, used = Used(name) }; }).ToArray();
int totalBits = details.Sum(d => d.bits); var unused = details.Where(d => !d.used).ToArray();
return new { success = true, avatar = avatar.name, file = path, totalParams = details.Length, syncedParams = details.Count(d => d.synced), totalBits, bitLimit, bitsRemaining = bitLimit - totalBits, overLimit = totalBits > bitLimit, unused = unused.Select(d => d.name).ToArray(), unusedBits = unused.Sum(d => d.bits), removed = remove.Length > 0 ? remove : null, details, note = unused.Length > 0 ? "unused: no menu, animator or component of this avatar mentions the name. Only a program that talks to VRChat by OSC could still set it. Other avatars may share the file" : null };
```
