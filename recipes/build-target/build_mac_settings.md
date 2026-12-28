---
name: build_mac_settings
old_tool: build_mac_settings
request_type: buildMacSettings
description: "Read whether this editor has the macOS build module, whether macOS is the active target, and the version numbers a Mac app would get."
category: build-target
tags: [unity, macos, build-target]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
return new { success = true, moduleInstalled = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX), active = EditorUserBuildSettings.activeBuildTarget == BuildTarget.StandaloneOSX, activeTarget = EditorUserBuildSettings.activeBuildTarget.ToString(), version = PlayerSettings.bundleVersion, buildNumber = PlayerSettings.macOS.buildNumber };
```
