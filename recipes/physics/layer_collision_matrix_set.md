---
name: layer_collision_matrix_set
old_tool: layer_collision_matrix_set
request_type: layerCollisionMatrixSet
description: "Set up the layers and the collision matrix that a VRChat world must have before it can be uploaded, like Setup Layers for VRChat and Set Collision Matrix in the SDK's control panel. For one pair of layers use physics_layer_collision_matrix_set_pair."
category: physics
tags: [physics, layer, collision, matrix, vrchat, world, upload]
params:
  - {name: action, type: string, required: false, desc: "enum: report|set - default report"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string action = (string)args["action"] ?? "report"; if (action != "report" && action != "set") return new { success = false, error = "action: report or set" };
var layers = T("UpdateLayers"); if (layers == null || T("VRC.SDK3.Components.VRCSceneDescriptor") == null) return new { success = false, error = "the VRChat Worlds SDK is not in this project; only worlds need these layers" };
object Call(string n) => (layers.GetMethod(n, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, Type.EmptyTypes, null) ?? throw new MissingMethodException("this version of the SDK has no UpdateLayers." + n)).Invoke(null, null);
bool Layers() => (bool)Call("AreLayersSetup"); bool Matrix() => (bool)Call("IsCollisionLayerMatrixSetup"); string[] Names() => Enumerable.Range(0, 32).Select(LayerMask.LayerToName).ToArray();
if (action == "report") return new { success = true, layersReady = Layers(), matrixReady = Matrix(), layers = Names().Select((n, i) => i + " " + n).Where(s => !s.EndsWith(" ")).ToArray(), note = "layers 22 to 31 are yours" };
var before = Names(); if (!Layers()) Call("SetupEditorLayers"); if (!Matrix()) Call("SetupCollisionLayerMatrix"); AssetDatabase.SaveAssets();
var now = Names(); var moved = Enumerable.Range(0, 32).Where(i => before[i] != "" && before[i] != now[i]).Select(i => new { layer = i, was = before[i], now = now[i], newNumber = Array.IndexOf(now, before[i]) }).ToArray();
return new { success = Layers() && Matrix(), layersReady = Layers(), matrixReady = Matrix(), moved, note = moved.Length > 0 ? "objects keep the number of their layer: give those on a layer in moved its new number" : null };
```
