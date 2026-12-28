---
name: build_code_stripping_audit
old_tool: build_code_stripping_audit
request_type: buildCodeStrippingAudit
description: "Read the managed code stripping level of desktop builds."
category: phase-13-build
tags: [build, player-settings, stripping]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { return new { success = true, currentLevel = PlayerSettings.GetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Standalone).ToString() }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
