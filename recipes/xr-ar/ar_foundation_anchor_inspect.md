---
name: ar_foundation_anchor_inspect
old_tool: ar_foundation_anchor_inspect
request_type: arFoundationAnchorInspect
description: "List the AR Foundation anchors in the open scenes."
category: xr-ar
tags: [ar, anchor, list]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = T("UnityEngine.XR.ARFoundation.ARAnchor");
if (type == null) return new { success = false, error = "AR Foundation is not in this project" };
var found = UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None).OfType<Component>().ToList();
return new { success = true, count = found.Count, type = type.FullName, objects = found.Select(c => new { path = At(c.transform), component = c.GetType().Name, active = c.gameObject.activeInHierarchy }).OrderBy(c => c.path).Take(100).ToArray() };
```
