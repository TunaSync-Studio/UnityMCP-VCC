---
name: vrc_world_chair_setup
old_tool: vrc_world_chair_setup
request_type: vrcWorldChairSetup
description: "Make an object a seat: adds VRCStation, and a collider if it has none. In worlds usePrefab puts the SDK's finished chair there instead, with the Udon part that lets players sit down; with hideModel only the seat, for a bench or a sofa of your own."
category: vrchat-world
tags: [vrchat, station, chair, seat, sit, bench, sofa]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: usePrefab, type: boolean, required: false, desc: "Worlds: true = place VRCChair3 there, below the object: it stands where the object is and faces along its blue arrow; default false"}
  - {name: hideModel, type: boolean, required: false, desc: "With usePrefab: true = no chair to be seen, and the player sits at the height of the object: give an empty object on top of the bench"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var go = Resolve((string)args["targetName"]);
if (go == null) return new { success = false, error = "targetName required, or select an object" };
var world = T("VRC.SDK3.Components.VRCStation"); var type = world ?? T("VRC.SDK3.Avatars.Components.VRCStation");
if (type == null) return new { success = false, error = "the VRChat SDK is not in this project" };
if ((bool?)args["usePrefab"] ?? false)
{
    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/VRCChair/VRCChair3.prefab"); if (prefab == null) return new { success = false, error = "the VRChat Worlds SDK is not in this project" };
    const float seat = 0.65f; bool hide = (bool?)args["hideModel"] ?? false; // that high is the seat of this chair above the point where it stands
    var parent = go.transform; while (parent != null && (parent.lossyScale - Vector3.one).magnitude > 0.01f) parent = parent.parent; // below a stretched object it would be stretched, too
    var chair = (GameObject)PrefabUtility.InstantiatePrefab(prefab, go.scene); chair.transform.SetParent(parent, false); Undo.RegisterCreatedObjectUndo(chair, "MCP chair");
    chair.transform.SetPositionAndRotation(go.transform.position + (hide ? Vector3.down * seat : Vector3.zero), Quaternion.Euler(0, go.transform.eulerAngles.y, 0));
    if (hide)
    {
        foreach (var r in chair.GetComponentsInChildren<Renderer>()) r.enabled = false;
        // Who gets up stands on the floor in front, not inside it.
        var exit = world.GetField("stationExitPlayerLocation")?.GetValue(chair.GetComponent(world)) as Transform; Physics.SyncTransforms();
        if (exit != null) { var above = new Vector3(exit.position.x, go.transform.position.y + 0.3f, exit.position.z); exit.position = Physics.Raycast(above, Vector3.down, out var floor, 5f, ~0, QueryTriggerInteraction.Ignore) ? floor.point : new Vector3(above.x, go.transform.position.y, above.z); }
    }
    return new { success = true, chair = AnimationUtility.CalculateTransformPath(chair.transform, null), modelShown = !hide, seatHeight = Math.Round(chair.transform.position.y + seat, 2), standsAt = Math.Round(chair.transform.position.y, 2) };
}
bool had = go.GetComponent(type) != null, collider = go.GetComponent<Collider>() != null; var station = had ? go.GetComponent(type) : Undo.AddComponent(go, type);
if (!collider) Undo.AddComponent<BoxCollider>(go);
return new { success = station != null, target = go.name, added = !had, colliderAdded = !collider, next = world != null ? "Nobody can sit yet: the object also needs an UdonBehaviour that calls UseAttachedStation of the local player in Interact, as the SDK's VRCChair3 has it (usePrefab: true, with hideModel: true for furniture of your own)." : "On avatars others sit down by clicking the collider." };
```
