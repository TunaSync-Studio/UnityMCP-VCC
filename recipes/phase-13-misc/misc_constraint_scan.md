---
name: misc_constraint_scan
old_tool: misc_constraint_scan
request_type: miscConstraintScan
description: "Count the VRChat constraint components in the open scenes, inactive objects included."
category: phase-13-misc
tags: [vrchat, constraint, scan]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { int count = 0; foreach (var c in UnityEngine.Object.FindObjectsByType<Component>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (c == null) continue; if (c.GetType().Name.StartsWith("VRC") && c.GetType().Name.Contains("Constraint")) count++; } return new { success = true, vrcConstraintCount = count }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
