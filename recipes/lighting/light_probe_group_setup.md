---
name: light_probe_group_setup
old_tool: light_probe_group_setup
request_type: lightProbeGroupSetup
description: "List the light probe groups of the open scenes, inactive ones included, with their number of probes. Only reads."
category: lighting
tags: [unity, lightprobe]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var groups = UnityEngine.Object.FindObjectsByType<LightProbeGroup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
return new { success = true, groupCount = groups.Length, totalProbes = groups.Sum(g => g.probePositions.Length), groups = groups.Select(g => new { path = At(g.transform), probes = g.probePositions.Length, active = g.isActiveAndEnabled }).ToArray(), bakedProbes = LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0 };
```
