---
name: physics_broadphase_type_set
old_tool: physics_broadphase_type_set
request_type: physicsBroadphaseTypeSet
description: "Read or set the project's physics broadphase type."
category: phase-13-physics
tags: [physics, project-settings, broadphase]
params:
  - {name: value, type: integer, required: false, desc: "0 Sweep And Prune, 1 Multibox Pruning, 2 Automatic Box Pruning; omit to only read it"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]); var p = settings.FindProperty("m_BroadphaseType");
if (p == null) return new { success = false, error = "this Unity version has no such physics setting" };
var names = new[] { "Sweep And Prune", "Multibox Pruning", "Automatic Box Pruning" }; int before = p.intValue; var value = args["value"];
if (value != null && value.Type != Newtonsoft.Json.Linq.JTokenType.Null)
{
    if (!int.TryParse((string)value, out int v) || v < 0 || v >= names.Length) return new { success = false, error = "value: 0 Sweep And Prune, 1 Multibox Pruning, 2 Automatic Box Pruning" };
    p.intValue = v; settings.ApplyModifiedProperties();
}
return new { success = true, broadphaseType = names[Mathf.Clamp(p.intValue, 0, names.Length - 1)], value = p.intValue, before };
```
