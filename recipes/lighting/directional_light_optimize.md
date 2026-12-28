---
name: directional_light_optimize
old_tool: directional_light_optimize
request_type: directionalLightOptimize
description: "List the lights of the open scenes, inactive ones included, with type, mode and shadows, and the ambient light. Only reads."
category: lighting
tags: [light, directional, ambient, audit]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);

return new { success = true, total = lights.Length, directional = lights.Count(l => l.type == LightType.Directional), realtime = lights.Count(l => l.lightmapBakeType == LightmapBakeType.Realtime),
    lights = lights.Select(l => new { path = At(l.transform), type = l.type.ToString(), mode = l.lightmapBakeType.ToString(), shadows = l.shadows.ToString(), l.intensity, l.range, active = l.isActiveAndEnabled }).OrderBy(l => l.path).Take(100).ToArray(),
    ambientMode = RenderSettings.ambientMode.ToString(), ambientIntensity = RenderSettings.ambientIntensity, ambientSkyColor = "#" + ColorUtility.ToHtmlStringRGB(RenderSettings.ambientSkyColor) };
```
