---
name: build_build_options_import
old_tool: build_build_options_import
request_type: buildBuildOptionsImport
description: "How to set the scene list of the Build Settings by script."
category: phase-13-build
tags: [build, settings, scenes, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Scenes/Main.unity", true) };
replaces the whole scene list. VRChat worlds do not use it: the SDK uploads the open scene.
```
