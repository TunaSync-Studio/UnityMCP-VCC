---
name: job_dependency_audit
old_tool: job_dependency_audit
request_type: jobDependencyAudit
description: "List the jobs in the project's own scripts with the native arrays they read and write. When two jobs use the same data and one of them writes it, one has to wait for the other (JobHandle)."
category: performance-job
tags: [unity, jobs, native-array, dependency, performance]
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
bool Has(MemberInfo m, string attribute) => m.GetCustomAttributes(false).Any(a => a.GetType().Name == attribute);
bool Container(Type t) => t.IsValueType && Has(t.IsGenericType ? t.GetGenericTypeDefinition() : t, "NativeContainerAttribute");
string Name(Type t) => t.IsGenericType ? t.Name.Split((char)96)[0] + "<" + string.Join(", ", t.GetGenericArguments().Select(a => a.Name)) + ">" : t.Name;
return new { success = true, jobs = jobs.Select(x => new { job = x.t.FullName, x.kind, data = x.t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Where(f => Container(f.FieldType)).Select(f => f.Name + ": " + Name(f.FieldType) + (Has(f, "ReadOnlyAttribute") ? ", reads" : Has(f, "WriteOnlyAttribute") ? ", writes" : ", reads and writes") + (Has(f, "NativeDisableContainerSafetyRestrictionAttribute") ? " - Unity's safety check is off here, so a missing dependency gives no error" : "")).ToArray() }).ToArray() };
```
