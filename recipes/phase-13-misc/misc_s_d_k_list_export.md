---
name: misc_s_d_k_list_export
old_tool: misc_s_d_k_list_export
request_type: miscSDKListExport
description: "List the VRChat tools of the project with their versions: SDK, UdonSharp, NDMF, Modular Avatar, Avatar Optimizer, VRCFury, lilToon and every other VPM package."
category: phase-13-misc
tags: [vrchat, sdk, ndmf, vrcfury, installed, list]
params: []
kind: recipe
sync: sync
requires: [vrcsdk]
qa: clean
---
```csharp
var packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Where(p => !p.name.StartsWith("com.unity.")).OrderBy(p => p.name).Select(p => new { p.name, p.displayName, p.version }).ToArray();
return new { success = true, count = packages.Length, packages };
```
