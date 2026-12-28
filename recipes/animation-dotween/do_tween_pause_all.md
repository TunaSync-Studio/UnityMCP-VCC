---
name: do_tween_pause_all
old_tool: do_tween_pause_all
request_type: doTweenPauseAll
description: "Pause every running DOTween tween in play mode, or let them go on. Needs DOTween in the project and allow_play_mode: true."
category: animation-dotween
tags: [unity, dotween, tween, pause]
params:
  - {name: action, type: string, required: false, desc: "enum: pause|play - default pause"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var type = T("DG.Tweening.DOTween"); if (type == null) return new { success = false, error = "DOTween is not in this project" };
string action = (string)args["action"] ?? "pause"; if (action != "pause" && action != "play") return new { success = false, error = "action: pause or play" };
if (!EditorApplication.isPlaying) return new { success = false, error = "tweens run only in play mode" };
return new { success = true, action, tweens = type.GetMethod(action == "pause" ? "PauseAll" : "PlayAll", Type.EmptyTypes).Invoke(null, null) };
```
