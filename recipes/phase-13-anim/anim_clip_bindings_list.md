---
name: anim_clip_bindings_list
old_tool: anim_clip_bindings_list
request_type: animClipBindingsList
description: "List what an AnimationClip animates: object path, component type and property (first 200; number curves only, no material swaps)."
category: phase-13-anim
tags: [animation, clip, curve, binding, list]
params:
  - {name: clipPath, type: string, required: true, desc: "Asset path of the .anim clip"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try
{
    var argd = args.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>();
    string clipPath = argd?.TryGetValue("clipPath", out var cp) == true ? cp?.ToString() : null;
    if (string.IsNullOrEmpty(clipPath)) { return new { success = false, error = "clipPath required" };  }
    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
    if (clip == null) { return new { success = false, error = "clip not found" };  }
    var bindings = AnimationUtility.GetCurveBindings(clip).Select(b => new Dictionary<string, object>
    {
        ["path"] = b.path,
        ["type"] = b.type.Name,
        ["propertyName"] = b.propertyName
    }).ToList();
    return new { success = true, clipPath, bindingCount = bindings.Count, bindings = bindings.Take(200).ToList() };
}
catch (Exception e) { return new { success = false, error = e.Message }; }
```
