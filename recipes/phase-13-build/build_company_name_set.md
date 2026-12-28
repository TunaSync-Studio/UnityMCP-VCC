---
name: build_company_name_set
old_tool: build_company_name_set
request_type: buildCompanyNameSet
description: "Read or set the company name in the Player Settings."
category: phase-13-build
tags: [build, player-settings, company]
params:
  - {name: value, type: string, required: false, desc: "omit to only read it"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
// --- injected helper shims (from Phase20RealHandler.cs) ---
Dictionary<string, object> Args() { try { return args.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>(); } catch { return new Dictionary<string, object>(); } }
string GetS(Dictionary<string, object> a, string k) { if (a != null && a.TryGetValue(k, out var v) && v != null) return v.ToString(); return null; }
// --- end shims ---
try { var a = Args(); var v = GetS(a, "value"); if (!string.IsNullOrEmpty(v)) PlayerSettings.companyName = v; return new { success = true, companyName = PlayerSettings.companyName }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
