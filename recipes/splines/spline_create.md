---
name: spline_create
old_tool: spline_create
request_type: splineCreate
description: "Create a curve with Unity's Splines package through a list of points. For work in the editor, like placing objects along it: VRChat does not allow the component in worlds or avatars."
category: splines
tags: [unity, splines, curve, path]
params:
  - {name: points, type: array, required: true, desc: "Two or more positions in the scene, like [[0,0,0],[2,0,0],[2,0,2]]"}
  - {name: name, type: string, required: false, desc: "Default Spline"}
  - {name: closed, type: boolean, required: false, desc: "Join the end to the start; default false"}
  - {name: smooth, type: boolean, required: false, desc: "Round curve (default) or straight lines"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = T("UnityEngine.Splines.SplineContainer"); var knot = T("UnityEngine.Splines.BezierKnot"); var mode = T("UnityEngine.Splines.TangentMode"); var float3 = T("Unity.Mathematics.float3");
if (type == null || knot == null || mode == null || float3 == null) return new { success = false, error = "the package Splines (2.0 or newer) is not in this project" };
var list = args["points"] as JArray; if (list == null || list.Count < 2 || list.Any(p => !(p is JArray a) || a.Count != 3)) return new { success = false, error = "points required: two or more positions, like [[0,0,0],[2,0,0],[2,0,2]]" };
var points = list.Select(p => new Vector3((float)p[0], (float)p[1], (float)p[2])).ToArray(); bool closed = (bool?)args["closed"] ?? false, smooth = (bool?)args["smooth"] ?? true;
var go = new GameObject(string.IsNullOrEmpty((string)args["name"]) ? "Spline" : (string)args["name"]); go.transform.position = points[0]; Undo.RegisterCreatedObjectUndo(go, "MCP spline");
var container = Undo.AddComponent(go, type); var spline = type.GetProperty("Spline").GetValue(container); var add = spline.GetType().GetMethod("Add", new[] { knot, mode }); var tangents = Enum.Parse(mode, smooth ? "AutoSmooth" : "Linear");
foreach (var p in points.Select(p => p - points[0])) add.Invoke(spline, new[] { Activator.CreateInstance(knot, Activator.CreateInstance(float3, p.x, p.y, p.z)), tangents });
spline.GetType().GetProperty("Closed").SetValue(spline, closed); EditorUtility.SetDirty(container);
return new { success = true, spline = At(go.transform), points = points.Length, closed, metres = type.GetMethod("CalculateLength", Type.EmptyTypes)?.Invoke(container, null) };
```
