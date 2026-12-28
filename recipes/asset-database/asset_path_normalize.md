---
name: asset_path_normalize
old_tool: asset_path_normalize
request_type: assetPathNormalize
description: "Turn a path (backslashes, absolute, doubled slashes or Assets/) into the form that AssetDatabase takes, like Assets/Models/a.fbx, and say whether the asset exists."
category: asset-database
tags: [unity, asset, path, normalize]
params:
  - {name: path, type: string, required: true, desc: "Path inside this project; without Assets/ or Packages/ in front it counts from Assets/"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

string input = (string)args["path"];
if (string.IsNullOrWhiteSpace(input)) return new { success = false, error = "path required" };
string s = input.Trim().Trim('"').Replace('\\', '/'), project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/').TrimEnd('/') + "/";
if (s.StartsWith(project, StringComparison.OrdinalIgnoreCase)) s = s.Substring(project.Length);
else if (s.StartsWith("//") || s.Length > 1 && s[1] == ':') return new { success = false, error = "outside of this project: " + input, project };
s = System.Text.RegularExpressions.Regex.Replace(s, "/+", "/").Trim('/');
while (s.StartsWith("Assets/Assets/", StringComparison.OrdinalIgnoreCase)) s = s.Substring(7);
if (!System.Text.RegularExpressions.Regex.IsMatch(s, "^(Assets|Packages|ProjectSettings)(/|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) s = "Assets/" + s;
var asset = AssetDatabase.LoadMainAssetAtPath(s);
if (asset != null) s = AssetDatabase.GetAssetPath(asset); // upper and lower case as in the project
return new { success = true, input, normalized = s, changed = input != s, exists = asset != null || AssetDatabase.IsValidFolder(s) };
```
