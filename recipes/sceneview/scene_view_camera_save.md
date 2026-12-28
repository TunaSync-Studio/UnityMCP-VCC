---
name: scene_view_camera_save
old_tool: scene_view_camera_save
request_type: sceneViewCameraSave
description: "Remember where the Scene view looks from, or go back to a remembered view. The views are kept until the editor is closed."
category: sceneview
tags: [unity, scene-view, camera, bookmark]
params:
  - {name: action, type: string, required: false, desc: "enum: save|restore - default save"}
  - {name: slot, type: string, required: false, desc: "Name of the view, default 1"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string action = (string)args["action"] ?? "save", slot = (string)args["slot"] ?? "1"; if (action != "save" && action != "restore") return new { success = false, error = "action: save or restore" };
var view = SceneView.lastActiveSceneView; if (view == null) return new { success = false, error = "no Scene view is open" }; string key = "MCP scene view " + slot;
if (action == "save")
{
    Vector3 p = view.pivot; Quaternion r = view.rotation; SessionState.SetString(key, new JObject { ["pivot"] = new JArray(p.x, p.y, p.z), ["rotation"] = new JArray(r.x, r.y, r.z, r.w), ["size"] = view.size, ["orthographic"] = view.orthographic, ["in2D"] = view.in2DMode }.ToString());
    return new { success = true, action, slot, pivot = p.ToString(), view.size };
}
string saved = SessionState.GetString(key, ""); if (saved == "") return new { success = false, error = "no view was saved as '" + slot + "' since the editor started" };
var s = JObject.Parse(saved); float[] F(string n) => s[n].Select(x => (float)x).ToArray(); var pivot = F("pivot"); var turn = F("rotation");
view.in2DMode = (bool)s["in2D"]; view.LookAt(new Vector3(pivot[0], pivot[1], pivot[2]), new Quaternion(turn[0], turn[1], turn[2], turn[3]), (float)s["size"], (bool)s["orthographic"], true); view.Repaint();
return new { success = true, action, slot, pivot = view.pivot.ToString(), view.size };
```
