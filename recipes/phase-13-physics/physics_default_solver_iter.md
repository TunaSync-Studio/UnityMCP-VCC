---
name: physics_default_solver_iter
old_tool: physics_default_solver_iter
request_type: physicsDefaultSolverIter
description: "Set the project's default solver iterations: higher is more exact and slower."
category: phase-13-physics
tags: [physics, project-settings, solver]
params:
  - {name: value, type: integer, required: false, desc: "default 6, as in a new project"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
// --- injected helper shims (from Phase20RealHandler.cs) ---
Dictionary<string, object> Args() { try { return args.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>(); } catch { return new Dictionary<string, object>(); } }
int GetI(Dictionary<string, object> a, string k, int def = 0) { var s = GetS(a, k); if (s != null && int.TryParse(s, out var i)) return i; return def; }
string GetS(Dictionary<string, object> a, string k) { if (a != null && a.TryGetValue(k, out var v) && v != null) return v.ToString(); return null; }
// --- end shims ---
try { var a = Args(); Physics.defaultSolverIterations = GetI(a, "value", 6); return new { success = true, defaultSolverIterations = Physics.defaultSolverIterations }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
