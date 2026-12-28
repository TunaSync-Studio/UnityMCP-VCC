---
name: vpm_repository_audit
old_tool: vpm_repository_audit
request_type: vpmRepositoryAudit
description: "List the package repositories that the Creator Companion (VCC) knows on this PC, from its settings.json. The tool vpm_manage {action: repos} asks vrc-get instead."
category: vrchat-sub-eco
tags: [vcc, vpm, package, repository]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VRChatCreatorCompanion", "settings.json");
if (!File.Exists(file)) return new { success = false, error = "no settings of the Creator Companion on this PC: " + file };
var settings = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(file)); var repos = (settings["userRepos"] as Newtonsoft.Json.Linq.JArray ?? new Newtonsoft.Json.Linq.JArray()).Select(x => new { name = (string)x["name"], id = (string)x["id"], url = ((string)x["url"])?.Split('?')[0], cached = File.Exists((string)x["localPath"] ?? "") }).ToArray();
return new { success = true, file, count = repos.Length, userRepositories = repos, sameTwice = repos.Where(x => !string.IsNullOrEmpty(x.url)).GroupBy(x => x.url).Where(g => g.Count() > 1).Select(g => g.Key).ToArray(), projects = (settings["userProjects"] as Newtonsoft.Json.Linq.JArray)?.Count };
```
