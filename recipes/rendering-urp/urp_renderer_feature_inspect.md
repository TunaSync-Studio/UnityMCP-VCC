---
name: urp_renderer_feature_inspect
old_tool: urp_renderer_feature_inspect
request_type: urpRendererFeatureInspect
description: "List the renderer features of the URP asset, like decals or ambient occlusion: which renderer has them and whether they are on. Not for VRChat, which uses the built-in pipeline."
category: rendering-urp
tags: [unity, urp, renderer-feature]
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
return new { success = true, urpAsset = AssetDatabase.GetAssetPath(asset), renderers = renderers.Select(x => { var f = x.so.FindProperty("m_RendererFeatures"); var all = Enumerable.Range(0, f?.arraySize ?? 0).Select(i => f.GetArrayElementAtIndex(i).objectReferenceValue).ToArray(); return new { renderer = x.data.name, features = all.Where(o => o != null).Select(o => new { o.name, type = o.GetType().Name, on = new SerializedObject(o).FindProperty("m_Active")?.boolValue }).ToArray(), lost = all.Count(o => o == null) }; }).ToArray() };
```
