---
name: unity_yaml_repair
old_tool: unity_yaml_repair
request_type: unityYamlRepair
description: "Find what is broken in a prefab, scene or asset file: lost scripts and references to files that are not in the project, with their lines. repair: true removes the lost scripts from a prefab, after a backup."
category: asset-repair
tags: [unity, yaml, repair, broken-refs, missing-script]
params:
  - {name: filePath, type: string, required: true, desc: "e.g. Assets/Avatars/Milk.prefab"}
  - {name: repair, type: boolean, required: false, desc: "Prefabs only: true = remove the scripts that are lost; default false = only report"}
kind: recipe
sync: sync
requires: []
qa: review
---
```csharp
// requires-using: System.Text.RegularExpressions

string filePath = (string)args["filePath"]; bool repair = (bool?)args["repair"] ?? false;
if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return new { success = false, error = "filePath required: a prefab, scene or asset of this project" };
var lines = File.ReadAllLines(filePath); if (lines.Length == 0 || !lines[0].StartsWith("%YAML")) return new { success = false, error = "this file is not in Unity's text format, so it cannot be read here" };
bool There(string path)
{
    if (string.IsNullOrEmpty(path)) return false;
    if (!path.StartsWith("Assets/") && !path.StartsWith("Packages/")) return true;
    // Unity can remember deleted files. Package paths may refer to the package cache.
    string file = FileUtil.GetPhysicalPath(path);
    return File.Exists(file) || Directory.Exists(file);
}
var known = new Dictionary<string, bool>(); var lost = new List<(string guid, int line, string text)>(); int noScript = 0;
for (int i = 0; i < lines.Length; i++)
{
    if (Regex.IsMatch(lines[i], @"^\s*m_Script: \{fileID: 0\}")) noScript++;
    foreach (Match m in Regex.Matches(lines[i], "guid: ([0-9a-f]{32})")) { string g = m.Groups[1].Value; if (!known.TryGetValue(g, out bool ok)) known[g] = ok = g.Trim('0') == "" || There(AssetDatabase.GUIDToAssetPath(g)); if (!ok) lost.Add((g, i + 1, lines[i].Trim())); }
}
var missing = lost.GroupBy(x => x.guid).Select(g => new { guid = g.Key, uses = g.Count(), isScript = g.Any(x => x.text.StartsWith("m_Script:")), isPrefab = g.Any(x => x.text.StartsWith("m_SourcePrefab:")), firstLine = g.First().line, text = g.First().text.Length > 160 ? g.First().text.Substring(0, 160) : g.First().text }).OrderByDescending(x => x.uses).ToArray();
int removed = 0; string backup = null;
if (repair)
{
    if (!filePath.EndsWith(".prefab")) return new { success = false, error = "repair works on prefabs. For a scene: open it, then GameObjectUtility.RemoveMonoBehavioursWithMissingScript on each object", missing };
    var root = PrefabUtility.LoadPrefabContents(filePath);
    try
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) removed += GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
        if (removed > 0) { backup = "UnityMcpBackup/" + Path.GetFileNameWithoutExtension(filePath) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".prefab"; Directory.CreateDirectory("UnityMcpBackup"); File.Copy(filePath, backup); PrefabUtility.SaveAsPrefabAsset(root, filePath); }
    }
    finally { PrefabUtility.UnloadPrefabContents(root); }
}
return new { success = true, filePath, ok = missing.Length + noScript == 0, scriptsWithoutReference = noScript, missingFiles = missing.Length, missing = missing.Take(50).ToArray(), removedScripts = removed, backup, hint = missing.Length > 0 ? "A missing guid often belongs to a package or shader that is not imported yet: import it before you remove anything." : null };
```
