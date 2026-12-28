---
name: analytics_event_template
old_tool: analytics_event_template
request_type: analyticsEventTemplate
description: "Write a script that sends one custom event with Unity Analytics after the player agreed. The Analytics package (com.unity.services.analytics) must be in the project."
category: ugs
tags: [analytics, event, tracking, ugs, codegen]
params:
  - {name: outputPath, type: string, required: true, desc: "New .cs file in the project, like Assets/Scripts/Name.cs; the class gets the name of the file"}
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

// RecordEvent came with version 5.1; older versions have CustomData.
var service = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Unity.Services.Analytics.IAnalyticsService")).FirstOrDefault(t => t != null);
string send = service == null || service.GetMethod("RecordEvent", new[] { typeof(string) }) != null ? "RecordEvent" : "CustomData";
return WriteScript((string)args["outputPath"], name => $@"using Unity.Services.Analytics;
using Unity.Services.Core;
using UnityEngine;

public class {name} : MonoBehaviour
{{
    // Call this only after the player agreed to the collection of data.
    public async void StartCollecting()
    {{
        await UnityServices.InitializeAsync();
        AnalyticsService.Instance.StartDataCollection();
        AnalyticsService.Instance.{send}(""my_event"");
    }}
}}
", "Unity.Services.Analytics.AnalyticsService");
```
