---
name: urp_quality_set
old_tool: urp_quality_set
request_type: urpQualitySet
description: "Show which render pipeline asset every quality level uses, or give one level another URP asset. A project with the VRChat SDK is refused, because VRChat needs the built-in pipeline."
category: rendering-urp
tags: [unity, urp, quality]
params:
  - {name: level, type: string, required: false, desc: "Name of the quality level to change; empty = only show"}
  - {name: assetPath, type: string, required: false, desc: "The URP asset for that level"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEngine.Rendering
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string level = (string)args["level"], assetPath = (string)args["assetPath"]; bool change = !string.IsNullOrEmpty(level); int now = QualitySettings.GetQualityLevel();
if (change)
{
    if (T("VRC.SDKBase.VRC_SceneDescriptor") != null) return new { success = false, error = "this is a VRChat project: VRChat uses the built-in pipeline, and with URP the materials would be wrong there" };
    int i = Array.IndexOf(QualitySettings.names, level); if (i < 0) return new { success = false, error = "no quality level '" + level + "'; there is: " + string.Join(", ", QualitySettings.names) };
    var asset = string.IsNullOrEmpty(assetPath) ? null : AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(assetPath); if (asset == null) return new { success = false, error = "assetPath required: no render pipeline asset at '" + assetPath + "'" };
    QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = asset; QualitySettings.SetQualityLevel(now, false); AssetDatabase.SaveAssets();
}
var standard = GraphicsSettings.defaultRenderPipeline; string Name(UnityEngine.Object o) => o != null ? AssetDatabase.GetAssetPath(o) : null;
return new { success = true, changed = change ? level : null, levels = QualitySettings.names.Select((n, i) => new { level = n, inUse = i == now, pipeline = Name(QualitySettings.GetRenderPipelineAssetAt(i)) ?? "the default" }).ToArray(), defaultPipeline = Name(standard) ?? "built-in" };
```
