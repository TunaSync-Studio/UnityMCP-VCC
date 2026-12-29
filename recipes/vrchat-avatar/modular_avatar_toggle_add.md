---
name: modular_avatar_toggle_add
old_tool: ""
request_type: ""
description: "Add a switch (toggle) to an avatar's expression menu with Modular Avatar, rename one or take it away. It shows or hides objects such as clothes, a hat or another accessory, changes materials (colour variants) or blend shapes. With group only one of several is on at a time: outfits, hair colours."
category: vrchat-avatar
tags: [vrchat, modular-avatar, toggle, expression-menu, clothes, outfit, accessory, material, color, blendshape, remove, rename]
params:
  - {name: avatarName, type: string, required: false, desc: "Name of the avatar's active object, or of any object in it; empty = the selected object"}
  - {name: label, type: string, required: true, desc: "What the menu shows, e.g. Hat"}
  - {name: objects, type: array, required: false, desc: "Objects of the avatar that are there only while the switch is on: names, or paths when a name is there twice"}
  - {name: hide, type: array, required: false, desc: "Objects that are gone while it is on"}
  - {name: materials, type: object, required: false, desc: "Materials while it is on, as {material in use now, by name or asset path: asset path of the other one}. material_property_set makes a copy in another colour"}
  - {name: shapes, type: object, required: false, desc: "Blend shapes while it is on, as {name: value from 0 to 100}, on every mesh that has them"}
  - {name: submenu, type: string, required: false, desc: "Submenu to put it in, made when the avatar has none of that name; default: the first page of the menu"}
  - {name: group, type: string, required: false, desc: "Same text for switches of which only one is on at a time. It is the name of their parameter, e.g. Outfit. One of them may change nothing: the look as it is now"}
  - {name: position, type: integer, required: false, desc: "Place among the entries of its page, 1 = first; default: last"}
  - {name: startsOn, type: boolean, required: false, desc: "On at the start; default: on when its objects are active in the scene now"}
  - {name: saved, type: boolean, required: false, desc: "Keeps its state between worlds, default true"}
  - {name: synced, type: boolean, required: false, desc: "Other players see it, default true"}
  - {name: replace, type: boolean, required: false, desc: "true = make a switch with this label anew, default false"}
  - {name: newLabel, type: string, required: false, desc: "Only give the switch with this label another name"}
  - {name: remove, type: boolean, required: false, desc: "true = only take the switch with this label away; the objects that it switched stay as they are in the scene"}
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
object Fail(string error) => new { success = false, error };
string At(GameObject g) => "/" + AnimationUtility.CalculateTransformPath(g.transform, null);
const string MA = "nadena.dev.modular_avatar.core.";
Type item = T(MA + "ModularAvatarMenuItem"), installer = T(MA + "ModularAvatarMenuInstaller"), reference = T(MA + "AvatarObjectReference"), toggle = T(MA + "ModularAvatarObjectToggle"), setter = T(MA + "ModularAvatarMaterialSetter"), changer = T(MA + "ModularAvatarShapeChanger");
if (item == null) return Fail("Modular Avatar is not in this project; the tool vpm_manage adds it: nadena.dev.modular-avatar");
if (new[] { installer, reference, toggle, setter, changer }.Any(t => t == null)) return Fail("this Modular Avatar is too old for menu switches: update it");
var avatar = Avatar((string)args["avatarName"]); string label = (string)args["label"], submenu = (string)args["submenu"] ?? "", group = (string)args["group"] ?? "";
if (string.IsNullOrWhiteSpace(label)) return Fail("label required: what the menu shows, e.g. Hat");
object Get(object on, string name) => on?.GetType().GetField(name)?.GetValue(on);
void Set(object on, string name, object value)
{
    var p = on.GetType().GetProperty(name); var f = on.GetType().GetField(name);
    if (p != null) p.SetValue(on, value); else if (f != null) f.SetValue(on, value); else throw new MissingMemberException("this Modular Avatar is too old: its " + on.GetType().Name + " has no " + name);
}
object New(Type type, params (string name, object value)[] fields) { var o = Activator.CreateInstance(type); foreach (var (name, value) in fields) Set(o, name, value); return o; }
object Ref(GameObject g) { var r = Activator.CreateInstance(reference); reference.GetMethod("Set").Invoke(r, new object[] { g }); return r; }
GameObject In(string n)
{
    var same = avatar.GetComponentsInChildren<Transform>(true).Where(t => t != avatar.transform && n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: At(t.gameObject))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("the avatar has no object '" + n + "'");
    if (same.Length > 1) throw new ArgumentException(same.Length + " objects of the avatar match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
GameObject[] Objects(string key) => (args[key] is JArray list ? list.Select(x => (string)x) : (string)args[key] is string one ? new[] { one } : new string[0]).Select(In).Distinct().ToArray();
var shown = Objects("objects"); var hidden = Objects("hide"); var both = shown.Intersect(hidden).FirstOrDefault(); if (both != null) return Fail(both.name + " is in objects and in hide");

// The scene stays as it is: each object is only changed while the switch is in the other state.
Type toggled = toggle.GetProperty("Objects").PropertyType.GetGenericArguments()[0], slot = setter.GetProperty("Objects").PropertyType.GetGenericArguments()[0], shape = changer.GetProperty("Shapes").PropertyType.GetGenericArguments()[0];
List<object> whileOn = new List<object>(), whileOff = new List<object>(), slots = new List<object>(), shapes = new List<object>();
foreach (var g in shown.Concat(hidden)) (g.activeSelf == shown.Contains(g) ? whileOff : whileOn).Add(New(toggled, ("Object", Ref(g)), ("Active", !g.activeSelf)));
foreach (var m in ((args["materials"] as JObject) ?? new JObject()).Properties())
{
    var other = AssetDatabase.LoadAssetAtPath<Material>((string)m.Value); if (other == null) return Fail("materials: there is no material at " + m.Value);
    var used = avatar.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials.Select((now, i) => (r, now, i))).Where(x => x.now != null).ToArray();
    var hit = used.Where(x => x.now.name == m.Name || AssetDatabase.GetAssetPath(x.now) == m.Name).ToArray();
    if (hit.Length == 0) return Fail("materials: nothing on the avatar uses '" + m.Name + "'. In use: " + string.Join(", ", used.Select(x => x.now.name).Distinct().Take(40)));
    slots.AddRange(hit.Select(x => New(slot, ("Object", Ref(x.r.gameObject)), ("Material", other), ("MaterialIndex", x.i))));
}
foreach (var s in ((args["shapes"] as JObject) ?? new JObject()).Properties())
{
    var on = avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null && r.sharedMesh.GetBlendShapeIndex(s.Name) >= 0).ToArray();
    if (on.Length == 0) return Fail("shapes: no mesh of the avatar has a blend shape '" + s.Name + "'");
    shapes.AddRange(on.Select(r => New(shape, ("Object", Ref(r.gameObject)), ("ShapeName", s.Name), ("ChangeType", Enum.Parse(shape.GetField("ChangeType").FieldType, "Set")), ("Value", (float)s.Value))));
}

