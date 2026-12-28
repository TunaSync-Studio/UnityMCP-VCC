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
string path = ((string)args["path"] ?? "").Replace('\\', '/').TrimEnd('/', '~'); bool restore = (bool?)args["restore"] ?? false;
if (!path.StartsWith("Assets/") || path.Contains("..")) return new { success = false, error = "path: a .cs file or a folder in Assets/. A package is updated or removed with vpm_manage" };
// Unity does not see files that end in ~. The .meta file goes along, so that the components in scenes and prefabs find their script again.
string from = restore ? ".cs~" : ".cs", to = restore ? ".cs" : ".cs~";
var files = (Directory.Exists(path) ? Directory.GetFiles(path, "*", SearchOption.AllDirectories) : new[] { restore ? path + "~" : path }).Select(f => f.Replace('\\', '/')).Where(f => f.EndsWith(from) && File.Exists(f)).ToArray();
if (files.Length == 0) return new { success = false, error = "there is no script " + (restore ? "to bring back " : "") + "at " + path };
string Other(string f) => f.Substring(0, f.Length - from.Length) + to;
var taken = files.Where(f => File.Exists(Other(f))).ToArray(); if (taken.Length > 0) return new { success = false, error = "nothing was changed, there already is " + string.Join(", ", taken.Select(Other)) };
var used = restore ? new string[0] : files.Select(f => AssetDatabase.LoadAssetAtPath<MonoScript>(f)?.GetClass()).Where(t => t != null && typeof(Component).IsAssignableFrom(t)).SelectMany(t => UnityEngine.Object.FindObjectsByType(t, FindObjectsInactive.Include, FindObjectsSortMode.None)).Select(c => ((Component)c).name + " (" + c.GetType().Name + ")").Distinct().ToArray();
foreach (var f in files)
{
    string meta = restore ? f.Substring(0, f.Length - 1) + ".meta~" : f + ".meta", newMeta = restore ? meta.TrimEnd('~') : meta + "~";
    if (File.Exists(newMeta)) File.Delete(newMeta);
    if (File.Exists(meta)) File.Move(meta, newMeta);
    File.Move(f, Other(f));
}
AssetDatabase.Refresh();
return new { success = true, restored = restore, files = files.Select(Other).Take(100).ToArray(), fileCount = files.Length, usedInOpenScenes = used.Take(50).ToArray(), note = used.Length > 0 ? "these components show as missing scripts until the script is back: do not remove them" : null, next = "Unity compiles now: unity_health_check {wait: compile_idle} says whether other scripts still have errors" };
```
