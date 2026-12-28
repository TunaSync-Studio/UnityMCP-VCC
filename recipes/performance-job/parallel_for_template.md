---
name: parallel_for_template
old_tool: parallel_for_template
request_type: parallelForTemplate
description: "Write a Burst compiled job that spreads an array over all worker threads (IJobParallelFor)."
category: performance-job
tags: [job, burst, parallel, performance, template, codegen]
params:
  - {name: outputPath, type: string, required: true, desc: "New .cs file in the project, like Assets/Scripts/Name.cs; the struct gets the name of the file"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
object WriteScript(string path, Func<string, string> code, string needs = null, bool editorOnly = false)
{
    if (string.IsNullOrEmpty(path) || !path.EndsWith(".cs") || !System.Text.RegularExpressions.Regex.IsMatch(path.Replace('\\', '/'), "^(Assets|Packages)/")) return new { success = false, error = "outputPath required: a new .cs file in Assets/ or in a package under Packages/" };
    string name = Path.GetFileNameWithoutExtension(path);
    if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^[A-Za-z_]\w*$")) return new { success = false, error = "the file name must be a valid class name: " + name };
    if (File.Exists(path)) return new { success = false, error = path + " exists already, nothing was written" };
    if (needs != null && !AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType(needs) != null)) return new { success = false, error = needs + " is not in this project, the script would not compile. Install its package first" };
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
    File.WriteAllText(path, code(name), Encoding.UTF8);
    AssetDatabase.Refresh();
    string p = path.Replace('\\', '/');
    bool breaksBuilds = editorOnly && p.StartsWith("Assets/") && !p.Contains("/Editor/");
    return new { success = true, outputPath = path, className = name, warning = breaksBuilds ? "not inside an Editor folder: builds and uploads fail as long as the file is there" : null };
}

return WriteScript((string)args["outputPath"], name => $@"using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

// var data = new NativeArray<float>(1000, Allocator.TempJob);
// new {name} {{ data = data }}.Schedule(data.Length, 64).Complete();
// data.Dispose();
[BurstCompile]
public struct {name} : IJobParallelFor
{{
    public NativeArray<float> data;

    public void Execute(int index)
    {{
        data[index] *= 2f;
    }}
}}
", "Unity.Burst.BurstCompileAttribute");
```
