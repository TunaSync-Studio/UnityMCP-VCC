---
name: anim_parameter_default_set
old_tool: anim_parameter_default_set
request_type: animParameterDefaultSet
description: "Set the default value of a Float, Int or Bool parameter in an Animator Controller."
category: phase-13-anim
tags: [animator, controller, parameter, default]
params:
  - {name: controllerPath, type: string, required: true, desc: "Asset path of the .controller"}
  - {name: name, type: string, required: true, desc: "Parameter name"}
  - {name: value, type: any, required: true, desc: "Number, or true/false for a Bool"}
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
string name = (string)args["name"]; var value = args["value"];
var ps = ac.parameters; var p = ps.FirstOrDefault(x => x.name == name);
if (p == null) return new { success = false, error = "the controller has no parameter " + name };
if (p.type == AnimatorControllerParameterType.Trigger) return new { success = false, error = "a Trigger has no default value" };
bool isBool = value != null && value.Type == Newtonsoft.Json.Linq.JTokenType.Boolean;
if (value == null || !isBool && value.Type != Newtonsoft.Json.Linq.JTokenType.Integer && value.Type != Newtonsoft.Json.Linq.JTokenType.Float) return new { success = false, error = "value required: a number or true/false" };
float number = isBool ? ((bool)value ? 1f : 0f) : (float)value;
if (p.type == AnimatorControllerParameterType.Float) p.defaultFloat = number;
else if (p.type == AnimatorControllerParameterType.Int) p.defaultInt = Mathf.RoundToInt(number);
else p.defaultBool = number != 0f;
ac.parameters = ps; EditorUtility.SetDirty(ac); AssetDatabase.SaveAssetIfDirty(ac); // parameters is a copy
return new { success = true, name, type = p.type.ToString(), value = p.type == AnimatorControllerParameterType.Float ? p.defaultFloat : p.type == AnimatorControllerParameterType.Int ? (object)p.defaultInt : p.defaultBool };
```
