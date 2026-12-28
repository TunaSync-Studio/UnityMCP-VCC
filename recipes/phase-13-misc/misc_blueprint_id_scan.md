---
name: misc_blueprint_id_scan
old_tool: misc_blueprint_id_scan
request_type: miscBlueprintIdScan
description: "List the blueprint IDs (avtr_..., wrld_...) in the open scenes, inactive objects included."
category: phase-13-misc
tags: [vrchat, blueprint-id, pipeline-manager, scan]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try
{
    var pmType = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => { try { return a.GetTypes(); } catch { return new Type[0]; } }).FirstOrDefault(x => x.Name == "PipelineManager");
    if (pmType == null) { return new { success = false, error = "PipelineManager type not found" };  }
    var managers = UnityEngine.Object.FindObjectsByType(pmType, FindObjectsInactive.Include, FindObjectsSortMode.None);
    var results = new List<Dictionary<string, object>>();
    foreach (var m in managers)
    {
        var idField = pmType.GetField("blueprintId");
        var id = idField?.GetValue(m)?.ToString();
        var c = m as Component;
        results.Add(new Dictionary<string, object> { ["gameObject"] = c?.gameObject.name, ["blueprintId"] = id });
    }
    return new { success = true, count = results.Count, results };
}
catch (Exception e) { return new { success = false, error = e.Message }; }
```
