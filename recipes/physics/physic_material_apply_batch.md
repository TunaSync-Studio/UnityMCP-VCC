---
name: physic_material_apply_batch
old_tool: physic_material_apply_batch
request_type: physicMaterialApplyBatch
description: "Give every collider below an object the same physics material (friction and bounce)."
category: physics
tags: [unity, physics, material, friction, bounce, collider]
params:
  - {name: materialPath, type: string, required: true, desc: "Asset path of the physics material (.physicMaterial, in Unity 6 .physicsMaterial)"}
  - {name: rootName, type: string, required: true, desc: "Name or path of the active object whose colliders change, inactive ones below it included"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
GameObject Named(string n)
{
    if (string.IsNullOrEmpty(n)) return null;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
string materialPath = (string)args["materialPath"], rootName = (string)args["rootName"];
if (string.IsNullOrEmpty(rootName)) return new { success = false, error = "rootName required" };
// Unity 6 renamed PhysicMaterial to PhysicsMaterial.
#if UNITY_6000_0_OR_NEWER
var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(materialPath);
#else
var pm = AssetDatabase.LoadAssetAtPath<PhysicMaterial>(materialPath);
#endif
if (pm == null) return new { success = false, error = "materialPath: no physics material at '" + materialPath + "'" };
var root = Named(rootName);
var all = root.GetComponentsInChildren<Collider>(true); if (all.Length == 0) return new { success = false, error = "no collider below " + root.name };
var change = all.Where(c => c.sharedMaterial != pm).ToArray();
foreach (var c in change) { Undo.RecordObject(c, "MCP physics material"); c.sharedMaterial = pm; }
return new { success = true, root = root.name, material = pm.name, affected = change.Length, already = all.Length - change.Length };
```
