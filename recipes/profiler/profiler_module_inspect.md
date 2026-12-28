---
name: profiler_module_inspect
old_tool: profiler_module_inspect
request_type: profilerModuleInspect
description: "List the Profiler counters that a script can read, and read one (ProfilerRecorder)."
category: profiler
tags: [profiler, counter, draw-calls, performance, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
var all = new List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>();
Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(all);
return all.Select(Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription)
    .Where(d => d.UnitType != Unity.Profiling.LowLevel.ProfilerMarkerDataUnit.TimeNanoseconds)
    .Select(d => d.Category.Name + " / " + d.Name).OrderBy(n => n).ToArray();
A value: var r = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
some frames later r.LastValue, then r.Dispose().
```
