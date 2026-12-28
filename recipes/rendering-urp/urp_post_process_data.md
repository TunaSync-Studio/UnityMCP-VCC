---
name: urp_post_process_data
old_tool: urp_post_process_data
request_type: urpPostProcessData
description: "Say whether the renderers of the URP asset can draw post-processing: each needs a Post Process Data asset; also shows the HDR and colour grading settings. Not for VRChat, which uses the built-in pipeline."
category: rendering-urp
tags: [unity, urp, postprocessing]
params:
  - {name: assetPath, type: string, required: false, desc: "The URP asset; empty = the one in use"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string assetPath = (string)args["assetPath"]; var asset = string.IsNullOrEmpty(assetPath) ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline : AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(assetPath);
if (asset == null) return new { success = false, error = string.IsNullOrEmpty(assetPath) ? "this project uses the built-in pipeline, as VRChat needs it, so there is no URP renderer; pass assetPath to read a URP asset all the same" : "no render pipeline asset at '" + assetPath + "'" };
var pipeline = new SerializedObject(asset); var list = pipeline.FindProperty("m_RendererDataList"); if (list == null) return new { success = false, error = asset.name + " is a " + asset.GetType().Name + ", not a URP asset" };
var renderers = Enumerable.Range(0, list.arraySize).Select(i => (i, data: list.GetArrayElementAtIndex(i).objectReferenceValue)).Where(x => x.data != null).Select(x => (x.i, x.data, so: new SerializedObject(x.data))).ToArray();
string Choice(string field) { var p = pipeline.FindProperty(field); return p == null || p.enumValueIndex < 0 ? null : p.enumDisplayNames[p.enumValueIndex]; }
return new { success = true, urpAsset = AssetDatabase.GetAssetPath(asset), hdr = pipeline.FindProperty("m_SupportsHDR")?.boolValue, gradingMode = Choice("m_ColorGradingMode"), renderers = renderers.Select(x => { var data = x.so.FindProperty("postProcessData")?.objectReferenceValue; return new { renderer = x.data.name, postProcessing = data != null, data = data != null ? AssetDatabase.GetAssetPath(data) : null }; }).ToArray() };
```
