---
name: sceneview_overlay_inspect
old_tool: sceneview_overlay_inspect
request_type: sceneViewOverlayInspect
description: "Read the state of the Scene view: 2D mode, gizmos, shading mode and camera."
category: sceneview
tags: [unity, sceneview]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var v = SceneView.lastActiveSceneView;
if (v == null) return new { success = false, error = "no Scene view is open" };
return new { success = true, v.in2DMode, v.drawGizmos, shading = v.cameraMode.drawMode.ToString(), v.sceneLighting, v.orthographic, pivot = v.pivot.ToString(), v.size, v.camera.fieldOfView, v.camera.farClipPlane };
```
