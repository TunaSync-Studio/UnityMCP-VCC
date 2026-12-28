---
name: timeline_clip_create
old_tool: timeline_clip_create
request_type: timelineClipCreate
description: "Create an empty Timeline asset (.playable). Needs the package com.unity.timeline."
category: animation-timeline
tags: [timeline, playable, cutscene, create]
params:
  - {name: outputPath, type: string, required: true, desc: "New asset, like Assets/Timeline/Intro.playable"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type FindType(string fullName) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).FirstOrDefault(x => x != null);
var type = FindType("UnityEngine.Timeline.TimelineAsset");
if (type == null) return new { success = false, error = "Timeline is not in this project (package com.unity.timeline)" };
string outputPath = (string)args["outputPath"];
if (string.IsNullOrEmpty(outputPath) || !outputPath.EndsWith(".playable") || !outputPath.StartsWith("Assets/")) return new { success = false, error = "outputPath required: a new file like Assets/Timeline/Intro.playable" };
if (File.Exists(outputPath)) return new { success = false, error = outputPath + " exists already, nothing was written" };
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
AssetDatabase.CreateAsset(ScriptableObject.CreateInstance(type), outputPath);
return new { success = AssetDatabase.LoadMainAssetAtPath(outputPath) != null, outputPath };
```
