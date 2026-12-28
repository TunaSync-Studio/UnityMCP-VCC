---
name: vrchat_user_data_inspect
old_tool: vrchat_user_data_inspect
request_type: vrchatUserDataInspect
description: "Show how much space the VRChat client uses in its data folder on this Windows PC, folder by folder: cache, avatar data, logs. Reads sizes only."
category: vrchat-sub-eco
tags: [vrchat, client, cache, disk]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "VRChat", "VRChat"); const string shown = "%USERPROFILE%/AppData/LocalLow/VRChat/VRChat"; if (!Directory.Exists(root)) return new { success = true, exists = false, path = shown };
var clock = System.Diagnostics.Stopwatch.StartNew(); double Megabytes(long b) => Math.Round(b / 1048576.0, 1);
var folders = Directory.GetDirectories(root).Select(d =>
{
    long bytes = 0; int files = 0; bool complete = true;
    try { foreach (var f in new DirectoryInfo(d).EnumerateFiles("*", SearchOption.AllDirectories)) { if (clock.ElapsedMilliseconds > 10000) { complete = false; break; } bytes += f.Length; files++; } } catch (Exception) { complete = false; } // the client may be writing
    return new { folder = Path.GetFileName(d), megabytes = Megabytes(bytes), files, complete };
}).OrderByDescending(f => f.megabytes).ToArray();
return new { success = true, exists = true, path = shown, totalMegabytes = Math.Round(folders.Sum(f => f.megabytes), 1), folders, logs = Megabytes(new DirectoryInfo(root).GetFiles("output_log*.txt").Sum(f => f.Length)) };
```
