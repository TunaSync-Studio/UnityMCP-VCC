---
name: audio_mixer_snapshot
old_tool: audio_mixer_snapshot
request_type: audioMixerSnapshot
description: "List the snapshots of every AudioMixer in the project."
category: audio
tags: [audio, mixer, snapshot]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEngine.Audio

var mixers = AssetDatabase.FindAssets("t:AudioMixer").Select(AssetDatabase.GUIDToAssetPath).Distinct().Select(p => new { path = p, snapshots = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AudioMixerSnapshot>().Select(s => s.name).ToArray() }).ToArray();
return new { success = true, mixerCount = mixers.Length, snapshotCount = mixers.Sum(m => m.snapshots.Length), mixers };
```
