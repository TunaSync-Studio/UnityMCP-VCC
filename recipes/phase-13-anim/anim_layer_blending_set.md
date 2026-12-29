---
name: anim_layer_blending_set
old_tool: anim_layer_blending_set
request_type: animLayerBlendingSet
description: "Set an AnimatorController layer to Override or Additive blending."
category: phase-13-anim
tags: [animator, controller, layer, blending]
params:
  - {name: controllerPath, type: string, required: true, desc: "Asset path of the .controller"}
  - {name: layerIndex, type: integer, required: false, desc: "Layer number from the top, default 0"}
  - {name: blending, type: string, required: true, desc: "Override or Additive"}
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
int layerIndex = (int?)args["layerIndex"] ?? 0;
if (layerIndex < 0 || layerIndex >= ac.layers.Length) return new { success = false, error = "layerIndex: 0 to " + (ac.layers.Length - 1) };
if (!Enum.TryParse<AnimatorLayerBlendingMode>((string)args["blending"], true, out var mode) || !Enum.IsDefined(typeof(AnimatorLayerBlendingMode), mode)) return new { success = false, error = "blending: Override or Additive" };
var layers = ac.layers; layers[layerIndex].blendingMode = mode; ac.layers = layers; // layers is a copy
EditorUtility.SetDirty(ac); AssetDatabase.SaveAssetIfDirty(ac);
return new { success = true, layer = layers[layerIndex].name, blending = mode.ToString() };
```
