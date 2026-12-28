---
name: physics_sleep_threshold_set
old_tool: physics_sleep_threshold_set
request_type: physicsSleepThresholdSet
description: "Set the project's sleep threshold: bodies with less energy come to rest."
category: phase-13-physics
tags: [physics, project-settings, sleep]
params:
  - {name: value, type: number, required: false, desc: "default 0.005, as in a new project"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
// --- injected helper shims (from Phase20RealHandler.cs) ---
Dictionary<string, object> Args() { try { return args.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>(); } catch { return new Dictionary<string, object>(); } }
float GetF(Dictionary<string, object> a, string k, float def = 0) { var s = GetS(a, k); if (s != null && float.TryParse(s, out var f)) return f; return def; }
string GetS(Dictionary<string, object> a, string k) { if (a != null && a.TryGetValue(k, out var v) && v != null) return v.ToString(); return null; }
// --- end shims ---
try { var a = Args(); Physics.sleepThreshold = GetF(a, "value", 0.005f); return new { success = true, sleepThreshold = Physics.sleepThreshold }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
