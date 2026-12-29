---
name: vrc_world_dropbox_setup
old_tool: vrc_world_dropbox_setup
request_type: vrcWorldDropboxSetup
description: "Give an object a zone that notices things dropped into it: adds a Box Collider with Is Trigger if it has no trigger yet. Its solid colliders stay solid."
category: vrchat-world
tags: [vrchat, dropzone]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
GameObject Resolve(string n)
{
    if (string.IsNullOrWhiteSpace(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
var go = Resolve((string)args["targetName"]);
if (go == null) return new { success = false, error = "targetName required, or select an object" };
var colliders = go.GetComponents<Collider>();
var zone = colliders.FirstOrDefault(c => c.isTrigger && c.enabled); bool had = zone != null; int solid = colliders.Count(c => !c.isTrigger);
if (!had && colliders.Any(c => c.isTrigger)) return new { success = false, error = "Enable a trigger collider on " + go.name + " first." };
if (!had) { var box = Undo.AddComponent<BoxCollider>(go); box.isTrigger = true; zone = box; }
string activation = go.activeInHierarchy ? "" : "The zone works once you activate this object and its parents. ";
return new { success = true, target = go.name, added = !had, zone = zone.GetType().Name, size = zone.bounds.size.ToString(), solidColliders = solid, next = activation + "In an UdonSharp script on this object: void OnTriggerEnter(Collider other), then for what fell in: Networking.SetOwner(Networking.LocalPlayer, other.gameObject) and ((VRCObjectSync)other.GetComponent(typeof(VRCObjectSync))).Respawn()." };
```
