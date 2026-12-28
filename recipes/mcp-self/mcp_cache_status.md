---
name: mcp_cache_status
old_tool: mcp_cache_status
request_type: mcpCacheStatus
description: "Size of the project's Temp folder. Unity empties it when the editor closes."
category: mcp-self
tags: [mcp, cache, temp, disk]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

var folder = Path.GetFullPath("Temp"); long bytes = 0; int files = 0;
foreach (var f in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)) try { bytes += new FileInfo(f).Length; files++; } catch (IOException) { }
return new { success = true, folder, files, megabytes = bytes / 1048576 };
```
