---
name: xr_origin_setup
old_tool: xr_origin_setup
request_type: xrOriginSetup
description: "List the XR Origins, the tracked player rigs, in the open scenes. There should be one."
category: xr-toolkit
tags: [xr, vr, origin, rig]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = T("Unity.XR.CoreUtils.XROrigin");
if (type == null) return new { success = false, error = "XR Core Utilities is not in this project" };
var found = UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None).OfType<Component>().ToList();
return new { success = true, count = found.Count, type = type.FullName, objects = found.Select(c => new { path = At(c.transform), component = c.GetType().Name, active = c.gameObject.activeInHierarchy }).OrderBy(c => c.path).Take(100).ToArray() };
```
