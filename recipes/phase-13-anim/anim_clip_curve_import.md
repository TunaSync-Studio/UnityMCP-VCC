---
name: anim_clip_curve_import
old_tool: anim_clip_curve_import
request_type: animClipCurveImport
description: "How to write curves into an AnimationClip by script (AnimationUtility.SetEditorCurve)."
category: phase-13-anim
tags: [animation, clip, curve, import, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Component), propertyName), curve)
writes one curve. Build the AnimationCurve from keyframes (time, value), save with
EditorUtility.SetDirty(clip) and AssetDatabase.SaveAssetIfDirty(clip).
Material swaps: AnimationUtility.SetObjectReferenceCurve.
```
