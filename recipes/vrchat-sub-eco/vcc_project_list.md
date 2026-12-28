---
name: vcc_project_list
old_tool: vcc_project_list
request_type: vccProjectList
description: "List the Unity projects directly in a folder with their Unity version and whether they use the VRChat avatar or world SDK."
category: vrchat-sub-eco
tags: [vcc, project, list, vrcsdk]
params:
  - {name: projectsRoot, type: string, required: true, desc: "Folder that contains your Unity projects"}
kind: recipe
sync: sync
requires: []
qa: review
---
```csharp

var root = (string)args["projectsRoot"];
if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return new { success = false, error = "projectsRoot required: an existing folder" };
string Version(string d) { var f = Path.Combine(d, "ProjectSettings", "ProjectVersion.txt"); return Directory.Exists(Path.Combine(d, "Assets")) && File.Exists(f) ? File.ReadAllText(f).Split('\n')[0].Split(':').Last().Trim() : null; }
var projects = Directory.GetDirectories(root).Select(d => (d, version: Version(d))).Where(x => x.version != null).Select(x => new { name = Path.GetFileName(x.d), unity = x.version, avatars = Directory.Exists(Path.Combine(x.d, "Packages", "com.vrchat.avatars")), worlds = Directory.Exists(Path.Combine(x.d, "Packages", "com.vrchat.worlds")) }).OrderBy(x => x.name).ToList();
return new { success = true, root, count = projects.Count, truncated = projects.Count > 200, projects = projects.Take(200).ToArray() };
```
