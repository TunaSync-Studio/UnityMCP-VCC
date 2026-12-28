---
name: build_android_settings_apk
old_tool: build_android_settings_apk
request_type: buildAndroidSettingsApk
description: "Read whether this editor can build for Android, and the Android package name of the project."
category: build-target
tags: [build, android, apk]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
return new { success = true, androidSupported = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android), applicationId = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android), active = EditorUserBuildSettings.activeBuildTarget.ToString() };
```
