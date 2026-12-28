---
name: project_size_audit
old_tool: project_size_audit
request_type: projectSizeAudit
description: "Measure the Assets folder: total size, the largest folders and the 20 largest files."
category: audit
tags: [project, size, disk, folder]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

string root = Application.dataPath.Replace('\\', '/'); var files = new List<(string path, long size)>(); int unreadable = 0;
foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)) { try { files.Add((f.Replace('\\', '/').Substring(root.Length + 1), new FileInfo(f).Length)); } catch (IOException) { unreadable++; } catch (UnauthorizedAccessException) { unreadable++; } }
double MB(long b) => Math.Round(b / 1048576.0, 1);
return new { success = true, totalMB = MB(files.Sum(f => f.size)), files = files.Count, unreadable, folders = files.GroupBy(f => f.path.Contains("/") ? f.path.Split('/')[0] : "(files directly in Assets)").Select(g => new { folder = g.Key, megabytes = MB(g.Sum(f => f.size)), files = g.Count() }).OrderByDescending(g => g.megabytes).Take(30).ToArray(), largest = files.OrderByDescending(f => f.size).Take(20).Select(f => new { file = "Assets/" + f.path, megabytes = MB(f.size) }).ToArray() };
```
