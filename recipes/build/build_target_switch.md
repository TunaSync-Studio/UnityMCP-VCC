---
name: build_target_switch
old_tool: build_target_switch
request_type: buildTargetSwitch
description: "Switch the project to another build target, for example Android for Quest. Every texture may be imported again, which can take long; scripts reload afterwards, so wait with unity_health_check {wait: compile_idle}."
category: build
tags: [unity, build, target]
params:
  - {name: buildTarget, type: string, required: true, desc: "StandaloneWindows64, Android or iOS"}
kind: recipe
sync: job
requires: []
qa: clean
---
```csharp
if (!Enum.TryParse<BuildTarget>((string)args["buildTarget"], true, out var target) || !Enum.IsDefined(typeof(BuildTarget), target)) return new { success = false, error = "buildTarget required: StandaloneWindows64, Android or iOS" };
var group = BuildPipeline.GetBuildTargetGroup(target); var before = EditorUserBuildSettings.activeBuildTarget;
if (before == target) return new { success = true, active = target.ToString(), changed = false };
if (!BuildPipeline.IsBuildTargetSupported(group, target)) return new { success = false, error = "this editor has no module for " + target + "; add it in Unity Hub", active = before.ToString() };
bool ok = EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);
return new { success = ok, error = ok ? null : "Unity did not switch", active = EditorUserBuildSettings.activeBuildTarget.ToString(), before = before.ToString(), changed = ok };
```
