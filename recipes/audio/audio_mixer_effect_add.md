---
name: audio_mixer_effect_add
old_tool: audio_mixer_effect_add
request_type: audioMixerEffectAdd
description: "Adding an effect to an Audio Mixer group: by hand, Unity has no public call for it."
category: audio
tags: [audio, mixer, effect, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
Window > Audio > Audio Mixer, select the group, then Add Effect in the Inspector.
Scripts can change parameters that were exposed by hand: mixer.SetFloat("<exposed name>", value).
```
