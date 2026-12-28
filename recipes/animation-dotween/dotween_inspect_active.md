---
name: dotween_inspect_active
old_tool: dotween_inspect_active
request_type: doTweenInspectActive
description: "Read the version of DOTween in the project and, in play mode, how many tweens are running. VRChat projects have it for the SDK's own windows; worlds and avatars cannot use it in VRChat."
category: animation-dotween
tags: [unity, dotween]
params: []
kind: recipe
sync: sync
requires: []
qa: review
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var type = T("DG.Tweening.DOTween"); if (type == null) return new { success = false, error = "DOTween is not in this project" };
return new { success = true, version = type.GetField("Version")?.GetValue(null), playMode = EditorApplication.isPlaying, playingTweens = EditorApplication.isPlaying ? type.GetMethod("TotalPlayingTweens")?.Invoke(null, null) : null, inWorlds = T("VRC.SDK3.Components.VRCObjectSync") != null ? "use VRCTween of the VRChat SDK 3.10.4 or newer" : null };
```
