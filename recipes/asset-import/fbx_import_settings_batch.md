---
name: fbx_import_settings_batch
old_tool: fbx_import_settings_batch
request_type: fbxImportSettingsBatch
description: "Set the animation type and avatar setup (Rig tab) of every model in a folder and reimport them."
category: asset-import
tags: [unity, fbx, import]
params:
  - {name: folder, type: string, required: true, desc: "e.g. Assets/MyAvatar - every model in it is changed"}
  - {name: animationType, type: string, required: false, desc: "None, Legacy, Generic or Human (Humanoid)"}
  - {name: rigType, type: string, required: false, desc: "NoAvatar, CreateFromThisModel or CopyFromOther"}
kind: recipe
sync: job
requires: []
qa: clean
---
```csharp
string folder = ((string)args["folder"])?.TrimEnd('/'), animationType = (string)args["animationType"], rigType = (string)args["rigType"];
if (string.IsNullOrEmpty(folder) || !AssetDatabase.IsValidFolder(folder)) return new { success = false, error = "folder required: an existing one. Every model in it is changed (Assets = all of them)" };
if (string.IsNullOrEmpty(animationType) && string.IsNullOrEmpty(rigType)) return new { success = false, error = "animationType or rigType required" };
if (string.Equals(animationType, "Humanoid", StringComparison.OrdinalIgnoreCase)) animationType = "Human"; // the Inspector's word
var type = ModelImporterAnimationType.None; var setup = ModelImporterAvatarSetup.NoAvatar;
if (!string.IsNullOrEmpty(animationType) && !Enum.TryParse(animationType, true, out type)) return new { success = false, error = "animationType: " + string.Join(", ", Enum.GetNames(typeof(ModelImporterAnimationType))) };
if (!string.IsNullOrEmpty(rigType) && !Enum.TryParse(rigType, true, out setup)) return new { success = false, error = "rigType: " + string.Join(", ", Enum.GetNames(typeof(ModelImporterAvatarSetup))) };
int affected = 0, already = 0;
foreach (var path in AssetDatabase.FindAssets("t:Model", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct())
{
    if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) continue;
    if ((string.IsNullOrEmpty(animationType) || importer.animationType == type) && (string.IsNullOrEmpty(rigType) || importer.avatarSetup == setup)) { already++; continue; }
    if (!string.IsNullOrEmpty(animationType)) importer.animationType = type;
    if (!string.IsNullOrEmpty(rigType)) importer.avatarSetup = setup;
    importer.SaveAndReimport(); affected++;
}
return new { success = affected + already > 0, error = affected + already > 0 ? null : "no models in " + folder, affected, already };
```
