---
name: misc_phys_bone_scan
old_tool: misc_phys_bone_scan
request_type: miscPhysBoneScan
description: "Count the PhysBone components in the open scenes, inactive objects included."
category: phase-13-misc
tags: [vrchat, physbone, scan]
params: []
kind: recipe
sync: sync
requires: [vrcsdk]
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try
{
    var pbType = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => { try { return a.GetTypes(); } catch { return new Type[0]; } }).FirstOrDefault(x => x.Name == "VRCPhysBone");
    if (pbType == null) { return new { success = false, error = "VRCPhysBone type not found" };  }
    var pbs = UnityEngine.Object.FindObjectsByType(pbType, FindObjectsInactive.Include, FindObjectsSortMode.None);
    return new { success = true, count = pbs.Length };
}
catch (Exception e) { return new { success = false, error = e.Message }; }
```
