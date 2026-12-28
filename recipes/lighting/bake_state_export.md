---
name: bake_state_export
old_tool: bake_state_export
request_type: bakeStateExport
description: "Read the lighting settings of the active scene: baker, resolution, samples and whether a bake is running."
category: lighting
tags: [unity, bake, settings]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
bool has = Lightmapping.TryGetLightingSettings(out var s);
return new { success = true, isRunning = Lightmapping.isRunning, settings = has ? s.name : "(none: Unity's defaults)", asset = has ? AssetDatabase.GetAssetPath(s) : null, bakedGI = has && s.bakedGI, realtimeGI = has && s.realtimeGI, lightmapper = has ? s.lightmapper.ToString() : null,
    lightmapResolution = has ? s.lightmapResolution : (float?)null, lightmapMaxSize = has ? s.lightmapMaxSize : (int?)null, directSamples = has ? s.directSampleCount : (int?)null, indirectSamples = has ? s.indirectSampleCount : (int?)null, environmentSamples = has ? s.environmentSampleCount : (int?)null, bounces = has ? s.maxBounces : (int?)null };
```
