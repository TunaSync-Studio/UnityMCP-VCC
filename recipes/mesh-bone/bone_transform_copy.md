---
name: bone_transform_copy
old_tool: bone_transform_copy
request_type: boneTransformCopy
description: "Move a bone or object to where another one is: position and rotation in the world, or the local position, rotation and scale."
category: mesh-bone
tags: [unity, bone, transform]
params:
  - {name: sourceName, type: string, required: true, desc: "Active object to copy from"}
  - {name: targetName, type: string, required: true, desc: "Active object that is moved"}
  - {name: localSpace, type: boolean, required: false, desc: "true = copy the local position, rotation and scale; default false = world position and rotation, the scale stays"}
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
string sourceName = (string)args["sourceName"], targetName = (string)args["targetName"]; bool local = (bool?)args["localSpace"] ?? false;
var source = Named(sourceName); var target = Named(targetName);
if (source == null || target == null) return new { success = false, error = (source == null ? "sourceName" : "targetName") + " required" };
var s = source.transform; var t = target.transform;
Undo.RecordObject(t, "MCP bone copy");
if (local) { t.localPosition = s.localPosition; t.localRotation = s.localRotation; t.localScale = s.localScale; } else t.SetPositionAndRotation(s.position, s.rotation);
return new { success = true, source = source.name, target = target.name, localSpace = local, position = t.position.ToString("F4"), scaleCopied = local };
```
