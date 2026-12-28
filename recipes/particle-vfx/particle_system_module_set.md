---
name: particle_system_module_set
old_tool: particle_system_module_set
request_type: particleSystemModuleSet
description: "Read the main values of a ParticleSystem: how many, how long, how fast, and which modules are on. Only reads."
category: particle-vfx
tags: [unity, particle]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
var go = Resolve((string)args["targetName"]);
if (go == null) return new { success = false, error = "targetName required, or select an object" };
var ps = go.GetComponent<ParticleSystem>();
if (ps == null) return new { success = false, error = go.name + " has no ParticleSystem" };
object Curve(ParticleSystem.MinMaxCurve c) => c.mode == ParticleSystemCurveMode.Constant ? c.constant : c.mode == ParticleSystemCurveMode.TwoConstants ? new { min = c.constantMin, max = c.constantMax } : (object)new { mode = c.mode.ToString(), multiplier = c.curveMultiplier };
var main = ps.main; var modules = typeof(ParticleSystem).GetProperties().Where(p => p.Name != "main" && p.PropertyType.Name.EndsWith("Module") && p.PropertyType.GetProperty("enabled") != null).Where(p => (bool)p.PropertyType.GetProperty("enabled").GetValue(p.GetValue(ps))).Select(p => p.Name).ToArray();
return new { success = true, target = go.name, main.maxParticles, main.duration, main.loop, startLifetime = Curve(main.startLifetime), startSpeed = Curve(main.startSpeed), startSize = Curve(main.startSize), ratePerSecond = Curve(ps.emission.rateOverTime), bursts = ps.emission.burstCount, simulationSpace = main.simulationSpace.ToString(), modulesOn = modules, alive = ps.particleCount, ps.isPlaying };
```
