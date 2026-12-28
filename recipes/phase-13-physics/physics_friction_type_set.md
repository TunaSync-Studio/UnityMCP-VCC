---
name: physics_friction_type_set
old_tool: physics_friction_type_set
request_type: physicsFrictionTypeSet
description: "Read or set the project's physics friction type."
category: phase-13-physics
tags: [physics, project-settings, friction]
params:
  - {name: value, type: integer, required: false, desc: "0 Patch, 1 One Directional, 2 Two Directional; omit to only read it"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]); var p = settings.FindProperty("m_FrictionType");
if (p == null) return new { success = false, error = "this Unity version has no such physics setting" };
var names = new[] { "Patch", "One Directional", "Two Directional" }; int before = p.intValue; var value = args["value"];
if (value != null && value.Type != Newtonsoft.Json.Linq.JTokenType.Null)
{
    if (!int.TryParse((string)value, out int v) || v < 0 || v >= names.Length) return new { success = false, error = "value: 0 Patch, 1 One Directional, 2 Two Directional" };
    p.intValue = v; settings.ApplyModifiedProperties();
}
return new { success = true, frictionType = names[Mathf.Clamp(p.intValue, 0, names.Length - 1)], value = p.intValue, before };
```
