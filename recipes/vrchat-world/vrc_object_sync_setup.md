---
name: vrc_object_sync_setup
old_tool: vrc_object_sync_setup
request_type: vrcObjectSyncSetup
description: "Show an object at the same place to all players: adds VRCObjectSync, and a Rigidbody if there is none. gravity says whether the object falls or stays where it is let go. Needs the VRChat Worlds SDK."
category: vrchat-world
tags: [vrchat, objectsync, world]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: gravity, type: boolean, required: false, desc: "true = it falls, false = it stays where it is let go; empty = as its Rigidbody is, a new one does not fall"}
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
var type = T("VRC.SDK3.Components.VRCObjectSync"); bool? gravity = (bool?)args["gravity"];
if (type == null) return new { success = false, error = "the VRChat Worlds SDK is not in this project" };
var body = go.GetComponent<Rigidbody>(); bool newBody = body == null; if (newBody) body = Undo.AddComponent<Rigidbody>(go);
if (newBody || gravity != null) { Undo.RecordObject(body, "MCP object sync"); body.useGravity = gravity ?? false; body.isKinematic = !body.useGravity; }
bool had = go.GetComponent(type) != null; if (!had) Undo.AddComponent(go, type);
var colliders = go.GetComponentsInChildren<Collider>(true); bool solid = colliders.Any(c => !(c is MeshCollider m) || m.convex);
return new { success = true, target = go.name, added = !had, rigidbodyAdded = newBody, body.useGravity, body.isKinematic, warning = !body.isKinematic && !solid ? "it falls through the floor: a moving Rigidbody needs a Box, Sphere, Capsule or convex Mesh Collider" : null };
```
