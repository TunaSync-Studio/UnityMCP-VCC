---
name: bake_status_verify
old_tool: bake_status_verify
request_type: bakeStatusVerify
description: "Bake the lighting of the open scenes (lightmaps and light probes) and wait until it is finished, or only say whether they are baked: running, baked or not baked, with the lightmaps and their time. Scenes that use Bakery are only looked at."
category: lighting
tags: [bake, lightmap, lighting, status, wait, bakery]
params:
  - {name: bake, type: boolean, required: false, desc: "true = start a bake with Unity's baker, if none is running; default false = only look"}
  - {name: waitSeconds, type: number, required: false, desc: "How long to wait for a running bake, default 45 with bake, else 0; the call gets that much time by itself. If it takes longer, ask again with waitSeconds alone"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
bool bake = (bool?)args["bake"] ?? false; double wait = (double?)args["waitSeconds"] ?? (bake ? 45 : 0);
bool bakery = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("ftLightmapsStorage")).FirstOrDefault(t => t != null) is Type storage && UnityEngine.Object.FindFirstObjectByType(storage, FindObjectsInactive.Include) != null;
var started = DateTime.Now;
if (bake && !Lightmapping.isRunning)
{
    bool unsaved = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Any(s => s.isLoaded && !s.isSubScene && s.path == "");
    string no = EditorApplication.isPlayingOrWillChangePlaymode ? "play mode is running" : bakery ? "this scene was baked with Bakery, start it in Bakery's window" : unsaved ? "save the scene first, the lightmaps go into a folder next to it"
        : Lightmapping.TryGetLightingSettings(out var settings) && !settings.bakedGI ? "Baked Global Illumination is off, lightmap_settings_set turns it on" : null;
    if (no != null || !Lightmapping.BakeAsync()) return new { success = false, error = "no bake was started: " + (no ?? "Unity refused it") };
}
var clock = System.Diagnostics.Stopwatch.StartNew(); while (Lightmapping.isRunning && clock.Elapsed.TotalSeconds < wait) await Task.Delay(500);
var maps = LightmapSettings.lightmaps.Select(l => AssetDatabase.GetAssetPath(l.lightmapColor)).Where(p => !string.IsNullOrEmpty(p)).ToArray();
int probes = LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0; string data = Lightmapping.lightingDataAsset != null ? AssetDatabase.GetAssetPath(Lightmapping.lightingDataAsset) : null;
DateTime Newest(IEnumerable<string> files) => files.Where(File.Exists).Select(File.GetLastWriteTime).DefaultIfEmpty().Max();
var newest = Newest(maps); bool stopped = bake && !Lightmapping.isRunning && Newest(maps.Append(data)) < started;
string verdict = Lightmapping.isRunning ? "running" : !stopped && (maps.Length > 0 || probes > 0) ? "baked" : "not baked";
int objects = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Count(r => (GameObjectUtility.GetStaticEditorFlags(r.gameObject) & StaticEditorFlags.ContributeGI) != 0), lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.lightmapBakeType != LightmapBakeType.Realtime);
return new { success = true, verdict, progress = Lightmapping.isRunning ? Math.Round(Lightmapping.buildProgress, 2) : (double?)null, waitedSeconds = wait > 0 ? Math.Round(clock.Elapsed.TotalSeconds, 1) : (double?)null, objectsThatTakePart = objects, lightsThatTakePart = lights,
    lightmapCount = maps.Length, lightmaps = maps.Take(20).ToArray(), newestLightmap = maps.Length > 0 ? newest.ToString("yyyy-MM-dd HH:mm:ss") : null, lightProbes = probes, lightingData = data, usesBakery = bakery,
    note = verdict == "running" ? "Not finished: ask again with waitSeconds, without bake." : objects == 0 && !bakery ? "No object is marked Contribute Global Illumination (Static in the Inspector), so none gets a lightmap." : stopped ? "The bake ended without a result: it was cancelled or failed, get_logs says why." + (maps.Length > 0 || probes > 0 ? " The scene keeps its older light." : "") : lights == 0 && !bakery ? "Every light is Realtime: a bake holds only the light of the sky and of emissive materials." : verdict == "baked" && !bake ? "Compare the time with your last bake: after a cancelled bake the scene keeps the old lightmaps." : null };
```
