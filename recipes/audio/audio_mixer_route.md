---
name: audio_mixer_route
old_tool: audio_mixer_route
request_type: audioMixerRoute
description: "Count the AudioSources of the open scenes, inactive ones included, and list those that do not go through an AudioMixer."
category: audio
tags: [audio, mixer, output, audit]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string At(Component c) { var t = c.transform; var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var sources = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
var direct = sources.Where(s => s.outputAudioMixerGroup == null).ToList();
return new { success = true, totalSources = sources.Length, routedToMixer = sources.Length - direct.Count, notRouted = direct.Select(At).OrderBy(p => p).Take(100).ToArray() };
```
