---
name: vrcfury_component_add
old_tool: vrcfury_component_add
request_type: vrcfuryComponentAdd
description: "Add a VRCFury Toggle, Full Controller or Armature Link to an object, by VRCFury's public API. Needs VRCFury in the project."
category: vrchat-avatar
tags: [vrchat, vrcfury, toggle, clothes, armature-link, vrcsdk]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active object in the avatar; empty = the selected one. Armature Link: the armature or bone to attach"}
  - {name: kind, type: string, required: true, desc: "enum: Toggle|FullController|ArmatureLink"}
  - {name: menuPath, type: string, required: false, desc: "Toggle: place in the menu, e.g. Clothes/Jacket"}
  - {name: showObject, type: string, required: false, desc: "Toggle: name of the active object it shows; empty = the target itself"}
  - {name: defaultOn, type: boolean, required: false, desc: "Toggle: on at the start, default false"}
  - {name: saved, type: boolean, required: false, desc: "Toggle: keeps its state between worlds, default false"}
  - {name: controllerPath, type: string, required: false, desc: "FullController: Animator Controller for the FX layer"}
  - {name: menuAsset, type: string, required: false, desc: "FullController: Expressions Menu asset"}
  - {name: parametersAsset, type: string, required: false, desc: "FullController: Expression Parameters asset"}
  - {name: linkTo, type: string, required: false, desc: "ArmatureLink: human bone of the avatar, default Hips"}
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
var api = T("com.vrcfury.api.FuryComponents"); var component = T("VF.Model.VRCFury");
if (api == null || component == null) return new { success = false, error = "VRCFury with its public API is not in this project" };
var go = Resolve((string)args["targetName"]);
if (go == null) return new { success = false, error = "targetName required, or select an object" };
string kind = (string)args["kind"], menuPath = (string)args["menuPath"], show = (string)args["showObject"], link = (string)args["linkTo"] ?? "Hips";
if (kind != "Toggle" && kind != "FullController" && kind != "ArmatureLink") return new { success = false, error = "kind: Toggle, FullController or ArmatureLink" };
if (kind == "Toggle" && string.IsNullOrEmpty(menuPath)) return new { success = false, error = "menuPath required for a Toggle, like Clothes/Jacket" };
var shown = string.IsNullOrEmpty(show) ? go : Resolve(show); if (!Enum.TryParse<HumanBodyBones>(link, true, out var bone)) return new { success = false, error = "linkTo: a human bone like Hips, Chest or Head" };
UnityEngine.Object Asset(string key, string type) { var p = (string)args[key]; if (string.IsNullOrEmpty(p)) return null; var a = AssetDatabase.LoadAssetAtPath(p, T(type)); if (a == null) throw new ArgumentException(key + ": no such asset at " + p); return a; }
var controller = Asset("controllerPath", "UnityEngine.RuntimeAnimatorController"); var menu = Asset("menuAsset", "VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu"); var parameters = Asset("parametersAsset", "VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionParameters");
if (kind == "FullController" && controller == null && menu == null && parameters == null) return new { success = false, error = "FullController needs controllerPath, menuAsset or parametersAsset" };
object f = api.GetMethod("Create" + kind).Invoke(null, new object[] { go });
void Call(object on, string method, params object[] values) { var m = on.GetType().GetMethods().First(x => x.Name == method && x.GetParameters().Length >= values.Length && x.GetParameters().Zip(values, (p, v) => v == null || p.ParameterType.IsInstanceOfType(v)).All(ok => ok)); m.Invoke(on, m.GetParameters().Select((p, i) => i < values.Length ? values[i] : p.DefaultValue).ToArray()); }
if (kind == "Toggle") { Call(f, "SetMenuPath", menuPath); Call(f.GetType().GetMethod("GetActions").Invoke(f, null), "AddTurnOn", shown); if ((bool?)args["defaultOn"] ?? false) Call(f, "SetDefaultOn"); if ((bool?)args["saved"] ?? false) Call(f, "SetSaved"); }
else if (kind == "FullController") { if (controller != null) Call(f, "AddController", controller); if (menu != null) Call(f, "AddMenu", menu); if (parameters != null) Call(f, "AddParams", parameters); }
else Call(f, "LinkTo", bone);
var added = go.GetComponents(component).Last(); Undo.RegisterCreatedObjectUndo(added, "MCP VRCFury " + kind); EditorUtility.SetDirty(added);
return new { success = true, target = go.name, kind, menuPath, shows = kind == "Toggle" ? shown.name : null, linkTo = kind == "ArmatureLink" ? bone.ToString() : null, vrcFuryComponents = go.GetComponents(component).Length };
```
