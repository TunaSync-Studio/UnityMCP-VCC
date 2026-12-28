---
name: build_player_run
old_tool: build_player_run
request_type: buildPlayerRun
description: "Build the app from the enabled scenes of the build list. For Unity projects without VRChat; worlds and avatars are built by the tool vrc_upload. Use run_as_job."
category: build
tags: [unity, build, player, exe, app]
params:
  - {name: outputPath, type: string, required: true, desc: "File to write, e.g. Builds/App/App.exe"}
  - {name: buildTarget, type: string, required: false, desc: "BuildTarget name, e.g. StandaloneWindows64; default: the target the project is set to"}
kind: recipe
sync: job
requires: []
qa: clean
---
```csharp
string outputPath = (string)args["outputPath"], wanted = (string)args["buildTarget"]; if (string.IsNullOrEmpty(outputPath)) return new { success = false, error = "outputPath required, e.g. Builds/App/App.exe" };
var target = EditorUserBuildSettings.activeBuildTarget; if (!string.IsNullOrEmpty(wanted) && (!Enum.TryParse(wanted, true, out target) || !Enum.IsDefined(typeof(BuildTarget), target))) return new { success = false, error = "no build target named '" + wanted + "'" };
if (!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target), target)) return new { success = false, error = "this editor has no module for " + target + "; add it in Unity Hub" };
var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(); if (scenes.Length == 0) return new { success = false, error = "no enabled scene in the build list" };
var report = BuildPipeline.BuildPlayer(scenes, outputPath, target, BuildOptions.None); var sum = report.summary; bool ok = sum.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
var errors = report.steps.SelectMany(s => s.messages).Where(m => m.type == LogType.Error || m.type == LogType.Exception || m.type == LogType.Assert).Select(m => m.content).Distinct().Take(10).ToArray();
return new { success = ok, error = ok ? null : "the build ended as " + sum.result + (errors.Length > 0 ? ": " + errors[0] : "; see get_logs"), outputPath, target = target.ToString(), scenes, megabytes = Math.Round(sum.totalSize / 1048576.0, 1), seconds = Math.Round(sum.totalTime.TotalSeconds, 1), sum.totalErrors, sum.totalWarnings, errors };
```
