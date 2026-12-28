---
name: graphics_settings_inspect
old_tool: graphics_settings_inspect
request_type: graphicsSettingsInspect
description: "Read the render pipeline, color space, and which shader variants builds leave out (lightmap, fog and instancing stripping)."
category: settings
tags: [graphics, render-pipeline, color-space, stripping]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var s = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]); string Mode(string n) => s.FindProperty(n)?.intValue == 0 ? "Automatic" : s.FindProperty(n) == null ? null : "Custom";
var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline; int instancing = s.FindProperty("m_InstancingStripping")?.intValue ?? 0;
return new { success = true, renderPipeline = pipeline != null ? pipeline.GetType().Name : "Built-in", colorSpace = PlayerSettings.colorSpace.ToString(), lightmapModes = Mode("m_LightmapStripping"), fogModes = Mode("m_FogStripping"), instancingVariants = new[] { "Strip Unused", "Strip All", "Keep All" }[Mathf.Clamp(instancing, 0, 2)] };
```
