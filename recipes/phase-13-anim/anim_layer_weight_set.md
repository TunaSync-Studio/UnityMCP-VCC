---
name: anim_layer_weight_set
old_tool: anim_layer_weight_set
request_type: animLayerWeightSet
description: "Set the default weight of an Animator Controller layer. The first layer always has weight 1."
category: phase-13-anim
tags: [animator, controller, layer, weight]
params:
  - {name: controllerPath, type: string, required: true, desc: "Asset path of the .controller"}
  - {name: layerIndex, type: integer, required: true, desc: "Layer number from the top, 1 or higher"}
  - {name: weight, type: number, required: true, desc: "0 to 1"}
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
int layerIndex = (int?)args["layerIndex"] ?? 0; float weight = (float?)args["weight"] ?? -1f;
if (layerIndex < 1 || layerIndex >= ac.layers.Length) return new { success = false, error = "layerIndex: 1 to " + (ac.layers.Length - 1) + "; layer 0 always has weight 1" };
if (weight < 0f || weight > 1f) return new { success = false, error = "weight required: 0 to 1" };
var layers = ac.layers; layers[layerIndex].defaultWeight = weight; ac.layers = layers; // layers is a copy
EditorUtility.SetDirty(ac); AssetDatabase.SaveAssetIfDirty(ac);
return new { success = true, layer = layers[layerIndex].name, weight };
```
