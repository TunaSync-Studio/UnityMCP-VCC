---
name: animation_curve_diff
old_tool: animation_curve_diff
request_type: animationCurveDiff
description: "Compare what two animation clips animate, by path, component and property, object swaps such as materials included. Lists what only one of them has; the values are not compared."
category: animation
tags: [unity, animation, diff]
params:
  - {name: clipA, type: string, required: true, desc: "Asset path of the first clip"}
  - {name: clipB, type: string, required: true, desc: "Asset path of the second clip"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string pathA = (string)args["clipA"], pathB = (string)args["clipB"];
var a = AssetDatabase.LoadAssetAtPath<AnimationClip>(pathA); var b = AssetDatabase.LoadAssetAtPath<AnimationClip>(pathB);
if (a == null || b == null) return new { success = false, error = (a == null ? "clipA" : "clipB") + ": no animation clip at '" + (a == null ? pathA : pathB) + "'" };
HashSet<string> Bindings(AnimationClip c) => new HashSet<string>(AnimationUtility.GetCurveBindings(c).Concat(AnimationUtility.GetObjectReferenceCurveBindings(c)).Select(x => x.path + " : " + x.type.Name + "." + x.propertyName));
var inA = Bindings(a); var inB = Bindings(b);
return new { success = true, countA = inA.Count, countB = inB.Count, commonCount = inA.Count(inB.Contains), onlyA = inA.Except(inB).OrderBy(x => x).ToArray(), onlyB = inB.Except(inA).OrderBy(x => x).ToArray() };
```
