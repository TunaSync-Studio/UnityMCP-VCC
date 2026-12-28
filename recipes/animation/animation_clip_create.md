---
name: animation_clip_create
old_tool: animation_clip_create
request_type: animationClipCreate
description: "Create an AnimationClip that holds blendshape values, for example one facial expression."
category: animation
tags: [animation, clip, blendshape, expression, face, create]
params:
  - {name: outputPath, type: string, required: true, desc: "New asset, like Assets/Anim/Smile.anim"}
  - {name: blendShapes, type: array, required: false, desc: "The values, as [{path, name, value}]: path of the mesh object below the Animator (Body), blendshape name, value 0 to 100"}
  - {name: frameRate, type: number, required: false, desc: "Default 60"}
  - {name: loopTime, type: boolean, required: false, desc: "Loop the clip. Default false"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string outputPath = (string)args["outputPath"];
if (string.IsNullOrEmpty(outputPath) || !outputPath.EndsWith(".anim") || !outputPath.StartsWith("Assets/")) return new { success = false, error = "outputPath required: a new file like Assets/Anim/Smile.anim" };
if (File.Exists(outputPath)) return new { success = false, error = outputPath + " exists already, nothing was written" };
float frameRate = (float?)args["frameRate"] ?? 60f;
if (frameRate <= 0f) return new { success = false, error = "frameRate must be above 0" };
bool loopTime = (bool?)args["loopTime"] ?? false;

var clip = new AnimationClip { frameRate = frameRate };
var settings = AnimationUtility.GetAnimationClipSettings(clip);
settings.loopTime = loopTime;
AnimationUtility.SetAnimationClipSettings(clip, settings);

int curves = 0;
foreach (var shape in args["blendShapes"] as JArray ?? new JArray())
{
    string name = (string)shape["name"];
    float? value = (float?)shape["value"];
    if (string.IsNullOrEmpty(name) || value == null) return new { success = false, error = "every entry of blendShapes needs name and value" };
    var binding = EditorCurveBinding.FloatCurve((string)shape["path"] ?? "", typeof(SkinnedMeshRenderer), "blendShape." + name);
    AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0f, 1f / frameRate, value.Value));
    curves++;
}
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
AssetDatabase.CreateAsset(clip, outputPath);
return new { success = AssetDatabase.LoadAssetAtPath<AnimationClip>(outputPath) != null, outputPath, curves, frameRate, loopTime };
```
