---
name: build_full_build_summary
old_tool: build_full_build_summary
request_type: buildFullBuildSummary
description: "Read product name, version, the active build target with its define symbols and scripting backend, and the enabled scenes."
category: phase-13-build
tags: [build, player-settings, summary]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var target = UnityEditor.Build.NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget));
return new { success = true, PlayerSettings.productName, version = PlayerSettings.bundleVersion, activeTarget = EditorUserBuildSettings.activeBuildTarget.ToString(), enabledScenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(), defines = PlayerSettings.GetScriptingDefineSymbols(target).Split(';'), backend = PlayerSettings.GetScriptingBackend(target).ToString() };
```
