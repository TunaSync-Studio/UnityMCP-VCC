---
name: mcp_metric_export
old_tool: mcp_metric_export
request_type: mcpMetricExport
description: "Show process id, memory and running time of the Unity editor."
category: mcp-self
tags: [unity, editor, process, memory]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: Unity.Profiling, UnityEngine.Profiling
using var process = System.Diagnostics.Process.GetCurrentProcess(); long Megabytes(long bytes) => bytes / 1048576;
using var memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
return new { success = true, processId = process.Id, memoryMegabytes = Megabytes(memory.CurrentValue), ofThatUnityObjects = Megabytes(Profiler.GetTotalAllocatedMemoryLong()), ofThatScripts = Megabytes(Profiler.GetMonoUsedSizeLong()), graphicsMegabytes = Megabytes(Profiler.GetAllocatedMemoryForGraphicsDriver()), minutesRunning = Math.Round((DateTime.Now - process.StartTime).TotalMinutes), processorMinutes = Math.Round(process.TotalProcessorTime.TotalMinutes, 1), unity = Application.unityVersion };
```
