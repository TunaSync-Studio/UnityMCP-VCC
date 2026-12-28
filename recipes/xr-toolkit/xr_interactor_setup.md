---
name: xr_interactor_setup
old_tool: xr_interactor_setup
request_type: xrInteractorSetup
description: "Add an interactor of the XR Interaction Toolkit to the scene, with which a player points at things (ray), touches them (direct) or snaps them in (socket). Not for VRChat, which has its own pickups and pointers."
category: xr-toolkit
tags: [unity, xr, interactor, vr]
params:
  - {name: kind, type: string, required: false, desc: "enum: ray|direct|socket - default ray"}
  - {name: parentName, type: string, required: false, desc: "Name or path of an active object to put it under, e.g. the right hand of the XR Origin"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: System.Text.RegularExpressions
GameObject Named(string n)
{
    if (string.IsNullOrEmpty(n)) return null;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
if (T("UnityEngine.XR.Interaction.Toolkit.XRInteractionManager") == null) return new { success = false, error = "the package XR Interaction Toolkit is not in this project" };
string kind = (string)args["kind"] ?? "ray"; if (!new[] { "ray", "direct", "socket" }.Contains(kind)) return new { success = false, error = "kind: ray, direct or socket" };
var parent = Named((string)args["parentName"]);
var menu = TypeCache.GetMethodsWithAttribute<MenuItem>().Select(m => (m, path: m.GetCustomAttributes<MenuItem>().FirstOrDefault(a => !a.validate)?.menuItem ?? "")).Where(x => Regex.IsMatch(x.path, "^GameObject/XR/(?!.*Device-based).*\\b" + kind + " Interactor", RegexOptions.IgnoreCase)).OrderBy(x => x.path.Length).FirstOrDefault();
if (menu.m == null) return new { success = false, error = "this version of the toolkit has no menu entry for a " + kind + " interactor" };
Selection.activeGameObject = null; menu.m.Invoke(null, menu.m.GetParameters().Length == 1 ? new object[] { new MenuCommand(parent) } : null); // the toolkit's own builder; it selects what it made
var made = Selection.activeGameObject; if (made == null) return new { success = false, error = menu.path + " made nothing" };
var parts = made.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name).ToArray();
return new { success = true, interactor = At(made.transform), components = parts, next = kind == "socket" ? null : "give the " + (parts.Contains("ActionBasedController") ? "controller" : "interactor") + " its input actions: the sample Starter Assets of the package has them" };
```
