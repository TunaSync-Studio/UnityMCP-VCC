---
name: hdrp_sky_setup
old_tool: hdrp_sky_setup
request_type: hdrpSkySetup
description: "Give an HDRP Volume Profile a sky: an HDR image all around, or a computed atmosphere. HDRP only; VRChat uses the built-in pipeline."
category: rendering-hdrp
tags: [unity, hdrp, sky, volume]
params:
  - {name: sky, type: string, required: false, desc: "enum: hdri|physical - default hdri"}
  - {name: cubemapPath, type: string, required: false, desc: "For hdri: an HDR image imported as a cube"}
  - {name: exposure, type: number, required: false, desc: "In stops; 0 = as it is"}
  - {name: profilePath, type: string, required: false, desc: "Asset path of the profile; empty = the profile of the volume on the selected object"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
ScriptableObject Profile(string path)
{
    if (!string.IsNullOrEmpty(path)) return AssetDatabase.LoadMainAssetAtPath(path) as ScriptableObject;
    var volume = Selection.activeGameObject == null ? null : Selection.activeGameObject.GetComponents<MonoBehaviour>().FirstOrDefault(c => c != null && (c.GetType().Name == "PostProcessVolume" || c.GetType().FullName == "UnityEngine.Rendering.Volume"));
    return volume == null ? null : new SerializedObject(volume).FindProperty("sharedProfile")?.objectReferenceValue as ScriptableObject;
}
SerializedObject Effect(ScriptableObject profile, string type) // the settings of this type in the profile; new ones when it has none
{
    var so = new SerializedObject(profile); var list = so.FindProperty("settings") ?? so.FindProperty("components");
    for (int i = 0; i < list.arraySize; i++) { var x = list.GetArrayElementAtIndex(i).objectReferenceValue; if (x != null && x.GetType().FullName == type) return new SerializedObject(x); }
    var made = ScriptableObject.CreateInstance(T(type)); made.name = made.GetType().Name; made.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
    AssetDatabase.AddObjectToAsset(made, profile); list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = made; so.ApplyModifiedProperties();
    return new SerializedObject(made);
}
void Set(SerializedObject effect, string field, Action<SerializedProperty> write)
{
    var p = effect.FindProperty(field); write(p.FindPropertyRelative("value") ?? p.FindPropertyRelative("m_Value")); (p.FindPropertyRelative("overrideState") ?? p.FindPropertyRelative("m_OverrideState")).boolValue = true;
}
void Save(ScriptableObject profile, params SerializedObject[] effects)
{
    foreach (var e in effects.Where(x => x != null).Distinct()) { if (e.FindProperty("enabled") != null) Set(e, "enabled", v => v.boolValue = true); e.FindProperty("active").boolValue = true; e.ApplyModifiedProperties(); }
    EditorUtility.SetDirty(profile); AssetDatabase.SaveAssetIfDirty(profile);
}
const string space = "UnityEngine.Rendering.HighDefinition."; if (T(space + "VisualEnvironment") == null) return new { success = false, error = "HDRP is not in this project" };
string sky = (string)args["sky"] ?? "hdri", image = (string)args["cubemapPath"]; if (sky != "hdri" && sky != "physical") return new { success = false, error = "sky: hdri or physical" };
var cube = string.IsNullOrEmpty(image) ? null : AssetDatabase.LoadAssetAtPath<Cubemap>(image); if (sky == "hdri" && cube == null) return new { success = false, error = "cubemapPath required for hdri: an image with Texture Shape Cube" };
var profile = Profile((string)args["profilePath"]); if (profile == null || profile.GetType().Name != "VolumeProfile") return new { success = false, error = "profilePath required: a Volume Profile, or select an object whose Volume has one" };
var environment = Effect(profile, space + "VisualEnvironment"); Set(environment, "skyType", v => v.intValue = sky == "hdri" ? 1 : 4); // the ids of HDRISky and PhysicallyBasedSky
var settings = Effect(profile, space + (sky == "hdri" ? "HDRISky" : "PhysicallyBasedSky")); if (sky == "hdri") Set(settings, "hdriSky", v => v.objectReferenceValue = cube);
if (args["exposure"] != null) Set(settings, "exposure", v => v.floatValue = (float)args["exposure"]);
Save(profile, environment, settings);
return new { success = true, profile = AssetDatabase.GetAssetPath(profile), sky, cubemap = cube != null ? image : null };
```
