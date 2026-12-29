---
name: anim_layer_mask_set
old_tool: anim_layer_mask_set
request_type: animLayerMaskSet
description: "Give an AnimatorController layer an AvatarMask, or remove the mask."
category: phase-13-anim
tags: [animator, controller, layer, avatar-mask]
params:
  - {name: controllerPath, type: string, required: true, desc: "Asset path of the .controller"}
  - {name: layerIndex, type: integer, required: false, desc: "Layer number from the top, default 0"}
  - {name: maskPath, type: string, required: false, desc: "Asset path of the AvatarMask; empty = remove the present one"}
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
string maskPath = (string)args["maskPath"];
var mask = string.IsNullOrEmpty(maskPath) ? null : AssetDatabase.LoadAssetAtPath<AvatarMask>(maskPath);
if (mask == null && !string.IsNullOrEmpty(maskPath)) return new { success = false, error = "maskPath: no Avatar Mask at '" + maskPath + "', nothing was changed" };
var layers = ac.layers; var before = layers[layerIndex].avatarMask; layers[layerIndex].avatarMask = mask; ac.layers = layers; // layers is a copy
EditorUtility.SetDirty(ac); AssetDatabase.SaveAssetIfDirty(ac);
return new { success = true, layer = layers[layerIndex].name, mask = mask != null ? mask.name : null, before = before != null ? AssetDatabase.GetAssetPath(before) : null };
```
