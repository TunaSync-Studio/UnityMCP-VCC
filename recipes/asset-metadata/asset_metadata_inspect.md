---
name: asset_metadata_inspect
old_tool: asset_metadata_inspect
request_type: assetMetadataInspect
description: "Show what Unity keeps about an asset besides its content: GUID, importer, labels, asset bundle, and the text that tools have stored in its import settings (userData)."
category: asset-metadata
tags: [unity, asset, importer, guid, label]
params:
  - {name: assetPath, type: string, required: true, desc: "Asset path"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string assetPath = (string)args["assetPath"]; var importer = string.IsNullOrEmpty(assetPath) ? null : AssetImporter.GetAtPath(assetPath); if (importer == null) return new { success = false, error = "assetPath required: there is no asset at '" + assetPath + "'" };
var main = AssetDatabase.LoadMainAssetAtPath(assetPath);
return new { success = true, assetPath, guid = AssetDatabase.AssetPathToGUID(assetPath), type = main != null ? main.GetType().Name : null, importerType = importer.GetType().Name, labels = AssetDatabase.GetLabels(new GUID(AssetDatabase.AssetPathToGUID(assetPath))), assetBundle = importer.assetBundleName == "" ? null : importer.assetBundleName, userData = importer.userData == "" ? null : importer.userData };
```
