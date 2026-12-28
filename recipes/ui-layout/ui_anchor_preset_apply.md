---
name: ui_anchor_preset_apply
old_tool: ui_anchor_preset_apply
request_type: uiAnchorPresetApply
description: "Anchor a UI element like the preset grid of the Inspector and move it there: stretch fills the parent, the others keep the size of the element."
category: ui-layout
tags: [unity, ui, anchor]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: preset, type: string, required: true, desc: "enum: stretch|center|top|bottom|left|right|topleft|topright|bottomleft|bottomright"}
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
string preset = ((string)args["preset"])?.Replace("-", "").Replace("_", "").ToLowerInvariant(); var rt = go.transform as RectTransform;
if (rt == null) return new { success = false, error = go.name + " is not a UI element (no RectTransform)" };
var known = new[] { "stretch", "center", "top", "bottom", "left", "right", "topleft", "topright", "bottomleft", "bottomright" };
if (!known.Contains(preset)) return new { success = false, error = "preset: " + string.Join(", ", known) };
var size = rt.rect.size; Undo.RecordObject(rt, "MCP anchor preset");
if (preset == "stretch") { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero; }
else
{
    var at = new Vector2(preset.EndsWith("left") ? 0f : preset.EndsWith("right") ? 1f : 0.5f, preset.StartsWith("bottom") ? 0f : preset.StartsWith("top") ? 1f : 0.5f);
    rt.anchorMin = rt.anchorMax = rt.pivot = at; rt.sizeDelta = size; rt.anchoredPosition = Vector2.zero;
}
return new { success = true, target = go.name, preset, size = rt.rect.size.ToString() };
```
