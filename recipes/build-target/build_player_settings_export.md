---
name: build_player_settings_export
old_tool: build_player_settings_export
request_type: buildPlayerSettingsExport
description: "Read the main player settings of the project: product, company, version, colour space, scripting backend and API level."
category: build-target
tags: [unity, player-settings, build]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var target = UnityEditor.Build.NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup);
return new { success = true, PlayerSettings.productName, PlayerSettings.companyName, version = PlayerSettings.bundleVersion, colorSpace = PlayerSettings.colorSpace.ToString(), buildTarget = target.TargetName, scriptingBackend = PlayerSettings.GetScriptingBackend(target).ToString(), apiLevel = PlayerSettings.GetApiCompatibilityLevel(target).ToString() };
```
