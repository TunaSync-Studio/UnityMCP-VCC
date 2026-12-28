---
name: shadow_caster_setup
old_tool: shadow_caster_setup
request_type: shadowCasterSetup
description: "List the lights of the open scenes that cast shadows, inactive ones included. Only reads."
category: lighting
tags: [shadow, light, audit]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);

return new { success = true, totalLights = lights.Length, withShadows = lights.Where(l => l.shadows != LightShadows.None).Select(l => new { path = At(l.transform), shadows = l.shadows.ToString(), mode = l.lightmapBakeType.ToString() }).ToArray() };
```
