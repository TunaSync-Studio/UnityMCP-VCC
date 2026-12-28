---
name: misc_udon_script_list
old_tool: misc_udon_script_list
request_type: miscUdonScriptList
description: "List the objects with an UdonBehaviour in the open scenes: count and the first 200 names, inactive objects included."
category: phase-13-misc
tags: [vrchat, world, udon, udonsharp, list]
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
    var udonBehType = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => { try { return a.GetTypes(); } catch { return new Type[0]; } }).FirstOrDefault(x => x.Name == "UdonBehaviour");
    if (udonBehType == null) { return new { success = false, error = "UdonBehaviour type not found" };  }
    var behs = UnityEngine.Object.FindObjectsByType(udonBehType, FindObjectsInactive.Include, FindObjectsSortMode.None);
    var list = behs.Select(b => (b as Component)?.gameObject.name).Where(x => x != null).Take(200).ToList();
    return new { success = true, count = behs.Length, sample = list };
}
catch (Exception e) { return new { success = false, error = e.Message }; }
```
