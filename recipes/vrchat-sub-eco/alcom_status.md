---
name: alcom_status
old_tool: alcom_status
request_type: alcomStatus
description: "Is ALCOM, the other manager for VRChat projects, installed on this Windows PC, which version, and where are the settings it shares with the Creator Companion? The tool vpm_manage works without it."
category: vrchat-sub-eco
tags: [vrchat, alcom, vcc, vpm]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), shared = Path.Combine(local, "VRChatCreatorCompanion");
var exe = new[] { Path.Combine(local, "ALCOM", "ALCOM.exe"), Path.Combine(programs, "ALCOM", "ALCOM.exe") }.FirstOrDefault(File.Exists);
return new { success = true, installed = exe != null, version = exe != null ? System.Diagnostics.FileVersionInfo.GetVersionInfo(exe).ProductVersion : null, exe, sharedSettings = Directory.Exists(shared) ? shared : null };
```
