---
name: lightmap_settings_set
old_tool: lightmap_settings_set
request_type: lightmapSettingsSet
description: "Read or set Baked and Realtime Global Illumination of the active scene. A Lighting Settings asset can belong to several scenes; its path is in the answer."
category: lighting
tags: [lightmap, gi, global-illumination, bake]
params:
  - {name: action, type: string, required: false, desc: "enum: report|set - default report"}
  - {name: bakedGI, type: boolean, required: false, desc: "Baked Global Illumination on or off; empty = unchanged"}
  - {name: realtimeGI, type: boolean, required: false, desc: "Realtime Global Illumination on or off; empty = unchanged"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
object Now() { bool has = Lightmapping.TryGetLightingSettings(out var s); return new { bakedGI = has && s.bakedGI, realtimeGI = has && s.realtimeGI, settings = has ? (AssetDatabase.GetAssetPath(s) is string p && p != "" ? p : "inside the scene") : "none, Unity's defaults" }; }
void SetGI(bool? baked, bool? realtime)
{
    if (!Lightmapping.TryGetLightingSettings(out var s)) Lightmapping.lightingSettings = s = new LightingSettings { name = "Lighting Settings" };
    Undo.RecordObject(s, "MCP lighting settings");
    if (baked != null) s.bakedGI = baked.Value; if (realtime != null) s.realtimeGI = realtime.Value;
    EditorUtility.SetDirty(s); EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
}
string action = (string)args["action"] ?? "report"; bool? baked = (bool?)args["bakedGI"], realtime = (bool?)args["realtimeGI"];
if (action != "report" && action != "set") return new { success = false, error = "action: report or set" };
var before = Now();
if (action == "report") return new { success = true, now = before };
if (baked == null && realtime == null) return new { success = false, error = "bakedGI or realtimeGI required for set" };
SetGI(baked, realtime);
return new { success = true, now = Now(), before };
```
