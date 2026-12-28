---
name: cinemachine_noise_profile
old_tool: cinemachine_noise_profile
request_type: cinemachineNoiseProfile
description: "List the Cinemachine camera shake components (Basic Multi Channel Perlin) in the open scenes."
category: camera-cinemachine
tags: [cinemachine, camera, shake, noise]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type FindType(string n) { foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { Type[] ts; try { ts = a.GetTypes(); } catch { continue; } var t = ts.FirstOrDefault(x => x.Name == n || x.FullName == n); if (t != null) return t; } return null; }
string At(Component c) { var t = c.transform; var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = FindType("CinemachineBasicMultiChannelPerlin");
if (type == null) return new { success = false, error = "Cinemachine is not in this project" };
var found = UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None).OfType<Component>().ToList();
return new { success = true, count = found.Count, type = type.FullName, objects = found.Select(c => new { path = At(c), component = c.GetType().Name, active = c.gameObject.activeInHierarchy }).OrderBy(c => c.path).Take(100).ToArray() };
```
