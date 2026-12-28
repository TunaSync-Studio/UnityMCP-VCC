---
name: prefab_variant_create
old_tool: prefab_variant_create
request_type: prefabVariantCreate
description: "Create a prefab variant: it follows the original and keeps its own changes."
category: prefab
tags: [prefab, variant, create, avatar]
params:
  - {name: sourcePath, type: string, required: true, desc: "The original, like Assets/Avatar/Avatar.prefab (a model file works too)"}
  - {name: outputPath, type: string, required: true, desc: "New asset, like Assets/Avatar/AvatarSummer.prefab"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string outputPath = (string)args["outputPath"];
if (string.IsNullOrEmpty(outputPath) || !outputPath.EndsWith(".prefab") || !outputPath.StartsWith("Assets/")) return new { success = false, error = "outputPath required: a new file like Assets/Avatar/AvatarSummer.prefab" };
if (File.Exists(outputPath)) return new { success = false, error = outputPath + " exists already, nothing was written" };
string sourcePath = (string)args["sourcePath"];
var source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
if (source == null) return new { success = false, error = "sourcePath: no prefab or model at '" + sourcePath + "'" };
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
// In a scene of its own, so that the open scene does not change
var preview = EditorSceneManager.NewPreviewScene();
try
{
    var instance = (GameObject)PrefabUtility.InstantiatePrefab(source, preview);
    var variant = PrefabUtility.SaveAsPrefabAsset(instance, outputPath);
    return new { success = variant != null && PrefabUtility.GetPrefabAssetType(variant) == PrefabAssetType.Variant, sourcePath, outputPath };
}
finally { EditorSceneManager.ClosePreviewScene(preview); }
```
