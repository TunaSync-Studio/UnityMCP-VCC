---
name: build_build_time_measure
old_tool: build_build_time_measure
request_type: buildBuildTimeMeasure
description: "How to measure how long a player build takes (BuildReport.summary.totalTime)."
category: phase-13-build
tags: [build, report, time, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
var report = BuildPipeline.BuildPlayer(options); report.summary.totalTime is the duration,
report.summary.result says whether the build worked. VRChat uploads build through the SDK instead.
```
