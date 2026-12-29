---
name: scene_template_create
old_tool: scene_template_create
request_type: sceneTemplateCreate
description: "Save a scene as a scene template that File > New Scene offers. Unity saves every other unsaved asset with it."
category: scene
tags: [scene, template, create]
params:
  - {name: outputPath, type: string, required: true, desc: "New asset, like Assets/Templates/Stage.scenetemplate"}
  - {name: scenePath, type: string, required: false, desc: "The scene to use, like Assets/Stage.unity. Default: the open scene, without unsaved changes"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.SceneTemplate
string outputPath = (string)args["outputPath"];
if (string.IsNullOrEmpty(outputPath) || !outputPath.EndsWith(".scenetemplate") || !outputPath.StartsWith("Assets/")) return new { success = false, error = "outputPath required: a new file like Assets/Templates/Stage.scenetemplate" };
if (File.Exists(outputPath)) return new { success = false, error = outputPath + " exists already, nothing was written" };
string scenePath = (string)args["scenePath"] ?? SceneManager.GetActiveScene().path;
var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
if (scene == null) return new { success = false, error = string.IsNullOrEmpty(scenePath) ? "the open scene has never been saved; save it or give scenePath" : "no scene at " + scenePath };
for (int i = 0; i < SceneManager.sceneCount; i++) if (SceneManager.GetSceneAt(i).path == scenePath && SceneManager.GetSceneAt(i).isDirty) return new { success = false, error = "the scene has unsaved changes, and Unity would save them first; save or discard them yourself" };
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
var template = SceneTemplateService.CreateTemplateFromScene(scene, outputPath);
return new { success = template != null, outputPath, scenePath };
```
