---
name: reflection_probe_setup
old_tool: reflection_probe_setup
request_type: reflectionProbeSetup
description: "List the reflection probes of the open scenes, or bake those of type Baked. The scene must be saved; the images go into the folder next to it."
category: lighting
tags: [unity, reflectionprobe]
params:
  - {name: action, type: string, required: false, desc: "enum: report|bake - default report"}
kind: recipe
sync: job
requires: []
qa: clean
---
```csharp
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
string action = (string)args["action"] ?? "report";
if (action != "report" && action != "bake") return new { success = false, error = "action: report or bake" };
var probes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None);
var failed = new List<string>(); int baked = 0;
if (action == "bake")
{
    var todo = probes.Where(p => p.isActiveAndEnabled && p.mode == UnityEngine.Rendering.ReflectionProbeMode.Baked).ToList();
    if (todo.Count == 0) return new { success = false, error = "no active reflection probe of type Baked in the open scenes" };
    if (todo.Any(p => string.IsNullOrEmpty(p.gameObject.scene.path))) return new { success = false, error = "save the scene first: the images go into the folder next to it" };
    foreach (var p in todo)
    {
        string file = AssetDatabase.GetAssetPath(p.bakedTexture);
        if (string.IsNullOrEmpty(file))
        {
            string scene = p.gameObject.scene.path, folder = Path.Combine(Path.GetDirectoryName(scene), Path.GetFileNameWithoutExtension(scene)).Replace('\\', '/');
            Directory.CreateDirectory(folder); int n = 0; do file = folder + "/ReflectionProbe-" + n++ + ".exr"; while (File.Exists(file));
        }
        if (Lightmapping.BakeReflectionProbe(p, file)) baked++; else failed.Add(At(p.transform));
    }
}
return new { success = failed.Count == 0, action, baked, failed, probes = probes.Select(p => new { path = At(p.transform), mode = p.mode.ToString(), p.resolution, active = p.isActiveAndEnabled, texture = p.texture != null ? AssetDatabase.GetAssetPath(p.texture) : null }).ToArray() };
```
