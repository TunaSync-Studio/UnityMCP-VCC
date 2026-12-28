---
name: mesh_normal_offset_fix
old_tool: mesh_normal_offset_fix
request_type: meshNormalOffsetFix
description: "Move every renderer below an object a little along one of its axes, so that surfaces in the same plane stop flickering (photos on a wall). Undo brings them back."
category: scene-repair
tags: [unity, z-fighting, offset, renderer, vrchat-world]
params:
  - {name: rootName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: offset, type: number, required: false, desc: "Meters, default 0.005"}
  - {name: axis, type: string, required: false, desc: "enum: forward|back|up|down|right|left - own axis of each object, default forward"}
  - {name: stagger, type: boolean, required: false, desc: "true = each next object 0.001 m further, for surfaces that overlap each other; default false"}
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
var root = Resolve((string)args["rootName"]); string axis = (string)args["axis"] ?? "forward"; float offset = (float?)args["offset"] ?? 0.005f; bool stagger = (bool?)args["stagger"] ?? false;
if (root == null) return new { success = false, error = "rootName required, or select an object" };
var axes = new Dictionary<string, Vector3> { ["forward"] = Vector3.forward, ["back"] = Vector3.back, ["up"] = Vector3.up, ["down"] = Vector3.down, ["right"] = Vector3.right, ["left"] = Vector3.left };
if (!axes.TryGetValue(axis, out var direction)) return new { success = false, error = "axis: " + string.Join(", ", axes.Keys) };
// All new positions first: a renderer below another one would otherwise move with its parent and then once more
var moves = root.GetComponentsInChildren<Renderer>(true).Select(x => x.transform).Distinct().Select((t, i) => (t, to: t.position + t.rotation * direction * (offset + (stagger ? i * 0.001f : 0f)))).ToList();
foreach (var (t, to) in moves) { Undo.RecordObject(t, "MCP Z-fight offset"); t.position = to; } // parents come before their children
return new { success = moves.Count > 0, error = moves.Count > 0 ? null : "no renderers below " + root.name, root = root.name, moved = moves.Count, offset, axis, stagger };
```
