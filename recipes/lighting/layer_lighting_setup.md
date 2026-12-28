---
name: layer_lighting_setup
old_tool: layer_lighting_setup
request_type: layerLightingSetup
description: "Show which realtime and mixed lights shine on which layer: every layer that visible objects of the open scenes use, with the lights that reach it. Only reads; light_culling_mask_set changes the layers of a light."
category: lighting
tags: [unity, light, layer, culling-mask]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.isActiveAndEnabled && l.lightmapBakeType != LightmapBakeType.Baked).ToArray();
var layers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled).GroupBy(r => r.gameObject.layer).OrderBy(g => g.Key).Select(g => new { layer = g.Key + ": " + LayerMask.LayerToName(g.Key), objects = g.Count(), lights = lights.Where(l => (l.cullingMask & (1 << g.Key)) != 0).Select(l => At(l.transform)).OrderBy(p => p).ToArray() }).ToArray();
return new { success = true, lights = lights.Length, layers, noLight = layers.Where(l => l.lights.Length == 0).Select(l => l.layer).ToArray(), bakedLightsLeftOut = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.isActiveAndEnabled && l.lightmapBakeType == LightmapBakeType.Baked), ambientMode = RenderSettings.ambientMode.ToString() };
```
