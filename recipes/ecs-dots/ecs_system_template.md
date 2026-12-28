---
name: ecs_system_template
old_tool: ecs_system_template
request_type: ecsSystemTemplate
description: "Write a Burst compiled system (ISystem) for Unity Entities 1.x. The Entities package must be in the project."
category: ecs-dots
tags: [ecs, dots, entities, system, burst, template, codegen]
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
using Unity.Entities;

public partial struct {name} : ISystem
{{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {{
        float deltaTime = SystemAPI.Time.DeltaTime;
        // foreach (var transform in SystemAPI.Query<RefRW<LocalTransform>>()) ...
    }}
}}
", "Unity.Entities.ISystem");
```
