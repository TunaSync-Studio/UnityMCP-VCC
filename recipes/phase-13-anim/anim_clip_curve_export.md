---
name: anim_clip_curve_export
old_tool: anim_clip_curve_export
request_type: animClipCurveExport
description: "Write what an AnimationClip animates (object path, component, property, also swapped materials; no keyframes) to a JSON file."
category: phase-13-anim
tags: [animation, clip, curve, binding, export, json]
params:
  - {name: clipPath, type: string, required: true, desc: "Asset path of the .anim clip"}
  - {name: outputPath, type: string, required: true, desc: "JSON file to write"}
  - {name: overwrite, type: boolean, required: false, desc: "Replace an existing file. Default false"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string clipPath = (string)args["clipPath"], outputPath = (string)args["outputPath"];
var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
if (clip == null) return new { success = false, error = "clipPath: no animation clip at '" + clipPath + "'" };
if (string.IsNullOrEmpty(outputPath)) return new { success = false, error = "outputPath required" };
bool overwrite = args["overwrite"]?.Type == Newtonsoft.Json.Linq.JTokenType.Boolean && (bool)args["overwrite"];
if (File.Exists(outputPath) && !overwrite) return new { success = false, error = outputPath + " exists already; give another name or overwrite: true" };
var bindings = AnimationUtility.GetCurveBindings(clip).Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip))
    .Select(b => new { b.path, type = b.type?.Name, property = b.propertyName, objects = b.isPPtrCurve }).ToList();
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
File.WriteAllText(outputPath, JsonConvert.SerializeObject(bindings, Formatting.Indented));
return new { success = true, outputPath, count = bindings.Count };
```