var control = item.GetField("Control"); Type controlType = control.FieldType, parameterType = controlType.GetField("parameter").FieldType, labelType = controlType.GetField("labels").FieldType.GetElementType();
bool IsSubmenu(Component c) => Get(control.GetValue(c), "type")?.ToString() == "SubMenu";
string Label(Component c) => Get(c, "label") is string l && l != "" ? l : c.name;
var items = avatar.GetComponentsInChildren(item, true); string undo = "MCP menu switch " + label;
Component Page(Component c) => c.transform.parent != null && c.transform.parent.GetComponent(item) is Component p && p != null && IsSubmenu(p) ? p : null;
string InMenu(Component c) => (Page(c) is Component p ? Label(p) + "/" : "") + Label(c);

// The clothes themselves can carry the switch. Remove only its components in that case.
var parts = new[] { toggle, setter, changer, installer, item };
bool Alone(Component c) => c.transform.childCount == 0 && !shown.Contains(c.gameObject) && !hidden.Contains(c.gameObject)
    && c.GetComponents<Component>().All(x => x is Transform || x != null && parts.Contains(x.GetType()));
void Away(Component c)
{
    if (Alone(c)) Undo.DestroyObjectImmediate(c.gameObject);
    else foreach (var p in parts) foreach (var x in c.GetComponents(p)) Undo.DestroyObjectImmediate(x);
}

