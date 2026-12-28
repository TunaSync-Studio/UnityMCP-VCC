---
name: coverage_report
old_tool: coverage_report
request_type: coverageReport
description: "Read whether Unity's Code Coverage package is in the project, and its version."
category: testing
tags: [testing, coverage]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.testtools.codecoverage");
return new { success = true, installed = package != null, version = package != null ? package.version : null, use = package != null ? "Window > Analysis > Code Coverage: Enable Code Coverage, then run the tests" : null };
```
