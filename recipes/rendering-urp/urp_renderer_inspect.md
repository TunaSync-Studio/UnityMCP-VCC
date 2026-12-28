---
name: urp_renderer_inspect
old_tool: urp_renderer_inspect
request_type: urpRendererInspect
description: "Show the renderers of the URP asset: name, rendering path, which one is the default and how many renderer features each has. Not for VRChat, which uses the built-in pipeline."
category: rendering-urp
tags: [unity, urp, renderer]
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
int first = pipeline.FindProperty("m_DefaultRendererIndex").intValue; string Mode(SerializedObject so) { var p = so.FindProperty("m_RenderingMode"); return p == null || p.enumValueIndex < 0 ? null : p.enumDisplayNames[p.enumValueIndex]; }
return new { success = true, urpAsset = AssetDatabase.GetAssetPath(asset), renderers = renderers.Select(x => new { index = x.i, x.data.name, type = x.data.GetType().Name, path = AssetDatabase.GetAssetPath(x.data), isDefault = x.i == first, renderingPath = Mode(x.so), features = x.so.FindProperty("m_RendererFeatures")?.arraySize ?? 0 }).ToArray(), empty = list.arraySize - renderers.Length };
```
