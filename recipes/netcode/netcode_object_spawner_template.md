---
name: netcode_object_spawner_template
old_tool: netcode_object_spawner_template
request_type: netcodeObjectSpawnerTemplate
description: "Write a script with which the server spawns a prefab for everyone (Netcode for GameObjects). The package must be in the project."
category: netcode
tags: [netcode, multiplayer, network, spawn, codegen]
params:
  - {name: outputPath, type: string, required: true, desc: "New .cs file in the project, like Assets/Scripts/Name.cs; the class gets the name of the file"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
object WriteScript(string path, Func<string, string> code, string needs = null, bool editorOnly = false)
{
    if (string.IsNullOrEmpty(path) || !path.EndsWith(".cs") || !System.Text.RegularExpressions.Regex.IsMatch(path.Replace('\\', '/'), "^(Assets|Packages)/")) return new { success = false, error = "outputPath required: a new .cs file in Assets/ or in a package under Packages/" };
    string name = Path.GetFileNameWithoutExtension(path);
    if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^[A-Za-z_]\w*$")) return new { success = false, error = "the file name must be a valid class name: " + name };
    if (File.Exists(path)) return new { success = false, error = path + " exists already, nothing was written" };
    if (needs != null && !AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType(needs) != null)) return new { success = false, error = needs + " is not in this project, the script would not compile. Install its package first" };
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
    File.WriteAllText(path, code(name), Encoding.UTF8);
    AssetDatabase.Refresh();
    string p = path.Replace('\\', '/');
    bool breaksBuilds = editorOnly && p.StartsWith("Assets/") && !p.Contains("/Editor/");
    return new { success = true, outputPath = path, className = name, warning = breaksBuilds ? "not inside an Editor folder: builds and uploads fail as long as the file is there" : null };
}

return WriteScript((string)args["outputPath"], name => $@"using Unity.Netcode;
using UnityEngine;

public class {name} : NetworkBehaviour
{{
    // Needs a NetworkObject and must be in the prefab list of the NetworkManager.
    public GameObject prefab;

    public override void OnNetworkSpawn()
    {{
        if (!IsServer) return;
        GameObject instance = Instantiate(prefab, transform.position, transform.rotation);
        instance.GetComponent<NetworkObject>().Spawn();
    }}
}}
", "Unity.Netcode.NetworkBehaviour");
```
