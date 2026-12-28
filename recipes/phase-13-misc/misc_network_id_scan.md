---
name: misc_network_id_scan
old_tool: misc_network_id_scan
request_type: miscNetworkIdScan
description: "List the network IDs saved in the open world scene (VRCSceneDescriptor) with the objects they belong to."
category: phase-13-misc
tags: [vrchat, world, network-id, scan]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("VRC.SDKBase.VRC_SceneDescriptor")).FirstOrDefault(t => t != null);
if (type == null) return new { success = false, error = "the VRChat SDK is not in this project" };
var world = UnityEngine.Object.FindFirstObjectByType(type, FindObjectsInactive.Include);
if (world == null) return new { success = false, error = "no VRCSceneDescriptor in the open scenes" };
var list = type.GetProperty("NetworkIDCollection")?.GetValue(world) as System.Collections.IList;
if (list == null) return new { success = false, error = "this SDK version keeps the network IDs in another place" };
object Get(object pair, string n) => pair.GetType().GetField(n)?.GetValue(pair) ?? pair.GetType().GetProperty(n)?.GetValue(pair);
return new { success = true, count = list.Count, ids = list.Cast<object>().Take(200).Select(p => new { id = Get(p, "ID"), path = Get(p, "gameObject") is GameObject g && g != null ? At(g.transform) : "(missing object)" }).ToArray() };
```
