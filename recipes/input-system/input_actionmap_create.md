---
name: input_actionmap_create
old_tool: input_actionmap_create
request_type: inputActionmapCreate
description: "Create an Input Actions file (.inputactions) with one action map. Needs the package com.unity.inputsystem."
category: input-system
tags: [input, inputsystem, actionmap, create]
params:
  - {name: outputPath, type: string, required: true, desc: "New asset, like Assets/Input/Controls.inputactions"}
  - {name: mapName, type: string, required: false, desc: "Default: Player"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type FindType(string fullName) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).FirstOrDefault(x => x != null);
if (FindType("UnityEngine.InputSystem.InputActionAsset") == null) return new { success = false, error = "the Input System is not in this project (package com.unity.inputsystem)" };
string outputPath = (string)args["outputPath"];
if (string.IsNullOrEmpty(outputPath) || !outputPath.EndsWith(".inputactions") || !outputPath.StartsWith("Assets/")) return new { success = false, error = "outputPath required: a new file like Assets/Input/Controls.inputactions" };
if (File.Exists(outputPath)) return new { success = false, error = outputPath + " exists already, nothing was written" };
var map = new JObject { ["name"] = (string)args["mapName"] ?? "Player", ["id"] = Guid.NewGuid().ToString(), ["actions"] = new JArray(), ["bindings"] = new JArray() };
var file = new JObject { ["name"] = Path.GetFileNameWithoutExtension(outputPath), ["maps"] = new JArray(map), ["controlSchemes"] = new JArray() };
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
File.WriteAllText(outputPath, file.ToString());
AssetDatabase.ImportAsset(outputPath);
return new { success = AssetDatabase.LoadMainAssetAtPath(outputPath) != null, outputPath, mapName = (string)map["name"] };
```
