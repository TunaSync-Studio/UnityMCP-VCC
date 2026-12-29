---
name: scene_lighting_preset_apply
old_tool: scene_lighting_preset_apply
request_type: sceneLightingPresetApply
description: "Set the ambient light of the active scene: standard (from the skybox, Unity's default), vrchat-world (from the skybox, Baked GI on, Realtime GI off), vrchat-avatar (bright from above, for looking at an avatar) or cyber-dim (dark blue). Undo brings the old values back."
category: lighting
tags: [lighting, ambient, skybox, preset]
params:
  - {name: preset, type: string, required: true, desc: "enum: standard|vrchat-world|vrchat-avatar|cyber-dim"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
object Now() { bool has = Lightmapping.TryGetLightingSettings(out var s); return new { bakedGI = has && s.bakedGI, realtimeGI = has && s.realtimeGI, settings = has ? (AssetDatabase.GetAssetPath(s) is string p && p != "" ? p : "inside the scene") : "none, Unity's defaults" }; }
string changedSettings = null;
void SetGI(bool? baked, bool? realtime)
{
    if (!Lightmapping.TryGetLightingSettings(out var s)) Lightmapping.lightingSettings = s = new LightingSettings { name = "Lighting Settings" };
    else if ((baked != null && s.bakedGI != baked) || (realtime != null && s.realtimeGI != realtime)) changedSettings = AssetDatabase.GetAssetPath(s);
    Undo.RecordObject(s, "MCP lighting settings");
    if (baked != null) s.bakedGI = baked.Value; if (realtime != null) s.realtimeGI = realtime.Value;
    EditorUtility.SetDirty(s); EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
}
string preset = (string)args["preset"];
if (!new[] { "standard", "vrchat-world", "vrchat-avatar", "cyber-dim" }.Contains(preset)) return new { success = false, error = "preset required: standard, vrchat-world, vrchat-avatar or cyber-dim" };
object Ambient() => new { mode = RenderSettings.ambientMode.ToString(), sky = "#" + ColorUtility.ToHtmlStringRGB(RenderSettings.ambientSkyColor), equator = "#" + ColorUtility.ToHtmlStringRGB(RenderSettings.ambientEquatorColor), ground = "#" + ColorUtility.ToHtmlStringRGB(RenderSettings.ambientGroundColor), intensity = RenderSettings.ambientIntensity };
var before = Ambient();
Undo.RecordObject(Unsupported.GetSerializedAssetInterfaceSingleton("RenderSettings"), "MCP lighting preset");
if (preset == "vrchat-avatar")
{
    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
    RenderSettings.ambientSkyColor = Color.white; RenderSettings.ambientEquatorColor = new Color(0.75f, 0.75f, 0.75f); RenderSettings.ambientGroundColor = new Color(0.5f, 0.5f, 0.5f);
}
else if (preset == "cyber-dim") { RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.15f, 0.18f, 0.25f); }
else { RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox; RenderSettings.ambientIntensity = 1f; }
if (preset == "vrchat-world") SetGI(true, false);
EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
return new { success = true, preset, ambient = Ambient(), before, globalIllumination = Now(),
    warning = string.IsNullOrEmpty(changedSettings) ? null : "Changed " + changedSettings + ". Every other scene using this settings asset changes too." };
```
