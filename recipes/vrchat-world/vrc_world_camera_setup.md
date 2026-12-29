---
name: vrc_world_camera_setup
old_tool: vrc_world_camera_setup
request_type: vrcWorldCameraSetup
description: "Show or set where players arrive in a world, the spawn points of the scene descriptor, and the reference camera, whose settings the players' view takes over."
category: vrchat-world
tags: [vrchat, world, spawn, spawnpoint, camera, descriptor]
params:
  - {name: action, type: string, required: false, desc: "enum: report|spawn|create - default report; spawn = put the spawn point at position; create = make a reference camera if there is none"}
  - {name: position, type: array, required: false, desc: "For spawn: [x, y, z] of the players' feet"}
  - {name: rotationY, type: number, required: false, desc: "For spawn: where they look, in degrees; 0 = towards +Z, 90 = towards +X, default 0"}
  - {name: add, type: boolean, required: false, desc: "For spawn: true = keep the spawn points there are; default false = this is the only one"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
Vector3? Point(string key)
{
    var p = args[key]; if (p == null || p.Type == JTokenType.Null) return null;
    if (!(p is JArray a) || a.Count != 3) throw new ArgumentException(key + " must be [x, y, z]");
    return new Vector3((float)a[0], (float)a[1], (float)a[2]);
}
double[] Say(Vector3 v) => new[] { Math.Round(v.x, 2), Math.Round(v.y, 2), Math.Round(v.z, 2) };
string action = (string)args["action"]; if (string.IsNullOrWhiteSpace(action)) action = "report";
if (!new[] { "report", "spawn", "create" }.Contains(action)) return new { success = false, error = "action: report, spawn or create" };
var type = T("VRC.SDK3.Components.VRCSceneDescriptor"); if (type == null) return new { success = false, error = "the VRChat Worlds SDK is not in this project" };
var worlds = UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.InstanceID).OfType<Component>().ToArray();
if (action != "report" && worlds.Length > 1) return new { success = false, error = "Several scene descriptors are open. Keep only the intended world open." };
var world = worlds.FirstOrDefault(); if (world == null) return new { success = false, error = "no scene descriptor in the open scenes: every world needs Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/VRCWorld.prefab" };
GameObject Create(string name, string undo)
{
    var go = new GameObject(name);
    if (go.scene != world.gameObject.scene) SceneManager.MoveGameObjectToScene(go, world.gameObject.scene);
    Undo.RegisterCreatedObjectUndo(go, undo);
    return go;
}
object Get(string n) => type.GetField(n).GetValue(world); void Set(string n, object v) { Undo.RecordObject(world, "MCP scene descriptor"); type.GetField(n).SetValue(world, v); EditorUtility.SetDirty(world); }
var spawns = ((Transform[])Get("spawns") ?? new Transform[0]).Where(s => s != null).ToList(); bool made = false;
if (action == "spawn")
{
    var at = Point("position"); if (at == null) return new { success = false, error = "position required for spawn" };
    bool add = (bool?)args["add"] ?? false; var spawn = !add && spawns.Count == 1 && spawns[0] != world.transform ? spawns[0] : null; made = spawn == null;
    if (!made && spawn.gameObject.scene != world.gameObject.scene) return new { success = false, error = "Spawn '" + spawn.name + "' belongs to another scene. Assign a spawn in the descriptor scene first." };
    if (made) spawn = Create("Spawn", "MCP spawn point").transform;
    Undo.RecordObject(spawn, "MCP spawn point"); spawn.SetPositionAndRotation(at.Value, Quaternion.Euler(0, (float?)args["rotationY"] ?? 0, 0));
    if (!add) spawns.Clear(); spawns.Add(spawn); Set("spawns", spawns.ToArray());
}
var camera = Get("ReferenceCamera") as GameObject;
if (action == "create" && camera != null && camera.scene != world.gameObject.scene) return new { success = false, error = "Reference camera '" + camera.name + "' belongs to another scene. Clear the reference or assign a camera in the descriptor scene." };
if (action == "create" && camera == null) { camera = Create("Reference Camera", "MCP reference camera"); camera.AddComponent<Camera>(); Set("ReferenceCamera", camera); made = true; }
Physics.SyncTransforms(); float respawn = (float)Get("RespawnHeightY");
string Floor(Vector3 p) => p.y < respawn ? "none: below RespawnHeightY, players would respawn for ever" : Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore) ? hit.collider.name + ", " + Math.Round(p.y - hit.point.y, 2) + " m below" : "none within 20 m: players fall";
return new { success = true, sceneDescriptor = world.name, spawnPoints = spawns.Select(s => new { s.name, position = Say(s.position), rotationY = Math.Round(s.eulerAngles.y, 1), floor = Floor(s.position) }).ToArray(), spawnOrder = Get("spawnOrder").ToString(), respawnHeightY = respawn, referenceCamera = camera != null ? camera.name : null, created = made };
```
