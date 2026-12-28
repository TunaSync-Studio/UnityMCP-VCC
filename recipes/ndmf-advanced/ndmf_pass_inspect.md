---
name: ndmf_pass_inspect
old_tool: ndmf_pass_inspect
request_type: ndmfPassInspect
description: "Show what NDMF does when it builds an avatar: the installed plugins (Modular Avatar, Avatar Optimizer and others) and their steps in the order they run, phase by phase."
category: ndmf-advanced
tags: [vrchat, ndmf, plugin, pass, order, build]
params:
  - {name: phase, type: string, required: false, desc: "Only this phase, e.g. Transforming; empty = all"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
object Read(object o, string name) => o == null ? null : o.GetType().GetProperty(name, any)?.GetValue(o) ?? o.GetType().GetField(name, any)?.GetValue(o);
var export = T("nadena.dev.ndmf.ExportsPlugin"); if (export == null) return new { success = false, error = "NDMF is not in this project" };
var plugins = AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => a.GetCustomAttributes(export, false)).Select(a => (Type)Read(a, "PluginType")).Distinct().Select(t => { object p = null; try { p = Activator.CreateInstance(t, true); } catch { } return new { name = Read(p, "DisplayName") as string ?? t.Name, id = Read(p, "QualifiedName") as string ?? t.FullName }; }).OrderBy(p => p.name).ToArray();
string only = (string)args["phase"]; object[] phases = null; string note = null;
try // the order is worked out by an internal class of NDMF
{
    var resolver = T("nadena.dev.ndmf.PluginResolver") ?? throw new Exception("its class PluginResolver is not there");
    var make = resolver.GetConstructors(any).First(c => !c.IsStatic && c.GetParameters().All(p => p.IsOptional));
    phases = ((System.Collections.IEnumerable)Read(make.Invoke(make.GetParameters().Select(p => p.DefaultValue).ToArray()), "Passes")).Cast<object>().Select(x => (name: Read(x, "Item1").ToString(), steps: ((System.Collections.IEnumerable)Read(x, "Item2")).Cast<object>().Select(s => Read(Read(s, "Plugin"), "DisplayName") + ": " + Read(s, "Description")).ToArray()))
        .Where(x => string.IsNullOrEmpty(only) || string.Equals(x.name, only, StringComparison.OrdinalIgnoreCase)).Select(x => (object)new { phase = x.name, x.steps }).ToArray();
}
catch (Exception e) { note = "this version of NDMF does not tell the order (" + (e.InnerException ?? e).Message + "). Look at Tools > NDM Framework > Debug Tools"; }
if (phases != null && phases.Length == 0) return new { success = false, error = "no phase '" + only + "'; ndmf_phase_track lists them" };
return new { success = true, plugins, phases, note };
```
