---
name: collider_batch_set
old_tool: collider_batch_set
request_type: colliderBatchSet
description: "Give every renderer below an object a collider if it has none."
category: physics
tags: [unity, collider, physics]
params:
  - {name: rootName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: colliderType, type: string, required: false, desc: "enum: Box|Sphere|Capsule|Mesh - default Box"}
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
var root = Resolve((string)args["rootName"]); string colliderType = (string)args["colliderType"] ?? "Box";
if (root == null) return new { success = false, error = "rootName required, or select an object" };
var types = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase) { ["Box"] = typeof(BoxCollider), ["Sphere"] = typeof(SphereCollider), ["Capsule"] = typeof(CapsuleCollider), ["Mesh"] = typeof(MeshCollider) };
if (!types.TryGetValue(colliderType, out var type)) return new { success = false, error = "colliderType: Box, Sphere, Capsule or Mesh" };
int added = 0, had = 0;
foreach (var renderer in root.GetComponentsInChildren<Renderer>(true)) if (renderer.GetComponent<Collider>() != null) had++; else { Undo.AddComponent(renderer.gameObject, type); added++; }
return new { success = added + had > 0, error = added + had > 0 ? null : "no renderers below " + root.name, root = root.name, collider = type.Name, added, hadOne = had };
```
