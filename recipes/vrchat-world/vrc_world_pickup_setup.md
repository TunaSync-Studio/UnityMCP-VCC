---
name: vrc_world_pickup_setup
old_tool: vrc_world_pickup_setup
request_type: vrcWorldPickupSetup
description: "Let players pick up an object, or each object with a mesh below a root: adds VRCPickup, a collider and a Rigidbody that stays where it is let go, each only if missing."
category: vrchat-world
tags: [vrchat, pickup, world]
params:
  - {name: rootName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: asOne, type: boolean, required: false, desc: "true = the object is one pickup, with all its parts; false = each object with a mesh below it is one; empty = the latter, or the object itself when nothing below it has a mesh"}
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
var pickup = T("VRC.SDK3.Components.VRCPickup");
if (pickup == null) return new { success = false, error = "the VRChat Worlds SDK is not in this project" };
string At(GameObject g) => AnimationUtility.CalculateTransformPath(g.transform, null);
Renderer[] Meshes(IEnumerable<Renderer> all) => all.Where(x => x is MeshRenderer || x is SkinnedMeshRenderer).ToArray();
bool MakePickup(GameObject g, Renderer[] parts)
{
    if (g.GetComponent(pickup) != null) return false;
    if (g.GetComponent<Collider>() == null)
    {
        if (parts.Length == 1 && parts[0].gameObject == g && g.GetComponent<MeshFilter>() != null) Undo.AddComponent<MeshCollider>(g).convex = true;
        else // a box around all of it
        {
            var fit = new Bounds(); bool any = false;
            foreach (var part in parts)
            {
                var skin = part as SkinnedMeshRenderer; var b = part.localBounds; // those of a skinned mesh are in the space of its root bone
                var m = g.transform.worldToLocalMatrix * (skin != null && skin.rootBone != null ? skin.rootBone : part.transform).localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    if (any) fit.Encapsulate(corner); else { fit = new Bounds(corner, Vector3.zero); any = true; }
                }
            }
            var box = Undo.AddComponent<BoxCollider>(g); box.center = fit.center; box.size = fit.size;
        }
    }
    if (g.GetComponent<Rigidbody>() == null) { var body = Undo.AddComponent<Rigidbody>(g); body.useGravity = false; body.isKinematic = true; } // stays where it is put
    return Undo.AddComponent(g, pickup) != null;
}
var root = Resolve((string)args["rootName"]);
if (root == null) return new { success = false, error = "rootName required, or select an object" };
var all = Meshes(root.GetComponentsInChildren<Renderer>(true)); var below = all.Where(x => x.gameObject != root).ToArray();
if (all.Length == 0) return new { success = false, error = "'" + At(root) + "' has no mesh, and nothing below it has one" };
bool asOne = (bool?)args["asOne"] ?? below.Length == 0;
if (!asOne && below.Length == 0) return new { success = false, error = "nothing below '" + At(root) + "' has a mesh. asOne: true makes the object itself a pickup" };
int added = asOne ? (MakePickup(root, all) ? 1 : 0) : below.Count(x => MakePickup(x.gameObject, new[] { x }));
var made = asOne ? new[] { At(root) } : below.Select(x => At(x.gameObject)).ToArray();
return new { success = true, root = root.name, added, alreadyPickups = made.Length - added, pickups = made.Take(20).ToArray(),
    note = "Add vrc_object_sync_setup to each one whose place all players shall see." + (!asOne && below.Length < all.Length ? " '" + root.name + "' has a mesh, too, and is no pickup itself; asOne: true makes one of it with all its parts." : "") };
```
