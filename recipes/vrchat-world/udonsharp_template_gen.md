---
name: udonsharp_template_gen
old_tool: udonsharp_template_gen
request_type: udonSharpTemplateGen
description: "Write an UdonSharp script from a template, with its program asset: a switch that shows and hides objects or lights for everyone, a teleport, a pickup that goes back to its place, take ownership, save data per player, an event for everyone, or a smooth movement (VRCTween)."
category: vrchat-world
tags: [vrchat, world, udonsharp, template, codegen, switch, toggle, light, teleport, warp, door, respawn, pickup, persistence, network-event, vrctween, tween]
params:
  - {name: outputPath, type: string, required: true, desc: "New .cs file, like Assets/Scripts/Name.cs; the class gets the name of the file. The program asset is created next to it"}
  - {name: templateType, type: string, required: false, desc: "enum: switch (shows and hides objects for everyone, also for players who join later)|teleport (takes the player who clicks it to a target)|respawn (a pickup goes back to its place some seconds after it was let go)|objectsync (take ownership on use and pickup, default)|persistence (a number that is saved per player)|broadcast (event with a parameter for everyone in the instance)|tween (smooth movement with VRCTween, SDK 3.10.4 or newer)"}
kind: recipe
sync: sync
requires: [vrcsdk]
qa: clean
---
```csharp
object WriteUdonSharp(string path, Func<string, string> code, string needs = null, string then = "")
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
    return new { success = true, outputPath = path, programAsset = program, className = name, next = "Unity compiles now. Then add it with UdonSharpEditor.UdonSharpUndo.AddComponent(gameObject, typeof(" + name + "))" + then };
}

string outputPath = (string)args["outputPath"];
const string click = "; the object needs a collider to be clicked";
switch ((string)args["templateType"] ?? "objectsync")
{
    case "switch":
        return WriteUdonSharp(outputPath, name => $@"using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

// One switch for several objects. Everyone sees the same, also players who join later.
[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class {name} : UdonSharpBehaviour
{{
    [Tooltip(""There while it is on, for example the lights"")]
    public GameObject[] whileOn;
    [Tooltip(""There while it is off"")]
    public GameObject[] whileOff;
    [Tooltip(""How it starts"")]
    [UdonSynced] public bool isOn = true;

    private void Start()
    {{
        Show();
    }}

    public override void Interact()
    {{
        // Only the owner can send a synced variable.
        if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
        isOn = !isOn;
        RequestSerialization();
        Show();
    }}

    public override void OnDeserialization()
    {{
        Show();
    }}

    private void Show()
    {{
        if (whileOn != null) foreach (GameObject target in whileOn) if (target != null) target.SetActive(isOn);
        if (whileOff != null) foreach (GameObject target in whileOff) if (target != null) target.SetActive(!isOn);
    }}
}}
", null, ", and give it its objects in whileOn" + click);
    case "teleport":
        return WriteUdonSharp(outputPath, name => $@"using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

// Takes the player who clicks it to the target, looking along the blue arrow of the target.
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class {name} : UdonSharpBehaviour
{{
    public Transform target;
    [Tooltip(""No click: walking into the collider is enough. It must be a trigger then"")]
    public bool walkIn;

    private void Start()
    {{
        DisableInteractive = walkIn;
    }}

    public override void Interact()
    {{
        Go(Networking.LocalPlayer);
    }}

    public override void OnPlayerTriggerEnter(VRCPlayerApi player)
    {{
        if (walkIn && player.isLocal) Go(player);
    }}

    private void Go(VRCPlayerApi player)
    {{
        if (target != null) player.TeleportTo(target.position, target.rotation);
    }}
}}
", null, ", and give it an empty object on the floor as target" + click);
    case "respawn":
        return WriteUdonSharp(outputPath, name => $@"using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDKBase;

// Next to a VRCPickup with a VRCObjectSync: some seconds after it was let go, the object goes back to where it started.
[UdonBehaviourSyncMode(BehaviourSyncMode.NoVariableSync)]
public class {name} : UdonSharpBehaviour
{{
    public float seconds = 10f;
    private VRCPickup _pickup;
    private VRCObjectSync _sync;
    private int _waiting;

    private void Start()
    {{
        _pickup = GetComponent<VRCPickup>();
        _sync = GetComponent<VRCObjectSync>();
    }}

    // Runs only for the player who had it.
    public override void OnDrop()
    {{
        _waiting++;
        SendCustomEventDelayedSeconds(nameof(GoBack), seconds);
    }}

    public void GoBack()
    {{
        _waiting--;
        // Somebody has it again, or let it go later than this.
        if (_waiting > 0 || _pickup.IsHeld || !Networking.IsOwner(gameObject)) return;
        _sync.Respawn();
    }}
}}
", null, " to the object with the pickup; vrc_world_pickup_setup and vrc_object_sync_setup add the rest");
    case "objectsync":
        return WriteUdonSharp(outputPath, name => $@"using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

// Next to a VRCObjectSync: the player who uses or picks up the object owns it from then on.
public class {name} : UdonSharpBehaviour
{{
    public override void Interact()
    {{
        TakeOwnership();
    }}

    public override void OnPickup()
    {{
        TakeOwnership();
    }}

    public void TakeOwnership()
    {{
        if (!Networking.IsOwner(gameObject)) Networking.SetOwner(Networking.LocalPlayer, gameObject);
    }}
}}
");
    case "persistence":
        return WriteUdonSharp(outputPath, name => $@"using UdonSharp;
using UnityEngine;
using VRC.SDK3.Persistence;
using VRC.SDKBase;

// Saves a number for each player of this world (PlayerData).
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class {name} : UdonSharpBehaviour
{{
    // Shared by all scripts of the world: keep the prefix unique.
    private const string ScoreKey = ""{name}-Score"";
    private bool _loaded;
    private int _score;

    // Saved data can be read and written from here on, not before.
    public override void OnPlayerRestored(VRCPlayerApi player)
    {{
        if (!player.isLocal) return;
        if (PlayerData.TryGetInt(player, ScoreKey, out int score)) _score = score;
        _loaded = true;
        ScoreChanged();
    }}

    public override void Interact()
    {{
        AddPoint();
    }}

    public void AddPoint()
    {{
        if (!_loaded) return;
        _score++;
        PlayerData.SetInt(ScoreKey, _score);
        ScoreChanged();
    }}

    private void ScoreChanged()
    {{
        Debug.Log(""Score: "" + _score);
    }}
}}
");
    case "broadcast":
        return WriteUdonSharp(outputPath, name => $@"using UdonSharp;
using UnityEngine;
using VRC.SDK3.UdonNetworkCalling;
using VRC.Udon.Common.Interfaces;

public class {name} : UdonSharpBehaviour
{{
    private int _presses;

    public override void Interact()
    {{
        _presses++;
        SendCustomNetworkEvent(NetworkEventTarget.All, nameof(OnPressed), _presses);
    }}

    // Runs for everyone who is in the instance now. Players who join later do not get it: use a synced variable for a lasting state.
    [NetworkCallable]
    public void OnPressed(int presses)
    {{
        Debug.Log(NetworkCalling.CallingPlayer.displayName + "" pressed it "" + presses + "" times"");
    }}
}}
");
    case "tween":
        return WriteUdonSharp(outputPath, name => $@"using UdonSharp;
using UnityEngine;
using VRC.SDK3.Components;

// Moves the target up on use and back down on the next use. Only for the player who uses it: sync the state yourself if all should see it.
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class {name} : UdonSharpBehaviour
{{
    public GameObject target;
    public Vector3 offset = new Vector3(0f, 1f, 0f);
    public float seconds = 1f;
    private Vector3 _start;
    private bool _moved;

    private void Start()
    {{
        if (target == null) target = gameObject;
        _start = target.transform.localPosition;
    }}

    public override void Interact()
    {{
        _moved = !_moved;
        target.KillAllTweens();
        target.TweenLocalPosition(_moved ? _start + offset : _start, seconds, VRCTweenEase.InOutQuad).OnComplete(this, nameof(OnArrived));
    }}

    public void OnArrived()
    {{
        Debug.Log(_moved ? ""Up"" : ""Down"");
    }}

    private void OnDestroy()
    {{
        if (target != null) target.KillAllTweens();
    }}
}}
", "VRC.SDK3.Components.VRCTween");
    default:
        return new { success = false, error = "templateType: switch, teleport, respawn, objectsync, persistence, broadcast or tween" };
}
```
