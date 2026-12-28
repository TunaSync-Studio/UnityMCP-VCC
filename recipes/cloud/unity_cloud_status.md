---
name: unity_cloud_status
old_tool: unity_cloud_status
request_type: unityCloudStatus
description: "Show which Unity Cloud project and organization this project is linked to; empty when it is not linked."
category: cloud
tags: [unity, cloud, services]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
return new { success = true, linked = !string.IsNullOrEmpty(CloudProjectSettings.projectId), CloudProjectSettings.projectName, CloudProjectSettings.projectId, CloudProjectSettings.organizationId };
```
