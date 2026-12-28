---
name: crash_handler_settings
old_tool: crash_handler_settings
request_type: crashHandlerSettings
description: "Read whether builds write a log file, run in the background and send crash reports to Unity."
category: settings
tags: [build, crash, log, player-settings]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
return new { success = true, writesLogFile = PlayerSettings.usePlayerLog, PlayerSettings.runInBackground, crashReporting = UnityEditor.CrashReporting.CrashReportingSettings.enabled };
```
