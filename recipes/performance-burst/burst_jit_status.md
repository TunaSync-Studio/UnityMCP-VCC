---
name: burst_jit_status
old_tool: burst_jit_status
request_type: burstJitStatus
description: "Read whether the Burst package is in the project and whether Burst compiles jobs in the editor."
category: performance-burst
tags: [burst, jobs, performance]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Unity.Burst.BurstCompiler")).FirstOrDefault(t => t != null);
if (type == null) return new { success = true, installed = false };
var options = type.GetField("Options", BindingFlags.Public | BindingFlags.Static)?.GetValue(null); object Read(string n) => options?.GetType().GetProperty(n)?.GetValue(options);
return new { success = true, installed = true, compilationOn = Read("EnableBurstCompilation"), synchronous = Read("EnableBurstCompileSynchronously"), safetyChecks = Read("EnableBurstSafetyChecks") };
```
