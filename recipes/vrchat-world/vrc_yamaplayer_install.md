---
name: vrc_yamaplayer_install
old_tool: vrc_yamaplayer_install
request_type: vrcYamaPlayerInstall
description: "Put YamaPlayer, a video player for worlds, into the scene, at the place, turned and as wide as you say. Needs its VPM package net.kwxxw.yama-stream."
category: vrchat-world
tags: [vrchat, world, yamaplayer, video, video-player, youtube]
params:
  - {name: noScreen, type: boolean, required: false, desc: "true = the variant without its own screen; default false"}
  - {name: prefabPath, type: string, required: false, desc: "Another YamaPlayer prefab, e.g. a copy of your own"}
  - {name: position, type: array, required: false, desc: "[x, y, z] of the middle of the screen; empty = the middle of the scene, above the floor"}
  - {name: rotationY, type: number, required: false, desc: "Turn in degrees; at 0 the screen is watched from the -Z side, at 90 from the -X side, default 0"}
  - {name: width, type: number, required: false, desc: "Width of the screen in meters, default 2.66 as it is made"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Vector3? Point(string key)
{
    var p = args[key]; if (p == null || p.Type == JTokenType.Null) return null;
    if (!(p is JArray a) || a.Count != 3) throw new ArgumentException(key + " must be [x, y, z]");
    return new Vector3((float)a[0], (float)a[1], (float)a[2]);
}
double[] Say(Vector3 v) => new[] { Math.Round(v.x, 2), Math.Round(v.y, 2), Math.Round(v.z, 2) };
bool noScreen = (bool?)args["noScreen"] ?? false; bool Fits(string p) => p.StartsWith("Packages/net.kwxxw.yama-stream/") && p.EndsWith(noScreen ? "/YamaPlayer(NoScreen).prefab" : "/YamaPlayer.prefab"); const string Missing = "YamaPlayer is not in this project: add the package net.kwxxw.yama-stream";
var candidates = AssetDatabase.FindAssets("t:Prefab").Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(Fits).OrderBy(p => p.Length).ToArray(); string prefabPath = (string)args["prefabPath"];
if (string.IsNullOrEmpty(prefabPath)) { if (candidates.Length == 1) prefabPath = candidates[0]; else return new { success = false, error = candidates.Length == 0 ? Missing : "several prefabs fit, give one of them as prefabPath", candidates }; }
var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath); if (prefab == null) return new { success = false, error = "prefabPath: no prefab at '" + prefabPath + "'", candidates };
var there = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject) == prefabPath);
Vector3? at = Point("position"); float turn = (float?)args["rotationY"] ?? 0; float? width = (float?)args["width"]; if (width <= 0) return new { success = false, error = "width: meters, more than 0" };
var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab); Undo.RegisterCreatedObjectUndo(instance, "MCP YamaPlayer"); var t = instance.transform; t.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
Bounds? Screen() { Bounds? all = null; foreach (var r in instance.GetComponentsInChildren<Renderer>()) if (r.enabled) { var b = r.bounds; if (all is Bounds a) b.Encapsulate(a); all = b; } return all; }
if (width != null && Screen()?.size.x > 0) t.localScale *= width.Value / Screen().Value.size.x;
var size = Screen()?.size; t.SetPositionAndRotation(at ?? (size == null ? Vector3.zero : new Vector3(0, 0.7f + size.Value.y / 2, 0)), Quaternion.Euler(0, turn, 0));
return new { success = true, prefabPath, instance = instance.name, position = Say(t.position), screenWidth = size == null ? (double?)null : Math.Round(size.Value.x, 2), screenHeight = size == null ? (double?)null : Math.Round(size.Value.y, 2), watchedFrom = size == null ? null : Say(-t.forward), warning = there != null ? "the scene had this player already (" + there.name + "), now there are two" : null };
```
