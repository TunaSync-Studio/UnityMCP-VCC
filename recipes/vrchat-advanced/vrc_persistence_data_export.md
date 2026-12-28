---
name: vrc_persistence_data_export
old_tool: vrc_persistence_data_export
request_type: vrcPersistenceDataExport
description: "Copy the player data that ClientSim has saved in this project to a folder, for example to keep a test state."
category: vrchat-advanced
tags: [vrchat, world, persistence, clientsim, backup]
params:
  - {name: outputPath, type: string, required: true, desc: "New folder for the copy"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string output = (string)args["outputPath"];
if (string.IsNullOrEmpty(output)) return new { success = false, error = "outputPath required" };
string root = Path.Combine(Path.GetDirectoryName(Application.dataPath), "ClientSimStorage");
if (!Directory.Exists(root)) return new { success = false, error = "ClientSim has not saved anything in this project yet" };
if (Directory.Exists(output) || File.Exists(output)) return new { success = false, error = output + " exists already, nothing was copied" };
int copied = 0;
foreach (string file in Directory.GetFiles(root, "*.json", SearchOption.AllDirectories))
{
    string to = Path.Combine(output, file.Substring(root.Length + 1));
    Directory.CreateDirectory(Path.GetDirectoryName(to));
    File.Copy(file, to);
    copied++;
}
return new { success = copied > 0, copied, outputPath = output, note = "Test data of this project only. The data of the uploaded world is on VRChat's servers and cannot be read from Unity." };
```
