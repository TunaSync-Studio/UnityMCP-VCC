---
name: vrc_world_door_sync
old_tool: vrc_world_door_sync
request_type: vrcWorldDoorSync
description: "Write an UdonSharp script for a synced door, with its program asset: Interact toggles the Animator bool IsOpen for everyone, also for late joiners."
category: phase-13-vrcworld
tags: [vrchat, world, udonsharp, door, sync, template]
params:
  - {name: outputPath, type: string, required: true, desc: "New .cs file, like Assets/Scripts/Name.cs; the class gets the name of the file. The program asset is created next to it"}
kind: recipe
sync: sync
requires: [vrcsdk]
qa: clean
---
```csharp
object WriteUdonSharp(string path, Func<string, string> code, string needs = null)
{
    var programType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("UdonSharp.UdonSharpProgramAsset")).FirstOrDefault(x => x != null);
    if (programType == null) return new { success = false, error = "UdonSharp is not in this project (it comes with the VRChat Worlds SDK)" };
    if (needs != null && !AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType(needs) != null)) return new { success = false, error = needs + " needs a newer VRChat Worlds SDK" };
    if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/") || !path.EndsWith(".cs")) return new { success = false, error = "outputPath required: a new file like Assets/Scripts/Name.cs" };
    string name = Path.GetFileNameWithoutExtension(path);
    if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^[A-Za-z_]\w*$")) return new { success = false, error = "the file name must be a valid class name: " + name };
    string program = Path.ChangeExtension(path, ".asset");
    if (File.Exists(path) || File.Exists(program)) return new { success = false, error = (File.Exists(path) ? path : program) + " exists already, nothing was written" };
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    File.WriteAllText(path, code(name), Encoding.UTF8);
    // The same steps as Create > U# Script
    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
    var asset = ScriptableObject.CreateInstance(programType);
    programType.GetField("sourceCsScript").SetValue(asset, AssetDatabase.LoadAssetAtPath<MonoScript>(path));
    AssetDatabase.CreateAsset(asset, program);
    AssetDatabase.Refresh();
    return new { success = true, outputPath = path, programAsset = program, className = name, next = "Unity compiles now. Then add it with UdonSharpEditor.UdonSharpUndo.AddComponent(gameObject, typeof(" + name + "))" };
}

return WriteUdonSharp((string)args["outputPath"], name => $@"using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class {name} : UdonSharpBehaviour
{{
    // Its controller needs a bool parameter IsOpen.
    public Animator animator;
    [UdonSynced] private bool _isOpen;

    public override void Interact()
    {{
        if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
        _isOpen = !_isOpen;
        RequestSerialization();
        UpdateDoor();
    }}

    public override void OnDeserialization()
    {{
        UpdateDoor();
    }}

    private void UpdateDoor()
    {{
        if (animator != null) animator.SetBool(""IsOpen"", _isOpen);
    }}
}}
");
```
