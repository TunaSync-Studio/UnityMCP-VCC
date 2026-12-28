---
name: vrc_world_video_pickup
old_tool: vrc_world_video_pickup
request_type: vrcWorldVideoPickup
description: "Let players carry one object, such as the screen or remote of a video player: adds VRCPickup, a collider and a Rigidbody that stays where it is let go, each only if missing."
category: vrchat-world
tags: [vrchat, world, pickup, video, screen]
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
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var pickup = T("VRC.SDK3.Components.VRCPickup");
if (pickup == null) return new { success = false, error = "the VRChat Worlds SDK is not in this project" };
bool MakePickup(GameObject g)
{
    if (g.GetComponent(pickup) != null) return false;
    if (g.GetComponent<Collider>() == null)
    {
        var skin = g.GetComponent<SkinnedMeshRenderer>();
        if (g.GetComponent<MeshFilter>() != null) Undo.AddComponent<MeshCollider>(g).convex = true;
        else
        {
            var box = Undo.AddComponent<BoxCollider>(g);
            if (skin != null) // its bounds are in the space of the root bone
            {
                var m = g.transform.worldToLocalMatrix * (skin.rootBone != null ? skin.rootBone : skin.transform).localToWorldMatrix; var b = skin.localBounds; var fit = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
                for (int i = 0; i < 8; i++) fit.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1))));
                box.center = fit.center; box.size = fit.size;
            }
        }
    }
    if (g.GetComponent<Rigidbody>() == null) { var body = Undo.AddComponent<Rigidbody>(g); body.useGravity = false; body.isKinematic = true; } // stays where it is put
    return Undo.AddComponent(g, pickup) != null;
}
var go = Resolve((string)args["targetName"]);
if (go == null) return new { success = false, error = "targetName required, or select an object" };
bool added = MakePickup(go);
return new { success = true, target = go.name, added, note = "Everyone moves only their own copy until the object also has VRCObjectSync (vrc_object_sync_setup)." };
```
