---
name: component_add_remove
old_tool: component_add_remove
request_type: componentAddRemove
description: "Add a component to a GameObject, or remove one, by its type name."
category: hierarchy
tags: [component, add, remove]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: componentType, type: string, required: true, desc: "Type name such as BoxCollider, or the full name with its namespace"}
  - {name: action, type: string, required: false, desc: "enum: add|remove - default add"}
kind: recipe
sync: sync
requires: []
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
var go = Resolve((string)args["targetName"]);
if (go == null) return new { success = false, error = "targetName required, or select an object" };
string name = (string)args["componentType"], action = (string)args["action"] ?? "add";
if (action != "add" && action != "remove") return new { success = false, error = "action: add or remove" };
var types = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => { try { return a.GetTypes(); } catch { return new Type[0]; } })
    .Where(t => (t.Name == name || t.FullName == name) && typeof(Component).IsAssignableFrom(t) && !t.IsAbstract).ToList();
if (types.Count > 1 && types.Count(t => t.FullName == name) == 1) types = types.Where(t => t.FullName == name).ToList();
if (types.Count != 1) return new { success = false, error = types.Count == 0 ? "componentType: no component type named '" + name + "'" : "several component types have this name, give the full one", types = types.Select(t => t.FullName).ToArray() };
if (action == "add")
{
    var added = Undo.AddComponent(go, types[0]);
    return new { success = added != null, error = added != null ? null : "Unity did not add it: the object may have one already that allows no second", target = go.name, component = types[0].FullName, count = go.GetComponents(types[0]).Length };
}
var c = go.GetComponent(types[0]);
if (c == null) return new { success = false, error = go.name + " has no " + types[0].Name };
Undo.DestroyObjectImmediate(c);
return new { success = c == null, error = c == null ? null : "Unity did not remove it: another component of the object needs it", target = go.name, component = types[0].FullName, count = go.GetComponents(types[0]).Length };
```
