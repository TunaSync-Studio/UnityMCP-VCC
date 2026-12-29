---
name: hierarchy_delete_batch
old_tool: hierarchy_delete_batch
request_type: hierarchyDeleteBatch
description: "Delete several GameObjects, inactive ones too. Each name must fit exactly one object of the open scenes, or nothing is deleted. Undo brings them back."
category: hierarchy
tags: [unity, hierarchy, delete]
params:
  - {name: targetNames, type: array, required: true, desc: "Names, or paths such as MyAvatar/Body when a name is there twice"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var names = (args["targetNames"] as Newtonsoft.Json.Linq.JArray)?.Select(x => (string)x).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
if (names == null || names.Count == 0) return new { success = false, error = "targetNames required: a list of names or paths" };
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var all = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
var targets = new List<Transform>(); var notFound = new List<string>(); var ambiguous = new List<object>();
foreach (var n in names)
{
    var hits = new List<Transform>();
    if (!n.Contains("/")) hits.AddRange(all.Where(t => t.name == n));
    else
    {
        string trimmed = n.Trim('/'); var fallback = new List<Transform>();
        foreach (var t in all)
        {
            string path = At(t);
            if (path == n) hits.Add(t);
            else if (trimmed.Length > 0 && path == trimmed) fallback.Add(t);
        }
        if (hits.Count == 0) hits = fallback;
    }
    if (hits.Count == 1) targets.Add(hits[0]); else if (hits.Count == 0) notFound.Add(n); else ambiguous.Add(new { name = n, paths = hits.Select(At).Take(20).ToArray() });
}
if (notFound.Count + ambiguous.Count > 0) return new { success = false, error = "nothing was deleted: every name must fit exactly one object. Give paths for the ambiguous ones", notFound, ambiguous };
var deleted = targets.Select(At).ToArray();
foreach (var t in targets) if (t != null) Undo.DestroyObjectImmediate(t.gameObject); // null: went with its parent
return new { success = true, deleted };
```
