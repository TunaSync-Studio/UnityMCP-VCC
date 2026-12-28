---
name: pathtracer_safe_bake
old_tool: pathtracer_safe_bake
request_type: pathTracerSafeBake
description: "Get out of a lightmap bake that never ends: cancel it, and take Contribute Global Illumination away from the static meshes that are not readable, which the baker keeps retrying. Undo gives the flags back."
category: lighting
tags: [bake, lightmap, stuck, cancel]
params:
  - {name: cancelOnly, type: boolean, required: false, desc: "true = only cancel the bake; default false"}
  - {name: allMeshes, type: boolean, required: false, desc: "true = take the flag from every mesh and turn Baked and Realtime GI off; default false"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
object Now() { bool has = Lightmapping.TryGetLightingSettings(out var s); return new { bakedGI = has && s.bakedGI, realtimeGI = has && s.realtimeGI, settings = has ? (AssetDatabase.GetAssetPath(s) is string p && p != "" ? p : "inside the scene") : "none, Unity's defaults" }; }
void SetGI(bool? baked, bool? realtime)
{
    if (!Lightmapping.TryGetLightingSettings(out var s)) Lightmapping.lightingSettings = s = new LightingSettings { name = "Lighting Settings" };
    Undo.RecordObject(s, "MCP lighting settings");
    if (baked != null) s.bakedGI = baked.Value; if (realtime != null) s.realtimeGI = realtime.Value;
    EditorUtility.SetDirty(s); EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
}
bool cancelOnly = (bool?)args["cancelOnly"] ?? false, all = (bool?)args["allMeshes"] ?? false;
bool wasRunning = Lightmapping.isRunning; if (wasRunning) Lightmapping.Cancel();
var before = Now(); var changed = new List<string>();
if (!cancelOnly)
{
    foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            var filter = renderer.GetComponent<MeshFilter>(); var mesh = filter != null ? filter.sharedMesh : null;
            var flags = GameObjectUtility.GetStaticEditorFlags(renderer.gameObject); // on the GameObject, not on the renderer
            if ((flags & StaticEditorFlags.ContributeGI) == 0 || !all && (mesh == null || mesh.isReadable)) continue;
            Undo.RecordObject(renderer.gameObject, "MCP Contribute GI off");
            GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, flags & ~StaticEditorFlags.ContributeGI); changed.Add(At(renderer.transform));
        }
    if (all) SetGI(false, false);
}
return new { success = true, cancelled = wasRunning, flagRemoved = changed.Count, objects = changed.Take(50).ToArray(), globalIllumination = Now(), before };
```
