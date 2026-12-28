---
name: vrc_osc_config_setup
old_tool: vrc_osc_config_setup
request_type: vrcOSCConfigSetup
description: "Find the OSC files that VRChat writes for each avatar you have worn, count them and list the newest ones. Delete the file of an avatar after you changed its parameters, and VRChat writes a new one."
category: vrchat-osc
tags: [vrchat, osc]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

var folder = Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "..", "LocalLow", "VRChat", "VRChat", "OSC"));
if (!Directory.Exists(folder)) return new { success = true, exists = false, folder, note = "VRChat makes it when OSC is on and you wear an avatar." };
var files = Directory.GetFiles(folder, "avtr_*.json", SearchOption.AllDirectories).Select(f => new FileInfo(f)).OrderByDescending(f => f.LastWriteTime).ToList();
string Name(FileInfo f) { try { return (string)Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(f.FullName))["name"]; } catch { return null; } }
return new { success = true, exists = true, folder, avatarFiles = files.Count, newest = files.Take(10).Select(f => new { avatar = Name(f), file = f.Name, written = f.LastWriteTime.ToString("yyyy-MM-dd HH:mm") }).ToArray() };
```
