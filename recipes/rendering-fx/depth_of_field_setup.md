---
name: depth_of_field_setup
old_tool: depth_of_field_setup
request_type: depthOfFieldSetup
description: "Blur what is nearer or farther than a distance, in a post-processing profile. For the Post Processing package, which VRChat worlds use on PC, and for URP and HDRP."
category: rendering-fx
tags: [unity, postprocessing, depth-of-field, blur, volume]
params:
  - {name: focusDistance, type: number, required: true, desc: "Distance in metres that stays sharp"}
  - {name: aperture, type: number, required: false, desc: "1 to 32; a small number blurs more"}
  - {name: focalLength, type: number, required: false, desc: "1 to 300 millimetres; a big number blurs more"}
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
string Space(ScriptableObject profile) // where the settings live: Post Processing, URP or HDRP
{
    if (profile.GetType().Name == "PostProcessProfile") return "UnityEngine.Rendering.PostProcessing.";
    var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline; bool hd = pipeline != null ? pipeline.GetType().Name.StartsWith("HD") : T("UnityEngine.Rendering.Universal.ColorAdjustments") == null;
    return hd ? "UnityEngine.Rendering.HighDefinition." : "UnityEngine.Rendering.Universal.";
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
if (args["focusDistance"] == null) return new { success = false, error = "focusDistance required, in metres" };
var limits = new Dictionary<string, (float min, float max)> { ["focusDistance"] = (0.1f, 10000), ["aperture"] = (1, 32), ["focalLength"] = (1, 300) }; var wanted = limits.Keys.Where(k => args[k] != null).ToDictionary(k => k, k => (float)args[k]);
var outside = wanted.Where(w => w.Value < limits[w.Key].min || w.Value > limits[w.Key].max).Select(w => w.Key + " goes from " + limits[w.Key].min + " to " + limits[w.Key].max).ToArray(); if (outside.Length > 0) return new { success = false, error = string.Join("; ", outside) };
var profile = Profile((string)args["profilePath"]); string kind = profile == null ? null : profile.GetType().Name;
if (kind != "PostProcessProfile" && kind != "VolumeProfile") return new { success = false, error = "profilePath required: a profile of the Post Processing package, or a Volume Profile of URP or HDRP; or select an object whose volume has one" };
string space = Space(profile); var effect = Effect(profile, space + "DepthOfField"); var elsewhere = wanted.Keys.Where(k => effect.FindProperty(k) == null).ToArray();
foreach (var w in wanted.Where(w => !elsewhere.Contains(w.Key))) Set(effect, w.Key, v => v.floatValue = w.Value);
if (space.EndsWith("Universal.")) Set(effect, "mode", v => v.enumValueIndex = 2); // Bokeh
if (space.EndsWith("HighDefinition.")) Set(effect, "focusMode", v => v.enumValueIndex = 1); // Use Physical Camera
Save(profile, effect);
return new { success = true, profile = AssetDatabase.GetAssetPath(profile), set = wanted.Keys.Except(elsewhere).ToArray(), warning = elsewhere.Length > 0 ? "HDRP takes " + string.Join(" and ", elsewhere) + " from the camera, not from the profile" : null };
```
