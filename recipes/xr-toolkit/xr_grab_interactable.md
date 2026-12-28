---
name: xr_grab_interactable
old_tool: xr_grab_interactable
request_type: xrGrabInteractable
description: "List the XR Grab Interactables of the XR Interaction Toolkit in the open scenes."
category: xr-toolkit
tags: [xr, vr, grab, list]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = T("UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable") ?? T("UnityEngine.XR.Interaction.Toolkit.XRGrabInteractable");
if (type == null) return new { success = false, error = "the XR Interaction Toolkit is not in this project" };
var found = UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None).OfType<Component>().ToList();
return new { success = true, count = found.Count, type = type.FullName, objects = found.Select(c => new { path = At(c.transform), component = c.GetType().Name, active = c.gameObject.activeInHierarchy }).OrderBy(c => c.path).Take(100).ToArray() };
```
