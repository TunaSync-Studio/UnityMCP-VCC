---
name: script_switch_off
old_tool: ""
request_type: ""
description: "Take a C# script that does not compile, or all scripts of a folder, out of the project without deleting them; restore: true brings them back. One script with an error keeps every new script, component and package update from arriving."
category: asset-repair
tags: [script, compile, error, csharp, disable, broken]
params:
  - {name: path, type: string, required: true, desc: "A .cs file or a folder in Assets/, e.g. Assets/OldTools/Helper.cs"}
  - {name: restore, type: boolean, required: false, desc: "true = bring back what was switched off; default false"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string path = ((string)args["path"] ?? "").Replace('\\', '/').TrimEnd('/'); bool restore = (bool?)args["restore"] ?? false;
if (!path.StartsWith("Assets/") || path.Contains("..")) return new { success = false, error = "path: a .cs file or a folder in Assets/. A package is updated or removed with vpm_manage" };
// Unity does not see files that end in ~. The .meta file goes along, so that the components in scenes and prefabs find their script again.
string from = restore ? ".cs~" : ".cs", to = restore ? ".cs" : ".cs~";
var files = (Directory.Exists(path) ? Directory.GetFiles(path, "*", SearchOption.AllDirectories) : new[] { restore && !path.EndsWith(".cs~") ? path + "~" : path }).Select(f => f.Replace('\\', '/')).Where(f => f.EndsWith(from) && File.Exists(f)).ToArray();
if (files.Length == 0) return new { success = false, error = "there is no script " + (restore ? "to bring back " : "") + "at " + path };
string Other(string f) => f.Substring(0, f.Length - from.Length) + to;
string Meta(string f) => f.EndsWith("~") ? f.Substring(0, f.Length - 1) + ".meta~" : f + ".meta";
var taken = files.Select(Other).SelectMany(f => new[] { f, Meta(f) }).Where(p => File.Exists(p) || Directory.Exists(p)).ToArray();
if (taken.Length > 0) return new { success = false, error = "Nothing changed. Check these existing files first: " + string.Join(", ", taken) };
var used = restore ? new string[0] : files.Select(f => AssetDatabase.LoadAssetAtPath<MonoScript>(f)?.GetClass()).Where(t => t != null && typeof(Component).IsAssignableFrom(t)).SelectMany(t => UnityEngine.Object.FindObjectsByType(t, FindObjectsInactive.Include, FindObjectsSortMode.None)).Select(c => ((Component)c).name + " (" + c.GetType().Name + ")").Distinct().ToArray();
var moved = new Stack<(string source, string target)>();
void Move(string source, string target) { File.Move(source, target); moved.Push((source, target)); }
try
{
    foreach (var f in files)
    {
        Move(f, Other(f));
        if (File.Exists(Meta(f))) Move(Meta(f), Meta(Other(f)));
    }
}
catch (Exception e)
{
    var left = new List<string>();
    foreach (var pair in moved)
        try { File.Move(pair.target, pair.source); }
        catch (Exception) { left.Add(pair.target + " to " + pair.source); }
    return new { success = false, error = (left.Count == 0 ? "Nothing changed. Close any open files and retry." : "Some files could not be put back. Restore these first: " + string.Join(", ", left)) + " " + e.Message };
}
AssetDatabase.Refresh();
return new { success = true, restored = restore, files = files.Select(Other).Take(100).ToArray(), fileCount = files.Length, usedInOpenScenes = used.Take(50).ToArray(), note = used.Length > 0 ? "these components show as missing scripts until the script is back: do not remove them" : null, next = "Unity compiles now: unity_health_check {wait: compile_idle} says whether other scripts still have errors" };
```
