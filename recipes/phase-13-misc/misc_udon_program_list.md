---
name: misc_udon_program_list
old_tool: misc_udon_program_list
request_type: miscUdonProgramList
description: "Count the Udon programs (UdonSharp and Udon Graph) in the project, packages included."
category: phase-13-misc
tags: [asset, count, udon, udonsharp, vrchat, world]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { var guids = AssetDatabase.FindAssets("t:AbstractUdonProgramSource"); return new { success = true, count = guids.Length }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
