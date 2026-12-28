---
name: build_web_g_l_run
old_tool: build_web_g_l_run
request_type: buildWebGLRun
description: "Build the enabled scenes of the build list for the web (WebGL). Not for VRChat. Use run_as_job; the first build takes several minutes."
category: build-target
tags: [build, webgl, browser]
params:
  - {name: outputPath, type: string, required: true, desc: "Folder for the build, outside of Assets"}
kind: recipe
sync: job
requires: []
qa: clean
---
```csharp
string outputPath = (string)args["outputPath"]; if (string.IsNullOrEmpty(outputPath)) return new { success = false, error = "outputPath required: a folder, e.g. Builds/Web" };
if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL)) return new { success = false, error = "this editor has no WebGL module; add it in Unity Hub" };
var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(); if (scenes.Length == 0) return new { success = false, error = "no enabled scene in the build list" };
var report = BuildPipeline.BuildPlayer(scenes, outputPath, BuildTarget.WebGL, BuildOptions.None); var sum = report.summary; bool ok = sum.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
var errors = report.steps.SelectMany(s => s.messages).Where(m => m.type == LogType.Error || m.type == LogType.Exception || m.type == LogType.Assert).Select(m => m.content).Distinct().Take(10).ToArray();
return new { success = ok, error = ok ? null : "the build ended as " + sum.result + (errors.Length > 0 ? ": " + errors[0] : "; see get_logs"), outputPath, scenes, megabytes = Math.Round(sum.totalSize / 1048576.0, 1), seconds = Math.Round(sum.totalTime.TotalSeconds, 1), sum.totalErrors, sum.totalWarnings, errors };
```
