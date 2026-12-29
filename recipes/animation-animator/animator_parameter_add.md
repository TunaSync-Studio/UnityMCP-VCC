---
name: animator_parameter_add
old_tool: animator_parameter_add
request_type: animatorParameterAdd
description: "Add a parameter to an Animator Controller."
category: animation-animator
tags: [unity, animator, parameter]
params:
  - {name: controllerPath, type: string, required: true, desc: "Animator Controller, e.g. Assets/MyAvatar/FX.controller"}
  - {name: paramName, type: string, required: true, desc: "Name of the new parameter; must not exist yet"}
  - {name: paramType, type: string, required: false, desc: "enum: Bool|Float|Int|Trigger - default Float"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
string controllerPath = (string)args["controllerPath"];
var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
if (ac == null) return new { success = false, error = "controllerPath: no Animator Controller at '" + controllerPath + "'" };
string paramName = (string)args["paramName"], paramType = (string)args["paramType"] ?? "Float";
if (string.IsNullOrEmpty(paramName)) return new { success = false, error = "paramName required" };
if (!Enum.TryParse<AnimatorControllerParameterType>(paramType, true, out var type) || !Enum.IsDefined(typeof(AnimatorControllerParameterType), type)) return new { success = false, error = "paramType: Bool, Float, Int or Trigger" };
var old = ac.parameters.FirstOrDefault(p => p.name == paramName);
if (old != null) return new { success = false, error = "there is a parameter with this name already, its type is " + old.type };
ac.AddParameter(paramName, type);
EditorUtility.SetDirty(ac); AssetDatabase.SaveAssetIfDirty(ac);
return new { success = true, paramName, paramType = type.ToString() };
```
