---
name: cinemachine_extension_add
old_tool: cinemachine_extension_add
request_type: cinemachineExtensionAdd
description: "Add an extension to a Cinemachine virtual camera, e.g. the collider that keeps walls out of the picture or the confiner that keeps the camera inside an area. Without a name it lists the extensions there are."
category: camera-cinemachine
tags: [unity, cinemachine, camera, extension]
params:
  - {name: extension, type: string, required: false, desc: "Class name, with or without Cinemachine, like Confiner; empty = list them"}
  - {name: targetName, type: string, required: false, desc: "Name or path of an active virtual camera; empty = the selected one"}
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
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var parent = T("Cinemachine.CinemachineExtension") ?? T("Unity.Cinemachine.CinemachineExtension"); var camera = T("Cinemachine.CinemachineVirtualCameraBase") ?? T("Unity.Cinemachine.CinemachineVirtualCameraBase");
if (parent == null || camera == null) return new { success = false, error = "Cinemachine is not in this project" };
var types = TypeCache.GetTypesDerivedFrom(parent).Where(t => !t.IsAbstract).OrderBy(t => t.Name).ToArray(); string name = (string)args["extension"]; if (string.IsNullOrEmpty(name)) return new { success = true, available = types.Select(t => t.Name).ToArray() };
var type = types.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(t.Name, "Cinemachine" + name, StringComparison.OrdinalIgnoreCase)); if (type == null) return new { success = false, error = "no extension '" + name + "'", available = types.Select(t => t.Name).ToArray() };
var go = Resolve((string)args["targetName"]); if (go == null) return new { success = false, error = "targetName required, or select a virtual camera" };
if (go.GetComponent(camera) == null) return new { success = false, error = go.name + " is not a Cinemachine virtual camera" };
if (go.GetComponent(type) != null) return new { success = false, error = go.name + " has " + type.Name + " already" };
Undo.AddComponent(go, type);
return new { success = true, target = go.name, extension = type.Name };
```
