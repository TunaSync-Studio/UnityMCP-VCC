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
var original = AssetDatabase.LoadAssetAtPath<AnimatorController>(fromPath);
if (original == null) return new { success = false, error = "fromPath: no Animator Controller at '" + fromPath + "'" };
if (string.IsNullOrEmpty(toPath) || !toPath.StartsWith("Assets/") || !toPath.EndsWith(".controller")) return new { success = false, error = "toPath required: a new file like Assets/Anim/FX.controller" };
if (File.Exists(toPath)) return new { success = false, error = toPath + " exists already, nothing was copied" };
Directory.CreateDirectory(Path.GetDirectoryName(toPath));
AssetDatabase.SaveAssetIfDirty(original);
File.WriteAllBytes(toPath, File.ReadAllBytes(FileUtil.GetPhysicalPath(fromPath))); // AssetDatabase.CopyAsset would save every other unsaved asset too
AssetDatabase.Refresh();
var copy = AssetDatabase.LoadAssetAtPath<AnimatorController>(toPath);
if (copy == null) return new { success = false, error = "Unity could not read the copy at " + toPath };
copy.name = Path.GetFileNameWithoutExtension(toPath); // the file still says the name of the original
EditorUtility.SetDirty(copy);
AssetDatabase.SaveAssetIfDirty(copy);
return new { success = true, fromPath, toPath };
```
