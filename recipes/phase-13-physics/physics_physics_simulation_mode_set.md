---
name: physics_physics_simulation_mode_set
old_tool: physics_physics_simulation_mode_set
request_type: physicsPhysicsSimulationModeSet
description: "Read or set when physics is simulated."
category: phase-13-physics
tags: [physics, project-settings, simulation]
params:
  - {name: mode, type: string, required: false, desc: "FixedUpdate, Update or Script; omit to only read it"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
// alias: HandlePhysicsPhysicsSimulationModeSet delegates to HandlePhysicsSimulationModeSet in legacy code
// --- injected helper shims (from Phase20RealHandler.cs) ---
Dictionary<string, object> Args() { try { return args.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>(); } catch { return new Dictionary<string, object>(); } }
float GetF(Dictionary<string, object> a, string k, float def = 0) { var s = GetS(a, k); if (s != null && float.TryParse(s, out var f)) return f; return def; }
string GetS(Dictionary<string, object> a, string k) { if (a != null && a.TryGetValue(k, out var v) && v != null) return v.ToString(); return null; }
// --- end shims ---
try { var a = Args(); var mode = GetS(a, "mode"); if (mode != null) { if (!Enum.TryParse<SimulationMode>(mode, out var sm)) return new { success = false, error = "mode: FixedUpdate, Update or Script" }; Physics.simulationMode = sm; } return new { success = true, simulationMode = Physics.simulationMode.ToString() }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
