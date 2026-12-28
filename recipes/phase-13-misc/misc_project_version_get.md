---
name: misc_project_version_get
old_tool: misc_project_version_get
request_type: miscProjectVersionGet
description: "Read the project's product name, version number and company name."
category: phase-13-misc
tags: [project, version]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { return new { success = true, version = PlayerSettings.bundleVersion, productName = PlayerSettings.productName, companyName = PlayerSettings.companyName }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
