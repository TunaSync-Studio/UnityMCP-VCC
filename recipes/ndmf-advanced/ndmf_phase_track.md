---
name: ndmf_phase_track
old_tool: ndmf_phase_track
request_type: ndmfPhaseTrack
description: "List the build phases of the installed NDMF in the order they run: which one a tool like Modular Avatar or Avatar Optimizer works in decides what it sees."
category: ndmf-advanced
tags: [ndmf, phase, order, modular-avatar]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("nadena.dev.ndmf.BuildPhase")).FirstOrDefault(t => t != null);
if (type == null) return new { success = false, error = "NDMF is not in this project" };
var phases = type.GetProperty("BuiltInPhases", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as System.Collections.IEnumerable;
var names = phases != null ? phases.Cast<object>().Select(p => p.ToString()).ToArray() : type.GetProperties(BindingFlags.Public | BindingFlags.Static).Where(p => p.PropertyType == type).Select(p => p.GetValue(null).ToString()).ToArray();
return new { success = true, phases = names };
```
