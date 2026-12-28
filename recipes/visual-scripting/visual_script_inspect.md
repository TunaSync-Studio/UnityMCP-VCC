---
name: visual_script_inspect
old_tool: visual_script_inspect
request_type: visualScriptInspect
description: "List the Visual Scripting machines in the open scenes. VRChat does not run them; worlds use Udon."
category: visual-scripting
tags: [visual-scripting, bolt, graph]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = T("Unity.VisualScripting.ScriptMachine");
if (type == null) return new { success = false, error = "Visual Scripting is not in this project" };
var found = UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None).OfType<Component>().ToList();
return new { success = true, count = found.Count, type = type.FullName, objects = found.Select(c => new { path = At(c.transform), component = c.GetType().Name, active = c.gameObject.activeInHierarchy }).OrderBy(c => c.path).Take(100).ToArray() };
```
