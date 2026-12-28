---
name: kono_asset_index_status
old_tool: kono_asset_index_status
request_type: konoAssetIndexStatus
description: "Count the assets that KonoAsset, a manager for bought VRChat assets, has in its library, by kind: avatars, clothes, world objects and others."
category: vrchat-sub-eco
tags: [vrchat, konoasset, booth, library]
params:
  - {name: assetRoot, type: string, required: false, desc: "Data folder of KonoAsset; empty = the one in the settings of the installed KonoAsset"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string root = (string)args["assetRoot"];
if (string.IsNullOrEmpty(root))
{
    string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "dev.konoasset.app", "preference.json"); if (!File.Exists(settings)) return new { success = false, error = "KonoAsset was not found on this PC; pass assetRoot, the data folder in its settings" };
    root = (string)JObject.Parse(File.ReadAllText(settings))["data"]?["dataDirPath"];
}
string index = Path.Combine(root ?? "", "metadata"); if (!Directory.Exists(index)) return new { success = false, error = "no KonoAsset library in '" + root + "': the folder metadata is missing" };
var kinds = Directory.GetFiles(index, "*.json").Select(f => { int? n = null; try { n = (JObject.Parse(File.ReadAllText(f))["data"] as JArray)?.Count; } catch { } return new { kind = Path.GetFileNameWithoutExtension(f), assets = n }; }).Where(k => k.assets != null).ToArray();
return new { success = true, assetRoot = root, total = kinds.Sum(k => k.assets), kinds };
```
