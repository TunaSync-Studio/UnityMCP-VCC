---
name: animator_layer_add
old_tool: animator_layer_add
request_type: animatorLayerAdd
description: "Add a layer to an Animator Controller."
category: animation-animator
tags: [unity, animator, layer]
params:
  - {name: controllerPath, type: string, required: true, desc: "Animator Controller, e.g. Assets/MyAvatar/FX.controller"}
  - {name: layerName, type: string, required: false, desc: "Default NewLayer; must not exist yet"}
  - {name: weight, type: number, required: false, desc: "0 to 1, default 1"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
string controllerPath = (string)args["controllerPath"];
var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
if (ac == null) return new { success = false, error = "controllerPath: no Animator Controller at '" + controllerPath + "'" };
string layerName = (string)args["layerName"] ?? "NewLayer"; float weight = (float?)args["weight"] ?? 1f;
if (ac.layers.Any(l => l.name == layerName)) return new { success = false, error = "there is a layer with this name already: " + layerName };
ac.AddLayer(layerName);
var layers = ac.layers; layers[layers.Length - 1].defaultWeight = weight; ac.layers = layers; // layers is a copy
EditorUtility.SetDirty(ac); AssetDatabase.SaveAssetIfDirty(ac);
return new { success = true, layerName, layerIndex = layers.Length - 1, weight };
```
