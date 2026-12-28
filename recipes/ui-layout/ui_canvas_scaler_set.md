---
name: ui_canvas_scaler_set
old_tool: ui_canvas_scaler_set
request_type: uiCanvasScalerSet
description: "Make a screen canvas scale with the screen size (Canvas Scaler, Scale With Screen Size). Adds the component if it is missing."
category: ui-layout
tags: [unity, ui, canvasscaler]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active canvas or of anything in it; empty = the selected object"}
  - {name: width, type: number, required: false, desc: "Reference width, default 1920"}
  - {name: height, type: number, required: false, desc: "Reference height, default 1080"}
  - {name: match, type: number, required: false, desc: "0 = follow the width, 1 = the height; empty = as it is"}
kind: recipe
sync: sync
requires: [ugui]
qa: clean
---
```csharp
// requires-using: UnityEngine.UI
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
var inside = go.GetComponentInParent<Canvas>(true); var canvas = inside != null ? inside.rootCanvas : null; float width = (float?)args["width"] ?? 1920f, height = (float?)args["height"] ?? 1080f; float? match = (float?)args["match"];
if (canvas == null) return new { success = false, error = go.name + " is not in a Canvas" };
if (canvas.renderMode == RenderMode.WorldSpace) return new { success = false, error = canvas.name + " is a World Space canvas: its size comes from the scale of the object, not from the screen" };
if (width <= 0f || height <= 0f || match < 0f || match > 1f) return new { success = false, error = "width and height above 0, match 0 to 1" };
var scaler = canvas.GetComponent<CanvasScaler>(); bool added = scaler == null; if (added) scaler = Undo.AddComponent<CanvasScaler>(canvas.gameObject);
Undo.RecordObject(scaler, "MCP canvas scaler"); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(width, height); if (match != null) scaler.matchWidthOrHeight = match.Value;
return new { success = true, canvas = canvas.name, added, width, height, match = scaler.matchWidthOrHeight };
```
