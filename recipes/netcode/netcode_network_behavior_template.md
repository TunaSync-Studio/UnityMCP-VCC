---
name: netcode_network_behavior_template
old_tool: netcode_network_behavior_template
request_type: netcodeNetworkBehaviorTemplate
description: "Write a NetworkBehaviour with a synced value and a ServerRpc for Netcode for GameObjects. The package must be in the project; VRChat worlds use Udon instead."
category: netcode
tags: [netcode, multiplayer, network, sync, codegen]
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
    private readonly NetworkVariable<float> _health = new NetworkVariable<float>(100f);

    public override void OnNetworkSpawn()
    {{
        _health.OnValueChanged += OnHealthChanged;
    }}

    public override void OnNetworkDespawn()
    {{
        _health.OnValueChanged -= OnHealthChanged;
    }}

    // Only the owner of the object may call this, and only the server changes the value.
    [ServerRpc]
    public void TakeDamageServerRpc(float amount)
    {{
        _health.Value = Mathf.Max(0f, _health.Value - amount);
    }}

    private void OnHealthChanged(float before, float now)
    {{
        Debug.Log($""Health {{before}} -> {{now}}"");
    }}
}}
", "Unity.Netcode.NetworkBehaviour");
```
