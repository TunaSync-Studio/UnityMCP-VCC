---
name: input_actionmap_export
old_tool: input_actionmap_export
request_type: inputActionmapExport
description: "Show the action maps of the project's Input System assets, with every action and its bindings."
category: input-system
tags: [unity, input, inputsystem, actionmap, binding]
params:
  - {name: assetPath, type: string, required: false, desc: "Only this asset; empty = all, up to 20"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var type = T("UnityEngine.InputSystem.InputActionAsset"); if (type == null) return new { success = false, error = "the Input System is not in this project (package com.unity.inputsystem)" };
string assetPath = (string)args["assetPath"]; var paths = string.IsNullOrEmpty(assetPath) ? AssetDatabase.FindAssets("t:InputActionAsset").Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p).ToArray() : new[] { assetPath };
var assets = paths.Take(20).Select(p => (p, asset: AssetDatabase.LoadAssetAtPath(p, type))).ToArray(); if (!string.IsNullOrEmpty(assetPath) && assets[0].asset == null) return new { success = false, error = "no input actions at '" + assetPath + "'" };
return new { success = true, total = paths.Length, assets = assets.Where(x => x.asset != null).Select(x => (x.p, file: JObject.Parse((string)type.GetMethod("ToJson").Invoke(x.asset, null)))).Select(x => new { path = x.p, maps = x.file["maps"].Select(m => new { map = (string)m["name"], actions = m["actions"].Select(a => new { action = (string)a["name"], type = (string)a["type"], bindings = m["bindings"].Where(b => (string)b["action"] == (string)a["name"]).Select(b => ((bool)b["isComposite"] ? "composite " : (bool)b["isPartOfComposite"] ? (string)b["name"] + ": " : "") + (string)b["path"]).ToArray() }).ToArray() }).ToArray() }).ToArray() };
```
