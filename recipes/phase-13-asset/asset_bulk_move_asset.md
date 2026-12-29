---
name: asset_bulk_move_asset
old_tool: asset_bulk_move_asset
request_type: assetBulkMoveAsset
description: "Move a folder's content to another folder, or only the assets that match a filter."
category: phase-13-asset
tags: [asset, folder, move, batch]
params:
  - {name: fromFolder, type: string, required: true, desc: "e.g. Assets/Old"}
  - {name: toFolder, type: string, required: true, desc: "Created when it is missing"}
  - {name: filter, type: string, required: false, desc: "Blank moves whole subfolders. A filter moves matches directly into toFolder. Names and labels can match models. With a type filter, include t:Model to move models."}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

string fromFolder = ((string)args["fromFolder"])?.Replace('\\', '/').TrimEnd('/'), toFolder = ((string)args["toFolder"])?.Replace('\\', '/').TrimEnd('/'), filter = (string)args["filter"] ?? "";
if (string.IsNullOrEmpty(fromFolder) || !AssetDatabase.IsValidFolder(fromFolder)) return new { success = false, error = "fromFolder: there is no folder '" + fromFolder + "'" };
if (string.IsNullOrEmpty(toFolder) || !(toFolder + "/").StartsWith("Assets/")) return new { success = false, error = "toFolder required: a folder in Assets/" };
if ((toFolder + "/").StartsWith(fromFolder + "/")) return new { success = false, error = "toFolder must not be inside fromFolder" };
// Without a filter: the folder's direct content, so subfolders move as a whole.
// With a filter: every matching asset below fromFolder, directly into toFolder. t:Material also finds models with materials inside; those stay.
if (string.IsNullOrWhiteSpace(filter)) filter = "";
var paths = AssetDatabase.FindAssets(filter, new[] { fromFolder }).Select(AssetDatabase.GUIDToAssetPath).Distinct();
var tokens = filter.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
bool models = !tokens.Any(t => t.StartsWith("t:", StringComparison.OrdinalIgnoreCase)) || tokens.Contains("t:Model", StringComparer.OrdinalIgnoreCase);
paths = filter == ""
    ? paths.Where(p => Path.GetDirectoryName(p).Replace('\\', '/') == fromFolder)
    : paths.Where(p => !AssetDatabase.IsValidFolder(p) && (models || !(AssetImporter.GetAtPath(p) is ModelImporter)));
var list = paths.ToList(); int moved = 0; var failed = new List<string>();
if (list.Count == 0) return new { success = false, error = "nothing to move in " + fromFolder + (filter == "" ? "" : " for " + filter) };
void Ensure(string f) { if (AssetDatabase.IsValidFolder(f)) return; string up = Path.GetDirectoryName(f).Replace('\\', '/'); Ensure(up); AssetDatabase.CreateFolder(up, Path.GetFileName(f)); }
Ensure(toFolder);
foreach (var path in list)
{
    var problem = AssetDatabase.MoveAsset(path, toFolder + "/" + Path.GetFileName(path));
    if (string.IsNullOrEmpty(problem)) moved++; else failed.Add(path + ": " + problem);
}
return new { success = failed.Count == 0, fromFolder, toFolder, moved, failed };
```
