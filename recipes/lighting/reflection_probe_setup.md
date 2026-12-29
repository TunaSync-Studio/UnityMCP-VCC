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
string action = (string)args["action"]; if (string.IsNullOrWhiteSpace(action)) action = "report";
if (action != "report" && action != "bake") return new { success = false, error = "action: report or bake" };
var probes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None);
var failed = new List<string>(); int baked = 0;
if (action == "bake")
{
    var todo = probes.Where(p => p.isActiveAndEnabled && p.mode == UnityEngine.Rendering.ReflectionProbeMode.Baked).ToList();
    if (todo.Count == 0) return new { success = false, error = "no active reflection probe of type Baked in the open scenes" };
    if (todo.Any(p => string.IsNullOrEmpty(p.gameObject.scene.path))) return new { success = false, error = "save the scene first: the images go into the folder next to it" };
    // Count before the first bake, including probes we leave alone. No one writes over a shared image.
    var paths = probes.ToDictionary(p => p, p => AssetDatabase.GetAssetPath(p.bakedTexture));
    var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    foreach (var path in paths.Values) if (!string.IsNullOrEmpty(path)) counts[path] = counts.TryGetValue(path, out var count) ? count + 1 : 1;
    foreach (var p in todo)
    {
        string file = paths[p];
        if (string.IsNullOrEmpty(file) || counts[file] > 1)
        {
            string scene = p.gameObject.scene.path, folder = Path.Combine(Path.GetDirectoryName(scene), Path.GetFileNameWithoutExtension(scene)).Replace('\\', '/');
            Directory.CreateDirectory(folder); int n = 0; do file = folder + "/ReflectionProbe-" + n++ + ".exr"; while (File.Exists(file) || counts.ContainsKey(file));
            counts[file] = 1;
        }
        Undo.RecordObject(p, "MCP reflection probe");
        if (!Lightmapping.BakeReflectionProbe(p, file)) { failed.Add(At(p.transform)); continue; }
        if (AssetDatabase.GetAssetPath(p.bakedTexture) != file)
        {
            var image = AssetDatabase.LoadAssetAtPath<Cubemap>(file);
            if (image == null) { failed.Add(At(p.transform)); continue; }
            p.bakedTexture = image;
        }
        baked++;
    }
}
var report = probes.Select(p => new { path = At(p.transform), mode = p.mode.ToString(), p.resolution, active = p.isActiveAndEnabled, texture = p.texture != null ? AssetDatabase.GetAssetPath(p.texture) : null }).ToArray();
if (failed.Count > 0) return new { success = false, error = "Some probes could not be baked. Check their textures and try again.", action, baked, failed, probes = report };
return new { success = true, action, baked, failed, probes = report };
```
