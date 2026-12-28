---
name: anim_state_machine_copy
old_tool: anim_state_machine_copy
request_type: animStateMachineCopy
description: "Copy an AnimatorController asset with all its layers and states to a new path."
category: phase-13-anim
tags: [animator, controller, copy]
params:
  - {name: fromPath, type: string, required: true, desc: "Asset path of the original controller"}
  - {name: toPath, type: string, required: true, desc: "New asset path for the copy; an existing file is not replaced"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
string fromPath = (string)args["fromPath"], toPath = (string)args["toPath"];
if (AssetDatabase.LoadAssetAtPath<AnimatorController>(fromPath) == null) return new { success = false, error = "fromPath: no Animator Controller at '" + fromPath + "'" };
if (string.IsNullOrEmpty(toPath) || !toPath.StartsWith("Assets/") || !toPath.EndsWith(".controller")) return new { success = false, error = "toPath required: a new file like Assets/Anim/FX.controller" };
if (File.Exists(toPath)) return new { success = false, error = toPath + " exists already, nothing was copied" };
Directory.CreateDirectory(Path.GetDirectoryName(toPath));
AssetDatabase.Refresh();
return new { success = AssetDatabase.CopyAsset(fromPath, toPath), fromPath, toPath };
```
