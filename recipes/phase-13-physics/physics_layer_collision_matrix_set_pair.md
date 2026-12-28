---
name: physics_layer_collision_matrix_set_pair
old_tool: physics_layer_collision_matrix_set_pair
request_type: physicsLayerCollisionMatrixSetPair
description: "Turn collisions between two layers off or on in the project's collision matrix. VRChat worlds need the SDK's own matrix for layers 0 to 21; the answer warns when it no longer fits."
category: phase-13-physics
tags: [physics, project-settings, layer, collision-matrix]
params:
  - {name: layerA, type: any, required: true, desc: "Layer number 0 to 31, or its name"}
  - {name: layerB, type: any, required: true, desc: "Layer number 0 to 31, or its name"}
  - {name: ignore, type: boolean, required: true, desc: "true = no collisions, false = collide"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

int Layer(string k) { var s = (string)args[k]; int n = string.IsNullOrEmpty(s) ? -1 : int.TryParse(s, out var i) ? i : LayerMask.NameToLayer(s); return n >= 0 && n < 32 ? n : throw new ArgumentException(k + ": a layer number from 0 to 31 or the name of a layer, not '" + s + "'"); }
int a = Layer("layerA"), b = Layer("layerB");
if (args["ignore"] == null) return new { success = false, error = "ignore required: true = no collisions, false = collide", ignoredNow = Physics.GetIgnoreLayerCollision(a, b) };
bool before = Physics.GetIgnoreLayerCollision(a, b); Physics.IgnoreLayerCollision(a, b, (bool)args["ignore"]);
var check = AppDomain.CurrentDomain.GetAssemblies().Select(x => x.GetType("UpdateLayers")).FirstOrDefault(t => t != null)?.GetMethod("IsCollisionLayerMatrixSetup", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
bool broken = check != null && !(bool)check.Invoke(null, null);
return new { success = true, layerA = (a + " " + LayerMask.LayerToName(a)).Trim(), layerB = (b + " " + LayerMask.LayerToName(b)).Trim(), ignore = Physics.GetIgnoreLayerCollision(a, b), before, warning = broken ? "the VRChat SDK refuses to build a world with this matrix; its Setup Collision Matrix button puts VRChat's own back" : null };
```