string newLabel = (string)args["newLabel"]; bool remove = (bool?)args["remove"] ?? false;
if (remove || !string.IsNullOrWhiteSpace(newLabel))
{
    if (remove && newLabel != null) return Fail("either newLabel or remove");
    var same = items.Where(c => !IsSubmenu(c) && (InMenu(c) == (submenu == "" ? "" : submenu + "/") + label || submenu == "" && Label(c) == label)).ToArray();
    if (same.Length != 1) return Fail((same.Length == 0 ? "Modular Avatar has no switch '" + label + "' on this avatar" : "there are " + same.Length + " switches '" + label + "', say which with submenu") + ". It has: " + string.Join(", ", items.Where(c => !IsSubmenu(c)).Select(InMenu).Take(60)));
    var hit = same[0]; var page = Page(hit); string was = InMenu(hit);
    if (!remove)
    {
        if (items.Any(c => c != hit && Page(c) == page && Label(c) == newLabel)) return Fail("the menu has '" + newLabel + "' there already");
        Undo.RecordObject(hit, undo); Undo.RecordObject(hit.gameObject, undo); if (hit.name == "Menu " + Label(hit).Replace("/", "_")) hit.gameObject.name = "Menu " + newLabel.Replace("/", "_"); Set(hit, "label", newLabel);
        PrefabUtility.RecordPrefabInstancePropertyModifications(hit); PrefabUtility.RecordPrefabInstancePropertyModifications(hit.gameObject); return new { success = true, was, inMenu = InMenu(hit), item = At(hit.gameObject) };
    }
    string item0 = At(hit.gameObject);
    Away(hit); bool pageToo = page != null && Alone(page); string pageName = page != null ? Label(page) : null; if (pageToo) Away(page);
    return new { success = true, removed = was, item = item0, emptySubmenuRemoved = pageToo ? pageName : null, left = avatar.GetComponentsInChildren(item, true).Where(c => !IsSubmenu(c)).Select(InMenu).ToArray() };
}
int place = 0; string position = args["position"]?.ToString();
if (!string.IsNullOrWhiteSpace(position) && !int.TryParse(position, out place)) return Fail("Use a whole number for position. Omit it for last.");
bool changesNothing = whileOn.Count + whileOff.Count + slots.Count + shapes.Count == 0;
if (changesNothing && group == "") return Fail("nothing to switch: give objects, hide, materials or shapes. Only an entry of a group may change nothing");

var pages = items.Where(c => submenu != "" && IsSubmenu(c) && Label(c) == submenu).ToArray();
if (pages.Length > 1) return Fail("Several submenus are called '" + submenu + "'. Give them distinct names first.");
if (pages.Length == 1 && Get(pages[0], "MenuSource")?.ToString() != "Children")
    return Fail("Choose a different submenu or set the menu source of '" + submenu + "' to Children in Modular Avatar.");
