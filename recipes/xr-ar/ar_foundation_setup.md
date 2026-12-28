---
name: ar_foundation_setup
old_tool: ar_foundation_setup
request_type: arFoundationSetup
description: "Put into the open scene what AR Foundation needs: an AR Session and an XR Origin with an AR camera. What is there already stays."
category: xr-ar
tags: [unity, ar, arfoundation, session]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: System.Text.RegularExpressions
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var session = T("UnityEngine.XR.ARFoundation.ARSession"); var cameraManager = T("UnityEngine.XR.ARFoundation.ARCameraManager"); if (session == null || cameraManager == null) return new { success = false, error = "the package AR Foundation is not in this project" };
var otherCameras = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).Where(c => c.CompareTag("MainCamera") && c.GetComponent(cameraManager) == null).Select(c => At(c.transform)).ToArray();
var made = new List<string>(); var there = new List<string>(); string missing = null;
void Need(Type type, string menuPattern) // what the menu GameObject > XR makes
{
    var found = UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>().FirstOrDefault(); if (found != null) { there.Add(At(found.transform)); return; }
    var menu = TypeCache.GetMethodsWithAttribute<MenuItem>().FirstOrDefault(m => m.GetCustomAttributes<MenuItem>().Any(a => !a.validate && Regex.IsMatch(a.menuItem, menuPattern))); if (menu == null) { missing = "no menu entry like " + menuPattern + " in this version"; return; }
    Selection.activeGameObject = null; menu.Invoke(null, menu.GetParameters().Length == 1 ? new object[] { new MenuCommand(null) } : null); if (Selection.activeGameObject != null) made.Add(At(Selection.activeGameObject.transform));
}
Need(session, "^GameObject/XR/AR Session$"); Need(cameraManager, @"^GameObject/XR/XR Origin \((Mobile )?AR\)$");
return new { success = missing == null, error = missing, made, alreadyThere = there, warning = otherCameras.Length > 0 && made.Count > 0 ? "another camera has the tag MainCamera and would hide the AR camera: " + string.Join(", ", otherCameras) : null };
```
