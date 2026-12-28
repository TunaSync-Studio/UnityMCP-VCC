---
name: volume_override_add
old_tool: volume_override_add
request_type: volumeOverrideAdd
description: "List the post-processing volumes of URP or HDRP in the open scenes. VRChat uses the built-in pipeline, where they do nothing."
category: rendering-fx
tags: [postprocessing, volume, urp, hdrp]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type FindType(string n) { foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { Type[] ts; try { ts = a.GetTypes(); } catch { continue; } var t = ts.FirstOrDefault(x => x.Name == n || x.FullName == n); if (t != null) return t; } return null; }
string At(Component c) { var t = c.transform; var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = FindType("UnityEngine.Rendering.Volume");
if (type == null) return new { success = false, error = "URP and HDRP are not in this project, so there is no Volume component" };
var found = UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None).OfType<Component>().ToList();
return new { success = true, count = found.Count, type = type.FullName, objects = found.Select(c => new { path = At(c), component = c.GetType().Name, active = c.gameObject.activeInHierarchy }).OrderBy(c => c.path).Take(100).ToArray() };
```
