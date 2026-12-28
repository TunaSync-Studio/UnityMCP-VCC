---
name: light_culling_mask_set
old_tool: light_culling_mask_set
request_type: lightCullingMaskSet
description: "Read or set the layers that a light shines on. Realtime light only; baked light ignores the mask."
category: lighting
tags: [light, culling-mask, layer]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active object with a Light; empty = the selected one"}
  - {name: layers, type: array, required: false, desc: "Names of the layers, e.g. Default and Pickup; Everything = all"}
  - {name: cullingMask, type: integer, required: false, desc: "Instead of layers: the bit mask, -1 = all"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
var go = Resolve((string)args["targetName"]);
if (go == null) return new { success = false, error = "targetName required, or select an object" };
var light = go.GetComponent<Light>(); if (light == null) return new { success = false, error = go.name + " has no Light" };
var layers = (args["layers"] as Newtonsoft.Json.Linq.JArray)?.Select(x => (string)x).ToArray(); int? mask = (int?)args["cullingMask"];
if (layers != null) { var unknown = layers.Where(l => l != "Everything" && LayerMask.NameToLayer(l) < 0).ToArray(); if (unknown.Length > 0) return new { success = false, error = "no such layer: " + string.Join(", ", unknown) }; mask = layers.Contains("Everything") ? -1 : LayerMask.GetMask(layers); }
if (mask != null) { Undo.RecordObject(light, "MCP light layers"); light.cullingMask = mask.Value; }
return new { success = true, target = go.name, changed = mask != null, light.cullingMask, layers = light.cullingMask == -1 ? new[] { "Everything" } : Enumerable.Range(0, 32).Where(i => (light.cullingMask & (1 << i)) != 0 && LayerMask.LayerToName(i) != "").Select(LayerMask.LayerToName).ToArray() };
```
