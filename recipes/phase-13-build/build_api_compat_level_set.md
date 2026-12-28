---
name: build_api_compat_level_set
old_tool: build_api_compat_level_set
request_type: buildApiCompatLevelSet
description: "Read or set the API compatibility level of desktop builds. The VRChat SDK needs NET_Unity_4_8 and sets it again at every script reload."
category: phase-13-build
tags: [build, player-settings, api, dotnet]
params:
  - {name: level, type: string, required: false, desc: "NET_Standard or NET_Unity_4_8; omit to only read it"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var target = UnityEditor.Build.NamedBuildTarget.Standalone; string level = (string)args["level"], before = PlayerSettings.GetApiCompatibilityLevel(target).ToString();
if (!string.IsNullOrEmpty(level))
{
    if (!Enum.TryParse<ApiCompatibilityLevel>(level, true, out var value) || !Enum.IsDefined(typeof(ApiCompatibilityLevel), value)) return new { success = false, error = "level: NET_Standard or NET_Unity_4_8" };
    if (value != ApiCompatibilityLevel.NET_Unity_4_8 && AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == "VRCSDKBase")) return new { success = false, error = "the VRChat SDK in this project needs NET_Unity_4_8 and would set it back", now = before };
    PlayerSettings.SetApiCompatibilityLevel(target, value);
}
return new { success = true, level = PlayerSettings.GetApiCompatibilityLevel(target).ToString(), before };
```
