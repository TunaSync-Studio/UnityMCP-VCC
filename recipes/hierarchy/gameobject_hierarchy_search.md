---
name: gameobject_hierarchy_search
old_tool: gameobject_hierarchy_search
request_type: gameObjectHierarchySearch
description: "Find GameObjects in the open scenes by a part of the name, the tag or a component they have themselves. Inactive ones are included; gives their paths."
category: hierarchy
tags: [search, hierarchy, find, object, name, tag, component]
params:
  - {name: nameContains, type: string, required: false, desc: "Part of the name, upper or lower case"}
  - {name: tag, type: string, required: false, desc: "Exact tag"}
  - {name: componentName, type: string, required: false, desc: "Type name, base types count too: Renderer, VRCPhysBone"}
  - {name: limit, type: integer, required: false, desc: "Most results to return, default 200"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string name = (string)args["nameContains"], tag = (string)args["tag"], component = (string)args["componentName"]; int limit = (int?)args["limit"] ?? 200;
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
bool Has(GameObject g) { foreach (var c in g.GetComponents<Component>()) for (var t = c == null ? null : c.GetType(); t != null; t = t.BaseType) if (t.Name == component || t.FullName == component) return true; return false; }
var found = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
    .Where(g => (string.IsNullOrEmpty(name) || g.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) && (string.IsNullOrEmpty(tag) || g.tag == tag) && (string.IsNullOrEmpty(component) || Has(g)))
    .Select(g => new { path = At(g.transform), g.tag, layer = LayerMask.LayerToName(g.layer), active = g.activeInHierarchy }).OrderBy(g => g.path).ToList();
return new { success = true, total = found.Count, truncated = found.Count > limit, results = found.Take(limit).ToArray() };
```
