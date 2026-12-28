---
name: canvas_inspect
old_tool: canvas_inspect
request_type: canvasInspect
description: "List the canvases of the open scenes, inactive ones included, and in world projects say why players could not click one: no VRC Ui Shape, the layer UI, no Graphic Raycaster, no Event System."
category: ui-tmp
tags: [unity, canvas, ui]
params: []
kind: recipe
sync: sync
requires: [ugui]
qa: clean
---
```csharp
// requires-using: UnityEngine.UI
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var shape = T("VRC.SDK3.Components.VRCUiShape"); var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
bool events = UnityEngine.Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>(FindObjectsInactive.Include) != null;
var list = canvases.Select(c =>
{
    bool clickable = c.GetComponentInChildren<Selectable>(true) != null, raycaster = c.GetComponent<GraphicRaycaster>() != null; var hints = new List<string>();
    if (clickable && !raycaster) hints.Add("no Graphic Raycaster: its buttons cannot be clicked");
    if (shape != null && clickable && c.isRootCanvas)
    {
        if (c.renderMode != RenderMode.WorldSpace) hints.Add("players see it on their screen, not in the world: Render Mode World Space is meant for worlds");
        else { if (c.GetComponent(shape) == null) hints.Add("no VRC Ui Shape: players cannot click it in VRChat"); if (c.gameObject.layer == 5) hints.Add("on the layer UI: players can click it only while their menu is open; use Default"); }
    }
    return new { path = At(c.transform), active = c.gameObject.activeInHierarchy, renderMode = c.renderMode.ToString(), c.sortingOrder, layer = LayerMask.LayerToName(c.gameObject.layer), scale = c.transform.lossyScale.x, raycaster, uiShape = shape == null ? (bool?)null : c.GetComponent(shape) != null, buttonsAndOthers = c.GetComponentsInChildren<Selectable>(true).Length, hints };
}).OrderBy(c => c.path).ToList();
return new { success = true, count = list.Count, eventSystem = events, warning = !events && list.Any(c => c.buttonsAndOthers > 0) ? "the scene has no Event System, so no canvas reacts to clicks" : null, canvases = list.Take(100).ToArray() };
```
