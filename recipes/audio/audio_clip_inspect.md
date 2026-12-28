---
name: audio_clip_inspect
old_tool: audio_clip_inspect
request_type: audioClipInspect
description: "List the audio clips of a folder with length, channels, sample rate and how they are loaded. Up to 200."
category: audio
tags: [unity, audioclip]
params:
  - {name: folder, type: string, required: false, desc: "e.g. Assets/Audio; empty = the whole project"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string folder = ((string)args["folder"])?.TrimEnd('/');
if (!string.IsNullOrEmpty(folder) && !AssetDatabase.IsValidFolder(folder)) return new { success = false, error = "folder: there is no folder '" + folder + "'" };
var paths = AssetDatabase.FindAssets("t:AudioClip", string.IsNullOrEmpty(folder) ? null : new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p).ToList();
var list = paths.Take(200).Select(p => (path: p, clip: AssetDatabase.LoadAssetAtPath<AudioClip>(p))).Where(x => x.clip != null).Select(x => new { x.path, seconds = x.clip.length, x.clip.samples, x.clip.channels, x.clip.frequency, loadType = x.clip.loadType.ToString() }).ToArray();
return new { success = true, total = paths.Count, truncated = paths.Count > 200, list };
```
