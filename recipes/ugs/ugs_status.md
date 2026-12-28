---
name: ugs_status
old_tool: ugs_status
request_type: ugsStatus
description: "List the packages of Unity Gaming Services in the project with their versions, and say whether the project is linked to Unity Cloud, which they need."
category: ugs
tags: [unity, ugs, services, cloud]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Where(p => p.name.StartsWith("com.unity.services.") || p.name == "com.unity.purchasing" || p.name == "com.unity.remote-config").OrderBy(p => p.name).Select(p => new { p.name, p.version }).ToArray();
return new { success = true, packages, linked = !string.IsNullOrEmpty(CloudProjectSettings.projectId), project = CloudProjectSettings.projectName };
```
