---
name: input_binding_add
old_tool: input_binding_add
request_type: inputBindingAdd
description: "Bind a key or button to an action of an Input Actions file (.inputactions). The action can be made at the same time."
category: input-system
tags: [unity, input, inputsystem, binding, action]
params:
  - {name: assetPath, type: string, required: true, desc: "The .inputactions file"}
  - {name: mapName, type: string, required: true, desc: "Name of the action map"}
  - {name: actionName, type: string, required: true, desc: "Name of the action"}
  - {name: path, type: string, required: true, desc: "Control path, like <Keyboard>/space or <Gamepad>/buttonSouth"}
  - {name: newActionType, type: string, required: false, desc: "enum: Button|Value|PassThrough - makes the action when the map does not have it"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: System.Text.RegularExpressions
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
if (T("UnityEngine.InputSystem.InputActionAsset") == null) return new { success = false, error = "the Input System is not in this project (package com.unity.inputsystem)" };
string assetPath = (string)args["assetPath"], mapName = (string)args["mapName"], actionName = (string)args["actionName"], path = (string)args["path"], newType = (string)args["newActionType"];
if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith("Assets/") || !assetPath.EndsWith(".inputactions") || !File.Exists(assetPath)) return new { success = false, error = "assetPath required: an .inputactions file in Assets/; there is none at '" + assetPath + "'" };
if (string.IsNullOrEmpty(actionName) || !Regex.IsMatch(path ?? "", @"^<\w+>(\{\w+\})?/.+")) return new { success = false, error = "actionName and path required; a path looks like <Keyboard>/space" };
if (newType != null && !new[] { "Button", "Value", "PassThrough" }.Contains(newType)) return new { success = false, error = "newActionType: Button, Value or PassThrough" };
var file = JObject.Parse(File.ReadAllText(assetPath)); var map = file["maps"].FirstOrDefault(m => (string)m["name"] == mapName); if (map == null) return new { success = false, error = "no action map '" + mapName + "'; there is: " + string.Join(", ", file["maps"].Select(m => (string)m["name"])) };
var action = map["actions"].FirstOrDefault(a => (string)a["name"] == actionName); bool made = action == null; if (made && newType == null) return new { success = false, error = "no action '" + actionName + "' in this map; there is: " + string.Join(", ", map["actions"].Select(a => (string)a["name"])) + ". Pass newActionType to make it" };
if (!made && map["bindings"].Any(b => (string)b["action"] == actionName && (string)b["path"] == path)) return new { success = false, error = actionName + " is bound to " + path + " already" };
if (made) ((JArray)map["actions"]).Add(new JObject { ["name"] = actionName, ["type"] = newType, ["id"] = Guid.NewGuid().ToString(), ["expectedControlType"] = newType == "Button" ? "Button" : "", ["processors"] = "", ["interactions"] = "", ["initialStateCheck"] = newType == "Value" });
((JArray)map["bindings"]).Add(new JObject { ["name"] = "", ["id"] = Guid.NewGuid().ToString(), ["path"] = path, ["interactions"] = "", ["processors"] = "", ["groups"] = "", ["action"] = actionName, ["isComposite"] = false, ["isPartOfComposite"] = false });
var text = new StringWriter(); new JsonTextWriter(text) { Formatting = Formatting.Indented, Indentation = 4 }.WriteToken(file.CreateReader()); File.WriteAllText(assetPath, text.ToString().Replace("\r\n", "\n")); AssetDatabase.ImportAsset(assetPath);
var layout = T("UnityEngine.InputSystem.InputControlPath")?.GetMethod("TryGetControlLayout", new[] { typeof(string) })?.Invoke(null, new object[] { path }) as string;
return new { success = AssetDatabase.LoadMainAssetAtPath(assetPath) != null, assetPath, mapName, actionName, actionMade = made, path, warning = string.IsNullOrEmpty(layout) ? "Unity does not know this control; check the spelling of the path" : null };
```
