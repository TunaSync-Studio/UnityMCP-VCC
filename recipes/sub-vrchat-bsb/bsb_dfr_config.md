---
name: bsb_dfr_config
old_tool: bsb_dfr_config
request_type: bsbDfrConfig
description: "See which parts for eye tracking with a Bigscreen Beyond 2e are on this PC: Bigscreen's driver in the Steam libraries and the OpenXR layer Quad-Views-Foveated. Only looks at files and the registry."
category: sub-vrchat-bsb
tags: [bsb, dfr, eyetracking]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: Microsoft.Win32

var steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string; var libraries = new List<string>(); if (steam != null) libraries.Add(steam);
var list = steam == null ? null : Path.Combine(steam, "steamapps", "libraryfolders.vdf"); if (list != null && File.Exists(list)) libraries.AddRange(System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(list), "\"path\"\\s+\"([^\"]+)\"").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value.Replace(@"\\", @"\")));
var driver = libraries.Select(l => Path.Combine(l, "steamapps", "common", "Bigscreen Beyond Driver")).FirstOrDefault(Directory.Exists);
string[] Layers(RegistryKey root) { using (var k = root.OpenSubKey(@"SOFTWARE\Khronos\OpenXR\1\ApiLayers\Implicit")) return k == null ? new string[0] : k.GetValueNames().Where(n => n.IndexOf("quad-views", StringComparison.OrdinalIgnoreCase) >= 0 && Convert.ToInt32(k.GetValue(n) ?? 0) == 0).ToArray(); }
var quadViews = Layers(Registry.LocalMachine).Concat(Layers(Registry.CurrentUser)).ToArray();
return new { success = true, steamFound = steam != null, driver, eyeTrackingInDriver = driver != null && Directory.Exists(Path.Combine(driver, "bin", "eyetracking")), quadViewsFoveated = quadViews, note = "Foveated rendering with eye tracking works only in OpenXR games that support quad views; VRChat uses its own settings." };
```
