---
name: asset_label_set
old_tool: asset_label_set
request_type: assetLabelSet
description: "Set the labels of an asset; the old ones are replaced."
category: asset-label
tags: [asset, label]
params:
  - {name: assetPath, type: string, required: true, desc: "Asset path"}
  - {name: labels, type: array, required: false, desc: "Array of strings. An empty list or no labels clears them all"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var supplied = args["labels"];
var list = supplied as Newtonsoft.Json.Linq.JArray;
if (supplied != null && (list == null || list.Any(x => x.Type != Newtonsoft.Json.Linq.JTokenType.String)))
    return new { success = false, error = "Give labels as an array of strings." };
string assetPath = (string)args["assetPath"];
if (string.IsNullOrEmpty(assetPath)) return new { success = false, error = "assetPath required" };
var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(assetPath);
if (asset == null) return new { success = false, error = "asset not found" };
var labels = list == null ? new string[0] : list.Select(x => (string)x).ToArray();
AssetDatabase.SetLabels(asset, labels);
return new { success = true, assetPath, labels };
```
