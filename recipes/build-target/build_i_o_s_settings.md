---
name: build_i_o_s_settings
old_tool: build_i_o_s_settings
request_type: buildIOSSettings
description: "Read whether this editor has the iOS build module, which VRChat uploads for iOS need, whether iOS is the active target, and the iOS settings of the project."
category: build-target
tags: [unity, ios, build-target]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
return new { success = true, moduleInstalled = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS), active = EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS, activeTarget = EditorUserBuildSettings.activeBuildTarget.ToString(), bundleIdentifier = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS), minimumOS = PlayerSettings.iOS.targetOSVersionString };
```
