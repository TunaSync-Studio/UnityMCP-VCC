---
name: quality_settings_set
old_tool: quality_settings_set
request_type: qualitySettingsSet
description: "Read the quality settings, or switch the editor to another quality level. The VRChat SDK switches back to its own level at the next script reload."
category: settings
tags: [unity, quality]
params:
  - {name: action, type: string, required: false, desc: "enum: report|set - default report"}
  - {name: qualityLevel, type: any, required: false, desc: "For set: number of the level from 0, or its name"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string action = (string)args["action"] ?? "report", wanted = (string)args["qualityLevel"]; var names = QualitySettings.names; int before = QualitySettings.GetQualityLevel();
if (action != "report" && action != "set") return new { success = false, error = "action: report or set" };
if (action == "set")
{
    int level = int.TryParse(wanted, out var n) ? n : Array.FindIndex(names, x => string.Equals(x, wanted, StringComparison.OrdinalIgnoreCase));
    if (level < 0 || level >= names.Length) return new { success = false, error = "qualityLevel: 0 to " + (names.Length - 1) + ", or one of " + string.Join(", ", names) };
    QualitySettings.SetQualityLevel(level, true);
}
return new { success = true, level = QualitySettings.GetQualityLevel(), name = names[QualitySettings.GetQualityLevel()], before, allLevels = names, QualitySettings.pixelLightCount, QualitySettings.vSyncCount, QualitySettings.antiAliasing, shadows = QualitySettings.shadows.ToString(), QualitySettings.shadowDistance };
```
