---
name: package_manager_install
old_tool: package_manager_install
request_type: packageManagerInstall
description: "Add a Unity package to the project with Unity's Package Manager, by its ID or git URL, and wait for the result. VRChat packages (SDK, Modular Avatar, ...) belong to the Creator Companion: use the tool vpm_manage for them."
category: package
tags: [unity, upm, package, install, add]
params:
  - {name: identifier, type: string, required: true, desc: "e.g. com.unity.postprocessing, com.unity.postprocessing@3.4.0 or a git URL"}
  - {name: waitSeconds, type: int, required: false, desc: "How long to wait, default 50; the call gets that much time by itself. Unity does nothing else meanwhile"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: System.Text.RegularExpressions, UnityEditor.PackageManager
string identifier = (string)args["identifier"]; if (string.IsNullOrEmpty(identifier)) return new { success = false, error = "identifier required, e.g. com.unity.postprocessing" };
if (Regex.IsMatch(identifier, @"^(com\.vrchat\.|nadena\.dev\.|com\.vrcfury\.)")) return new { success = false, error = "this package belongs to the Creator Companion; add it with the tool vpm_manage" };
int wait = Mathf.Clamp((int?)args["waitSeconds"] ?? 50, 1, 600); string id = identifier.Split('@')[0];
string before = id.Contains(":") ? null : UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/" + id)?.version;
var request = Client.Add(identifier); var clock = System.Diagnostics.Stopwatch.StartNew();
while (!request.IsCompleted && clock.Elapsed.TotalSeconds < wait) System.Threading.Thread.Sleep(50);
if (!request.IsCompleted) return new { success = false, error = "not finished after " + wait + " s; Unity goes on with it. Look for " + id + " in Packages/manifest.json in a while" };
if (request.Status != StatusCode.Success) return new { success = false, error = request.Error?.message ?? "Unity's Package Manager gave no reason" };
var p = request.Result;
return new { success = true, p.name, p.version, before, source = p.source.ToString(), next = "Unity loads it now: wait with unity_health_check {wait: compile_idle}" };
```
