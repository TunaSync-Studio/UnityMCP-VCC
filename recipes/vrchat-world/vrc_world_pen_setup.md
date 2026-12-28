---
name: vrc_world_pen_setup
old_tool: vrc_world_pen_setup
request_type: vrcWorldPenSetup
description: "List the pens for worlds that are in the project: the SDK's Simple Pen System and QvPen."
category: vrchat-world
tags: [vrchat, world, pen, qvpen, drawing]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var prefabs = AssetDatabase.FindAssets("t:Prefab").Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(p => p.EndsWith("/SimplePenSystem.prefab") || System.Text.RegularExpressions.Regex.IsMatch(p, @"/QvPen[^/]*\.prefab$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).OrderBy(p => p).ToArray();
return new { success = true, count = prefabs.Length, prefabs, note = prefabs.Length == 0 ? "neither the VRChat Worlds SDK nor QvPen is in this project" : "Place one with PrefabUtility.InstantiatePrefab." };
```
