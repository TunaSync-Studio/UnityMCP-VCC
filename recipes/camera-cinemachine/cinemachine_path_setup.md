---
name: cinemachine_path_setup
old_tool: cinemachine_path_setup
request_type: cinemachinePathSetup
description: "List the Cinemachine paths (CinemachinePath and CinemachineSmoothPath) in the open scenes."
category: camera-cinemachine
tags: [cinemachine, camera, path, dolly]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type FindType(string n) { foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { Type[] ts; try { ts = a.GetTypes(); } catch { continue; } var t = ts.FirstOrDefault(x => x.Name == n || x.FullName == n); if (t != null) return t; } return null; }
string At(Component c) { var t = c.transform; var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = FindType("CinemachinePathBase");
if (type == null) return new { success = false, error = "Cinemachine is not in this project" };
var found = UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None).OfType<Component>().ToList();
return new { success = true, count = found.Count, type = type.FullName, objects = found.Select(c => new { path = At(c), component = c.GetType().Name, active = c.gameObject.activeInHierarchy }).OrderBy(c => c.path).Take(100).ToArray() };
```
