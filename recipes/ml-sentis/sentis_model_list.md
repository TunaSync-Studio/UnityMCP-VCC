---
name: sentis_model_list
old_tool: sentis_model_list
request_type: sentisModelList
description: "List the neural network models (ModelAsset) of Unity's inference package, Sentis or Inference Engine."
category: ml-sentis
tags: [sentis, neural-network, onnx, model]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Unity.Sentis.ModelAsset") ?? a.GetType("Unity.InferenceEngine.ModelAsset")).FirstOrDefault(t => t != null);
if (type == null) return new { success = false, error = "Unity's inference package (Sentis) is not in this project" };
var paths = AssetDatabase.FindAssets("t:ModelAsset").Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p).ToArray();
return new { success = true, count = paths.Length, models = paths };
```
