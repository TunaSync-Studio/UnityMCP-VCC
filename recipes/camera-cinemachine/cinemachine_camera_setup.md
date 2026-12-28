---
name: cinemachine_camera_setup
old_tool: cinemachine_camera_setup
request_type: cinemachineCameraSetup
description: "Create a Cinemachine virtual camera in the scene and give the main camera a CinemachineBrain if it has none."
category: camera-cinemachine
tags: [unity, cinemachine]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type FindType(string n) { foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { Type[] ts; try { ts = a.GetTypes(); } catch { continue; } var t = ts.FirstOrDefault(x => x.Name == n || x.FullName == n); if (t != null) return t; } return null; }
var type = FindType("CinemachineVirtualCamera") ?? FindType("CinemachineCamera"); var brain = FindType("CinemachineBrain");
if (type == null || brain == null) return new { success = false, error = "Cinemachine is not in this project" };
var main = Camera.main; bool brainAdded = main != null && main.GetComponent(brain) == null;
if (brainAdded) Undo.AddComponent(main.gameObject, brain);
var go = new GameObject("CM Virtual Camera"); Undo.RegisterCreatedObjectUndo(go, "MCP Cinemachine setup"); Undo.AddComponent(go, type);
return new { success = true, camera = go.name, component = type.Name, mainCamera = main != null ? main.name : null, brainAdded, warning = main == null ? "no camera has the tag MainCamera, so no brain was added and the virtual camera has no effect" : null };
```
