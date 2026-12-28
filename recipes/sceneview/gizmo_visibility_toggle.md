---
name: gizmo_visibility_toggle
old_tool: gizmo_visibility_toggle
request_type: gizmoVisibilityToggle
description: "Turn the gizmos of the Scene view on or off."
category: sceneview
tags: [unity, gizmo, sceneview]
params:
  - {name: show, type: boolean, required: false, desc: "true or false; empty = the other way round than now"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var v = SceneView.lastActiveSceneView;
if (v == null) return new { success = false, error = "no Scene view is open" };
bool before = v.drawGizmos; v.drawGizmos = (bool?)args["show"] ?? !before; v.Repaint();
return new { success = true, v.drawGizmos, before };
```
