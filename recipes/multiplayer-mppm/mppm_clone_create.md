---
name: mppm_clone_create
old_tool: mppm_clone_create
request_type: mppmCloneCreate
description: "Test with several players on one PC: Unity's Multiplayer Play Mode (Unity 6 only) and its list of virtual players, and what VRChat worlds use for that."
category: multiplayer-mppm
tags: [unity, multiplayer, mppm, clientsim, build-and-test, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
Multiplayer Play Mode (package com.unity.multiplayer.playmode) needs Unity 6; it is not for Unity 2022. The editor and up to
three virtual players run side by side. The window of the package lists them, and they are switched on there by hand, before play
mode starts; editor_play_mode_toggle shows how to start it.
VRChat worlds do not need it: the SDK starts several VRChat clients by itself. VRChat SDK > Show Control Panel > Builder:
choose the number of Clients, then Build & Test. In the editor alone, ClientSim adds other players during play mode:
VRChat SDK > ClientSim > Spawn Remote Player.
```
