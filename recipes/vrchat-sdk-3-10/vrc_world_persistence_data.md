---
name: vrc_world_persistence_data
old_tool: vrc_world_persistence_data
request_type: vrcWorldPersistenceData
description: "Show what ClientSim has saved for the open world scene in play mode (PlayerData and PlayerObject test data)."
category: vrchat-sdk-3-10
tags: [vrchat, world, persistence, clientsim, playerdata, test]
params:
  - {name: allScenes, type: bool, required: false, desc: "Also the data of the other scenes. Default false"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string root = Path.Combine(Path.GetDirectoryName(Application.dataPath), "ClientSimStorage");
string scene = SceneManager.GetActiveScene().name;
bool all = (bool?)args["allScenes"] ?? false;
var files = new[] { "PlayerData", "PlayerObjects" }.Select(d => Path.Combine(root, d)).Where(Directory.Exists)
    .SelectMany(d => Directory.GetFiles(d, all ? "*.json" : "*_" + scene + ".json"))
    .Select(f => { string text = File.ReadAllText(f); return new { path = f.Substring(root.Length + 1).Replace('\\', '/'), bytes = new FileInfo(f).Length, text = text.Length > 4000 ? text.Substring(0, 4000) + " ..." : text }; }).ToList();
return new { success = true, scene, files, note = "Test data of this project only. The data of the uploaded world is on VRChat's servers and cannot be read from Unity.", limits = "VRChat keeps up to 100 KB of PlayerData and 100 KB of PlayerObject data (compressed) for each player of a world" };
```