var menu = pages.FirstOrDefault()?.gameObject;
var matches = items.Where(c => !IsSubmenu(c) && Label(c) == label && (submenu == "" ? c.GetComponent(installer) != null : menu != null && c.transform.parent == menu.transform)).ToArray();
if (matches.Length > 1) return Fail("Several switches are called '" + label + "'. Give them distinct names first: " + string.Join(", ", matches.Select(c => At(c.gameObject))));
var old = matches.FirstOrDefault();
if (old != null && !((bool?)args["replace"] ?? false)) return Fail("the avatar has this switch already: " + At(old.gameObject) + ". replace: true makes it anew, with only what this call says");
var rest = group == "" ? new Component[0] : items.Where(c => c != old && !IsSubmenu(c) && (string)Get(Get(control.GetValue(c), "parameter"), "name") == group).ToArray();
bool startsOn = (bool?)args["startsOn"] ?? ((changesNothing || shown.Length > 0 && shown.All(g => g.activeSelf)) && !rest.Any(c => (bool)Get(c, "isDefault")));

GameObject made = null;
GameObject Item(string name, Transform parent, string type, string parameter, params (string name, object value)[] fields)
{
    var g = new GameObject("Menu " + name.Replace("/", "_")); if (made == null) made = g; g.transform.SetParent(parent, false); var c = g.AddComponent(item);
    control.SetValue(c, New(controlType, ("type", Enum.Parse(controlType.GetField("type").FieldType, type)), ("value", 1f), ("parameter", New(parameterType, ("name", parameter))), ("subParameters", Array.CreateInstance(parameterType, 0)), ("labels", Array.CreateInstance(labelType, 0))));
    Set(c, "label", name); foreach (var (n, value) in fields) Set(c, n, value); return g;
}
GameObject added;
try
{
    if (submenu != "" && menu == null) { menu = Item(submenu, avatar.transform, "SubMenu", "", ("MenuSource", Enum.Parse(item.GetField("MenuSource").FieldType, "Children"))); menu.AddComponent(installer); }
    added = Item(label, menu != null ? menu.transform : avatar.transform, "Toggle", group, ("automaticValue", true), ("isDefault", startsOn), ("isSaved", (bool?)args["saved"] ?? true), ("isSynced", (bool?)args["synced"] ?? true));
    if (menu == null) added.AddComponent(installer);
    foreach (var (type, list, values, inverted) in new[] { (toggle, "Objects", whileOn, false), (toggle, "Objects", whileOff, true), (setter, "Objects", slots, false), (changer, "Shapes", shapes, false) })
    {
        if (values.Count == 0) continue;
        var c = added.AddComponent(type); var to = (IList)Activator.CreateInstance(type.GetProperty(list).PropertyType); foreach (var v in values) to.Add(v); Set(c, list, to); Set(c, "Inverted", inverted);
    }
}
catch { if (made != null) UnityEngine.Object.DestroyImmediate(made); throw; }
bool replaced = old != null; if (replaced) added.transform.SetSiblingIndex(old.transform.GetSiblingIndex()); Undo.RegisterCreatedObjectUndo(made, undo); if (old != null) Away(old);
var row = added.transform.parent.Cast<Transform>().Where(t => t != added.transform && t.GetComponent(item) != null).ToArray();
if (place > 0 && place <= row.Length) added.transform.SetSiblingIndex(row[place - 1].GetSiblingIndex() - (added.transform.GetSiblingIndex() < row[place - 1].GetSiblingIndex() ? 1 : 0));
if (startsOn) foreach (var c in rest) { Undo.RecordObject(c, undo); Set(c, "isDefault", false); PrefabUtility.RecordPrefabInstancePropertyModifications(c); }
return new { success = true, item = At(added), inMenu = (menu != null ? submenu + "/" : "") + label, startsOn, parameter = group == "" ? null : group, onlyWhileOn = shown.Select(At).ToArray(), goneWhileOn = hidden.Select(At).ToArray(), materialSlots = slots.Count, blendShapes = shapes.Count, replaced,
    note = "The avatar gets the menu item when it is built. To test it: ndmf_bake_run, then the recipe vrc_avatar_menu_try with its outputPrefabPath as avatarName." };
```
