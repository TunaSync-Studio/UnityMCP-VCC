---
name: tonemap_setup
old_tool: tonemap_setup
request_type: tonemapSetup
description: "Set the tonemapper of a post-processing profile, which fits bright light into the range of the screen: none, neutral or aces. For the Post Processing package, which VRChat worlds use on PC, and for URP and HDRP."
category: rendering-fx
tags: [unity, postprocessing, tonemapping, volume]
params:
  - {name: mode, type: string, required: true, desc: "enum: none|neutral|aces - aces has more contrast and changes colours more"}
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
int mode = Array.IndexOf(new[] { "none", "neutral", "aces" }, ((string)args["mode"])?.ToLowerInvariant()); if (mode < 0) return new { success = false, error = "mode required: none, neutral or aces" };
var profile = Profile((string)args["profilePath"]); string kind = profile == null ? null : profile.GetType().Name;
if (kind != "PostProcessProfile" && kind != "VolumeProfile") return new { success = false, error = "profilePath required: a profile of the Post Processing package, or a Volume Profile of URP or HDRP; or select an object whose volume has one" };
bool stack = kind == "PostProcessProfile"; var effect = Effect(profile, Space(profile) + (stack ? "ColorGrading" : "Tonemapping"));
Set(effect, stack ? "tonemapper" : "mode", v => v.enumValueIndex = mode); Save(profile, effect);
bool low = stack && effect.FindProperty("gradingMode.value").enumValueIndex != 1;
return new { success = true, profile = AssetDatabase.GetAssetPath(profile), mode = (string)args["mode"], warning = low ? "the grading mode of this profile is not High Definition Range, so the tonemapper does nothing" : null };
```
