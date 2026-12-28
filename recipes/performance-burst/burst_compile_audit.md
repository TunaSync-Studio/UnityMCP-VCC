---
name: burst_compile_audit
old_tool: burst_compile_audit
request_type: burstCompileAudit
description: "List the jobs in the project's own scripts that Burst does not compile because [BurstCompile] is missing."
category: performance-burst
tags: [unity, burst, jobs, performance]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var own = new HashSet<string>(UnityEditor.Compilation.CompilationPipeline.GetAssemblies().Where(a => a.sourceFiles.Any(f => f.StartsWith("Assets/"))).Select(a => a.name));
var jobs = new[] { "Unity.Jobs.IJob", "Unity.Jobs.IJobFor", "Unity.Jobs.IJobParallelFor", "UnityEngine.Jobs.IJobParallelForTransform", "Unity.Jobs.IJobParallelForBatch", "Unity.Jobs.IJobParallelForDefer", "Unity.Entities.IJobChunk", "Unity.Entities.IJobEntity" }.Select(T).Where(k => k != null).SelectMany(k => TypeCache.GetTypesDerivedFrom(k).Select(t => (t, kind: k.Name))).Where(x => x.t.IsValueType && own.Contains(x.t.Assembly.GetName().Name)).GroupBy(x => x.t).Select(g => g.First()).OrderBy(x => x.t.FullName).ToArray();
bool Burst(Type t) => t.GetCustomAttributes(false).Any(a => a.GetType().FullName == "Unity.Burst.BurstCompileAttribute");
return new { success = true, burstInstalled = T("Unity.Burst.BurstCompiler") != null, jobs = jobs.Length, withoutBurst = jobs.Where(x => !Burst(x.t)).Select(x => new { job = x.t.FullName, x.kind }).ToArray() };
```
