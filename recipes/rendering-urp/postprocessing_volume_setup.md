---
name: postprocessing_volume_setup
old_tool: postprocessing_volume_setup
request_type: postProcessingVolumeSetup
description: "List the Post Processing volumes of the open scenes and whether a camera sees them. This is the package that VRChat worlds can use; there the reference camera of the scene descriptor counts."
category: rendering-urp
tags: [postprocessing, volume, bloom, audit]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var volume = T("UnityEngine.Rendering.PostProcessing.PostProcessVolume"); var layer = T("UnityEngine.Rendering.PostProcessing.PostProcessLayer");
if (volume == null || layer == null) return new { success = false, error = "Post Processing (com.unity.postprocessing) is not in this project" };
var cameras = UnityEngine.Object.FindObjectsByType(layer, FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>().Select(c => new { path = At(c.transform), layers = ((LayerMask)layer.GetField("volumeLayer").GetValue(c)).value }).ToList();
var volumes = UnityEngine.Object.FindObjectsByType(volume, FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>().Select(v => new { path = At(v.transform), active = v.gameObject.activeInHierarchy, isGlobal = (bool)volume.GetField("isGlobal").GetValue(v), weight = (float)volume.GetField("weight").GetValue(v), profile = (volume.GetField("sharedProfile").GetValue(v) as UnityEngine.Object) is UnityEngine.Object p && p != null ? p.name : null, layer = LayerMask.LayerToName(v.gameObject.layer), seenBy = cameras.Where(c => (c.layers & (1 << v.gameObject.layer)) != 0).Select(c => c.path).ToArray() }).ToArray();
return new { success = true, volumes, camerasWithPostProcessLayer = cameras.Select(c => c.path).ToArray(), warning = volumes.Any(v => v.active && v.seenBy.Length == 0) ? "a volume is on a layer that no camera's Post-process Layer looks at, so it does nothing" : null };
```
