---
name: color_grading_apply
old_tool: color_grading_apply
request_type: colorGradingApply
description: "Change the colours of a post-processing profile: exposure, contrast, saturation, hue, colour filter, white balance. For the Post Processing package, which VRChat worlds use on PC (Android has no post-processing), and for URP and HDRP."
category: rendering-fx
tags: [postprocessing, color, exposure, contrast, saturation, volume]
params:
  - {name: profilePath, type: string, required: false, desc: "Asset path of the profile; empty = the profile of the volume on the selected object"}
  - {name: exposure, type: number, required: false, desc: "Brighter or darker, in stops; 0 = as it is"}
  - {name: contrast, type: number, required: false, desc: "-100 to 100"}
  - {name: saturation, type: number, required: false, desc: "-100 (grey) to 100"}
  - {name: hueShift, type: number, required: false, desc: "-180 to 180 degrees"}
  - {name: temperature, type: number, required: false, desc: "-100 (cold) to 100 (warm)"}
  - {name: tint, type: number, required: false, desc: "-100 (green) to 100 (magenta)"}
  - {name: colorFilter, type: string, required: false, desc: "Colour that everything is multiplied with, like #FFE8D0"}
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
var limits = new Dictionary<string, float> { ["exposure"] = 20, ["contrast"] = 100, ["saturation"] = 100, ["hueShift"] = 180, ["temperature"] = 100, ["tint"] = 100 };
var wanted = limits.Keys.Where(k => args[k] != null).ToDictionary(k => k, k => (float)args[k]); string filter = (string)args["colorFilter"]; var colour = Color.white;
if (wanted.Count == 0 && filter == null) return new { success = false, error = "give at least one of: " + string.Join(", ", limits.Keys) + ", colorFilter" };
var outside = wanted.Where(w => Mathf.Abs(w.Value) > limits[w.Key]).Select(w => w.Key + " goes from -" + limits[w.Key] + " to " + limits[w.Key]).ToArray(); if (outside.Length > 0) return new { success = false, error = string.Join("; ", outside) };
if (filter != null && !ColorUtility.TryParseHtmlString(filter, out colour)) return new { success = false, error = "colorFilter: a colour like #FFE8D0" };
var profile = Profile((string)args["profilePath"]); string kind = profile == null ? null : profile.GetType().Name;
if (kind != "PostProcessProfile" && kind != "VolumeProfile") return new { success = false, error = "profilePath required: a profile of the Post Processing package, or a Volume Profile of URP or HDRP; or select an object whose volume has one" };
bool stack = kind == "PostProcessProfile"; string space = Space(profile);
var main = stack || filter != null || wanted.Keys.Any(k => k != "temperature" && k != "tint") ? Effect(profile, space + (stack ? "ColorGrading" : "ColorAdjustments")) : null;
var white = stack ? main : wanted.ContainsKey("temperature") || wanted.ContainsKey("tint") ? Effect(profile, space + "WhiteBalance") : null;
foreach (var w in wanted) Set(w.Key == "temperature" || w.Key == "tint" ? white : main, w.Key == "exposure" ? "postExposure" : w.Key, v => v.floatValue = w.Value);
if (filter != null) Set(main, "colorFilter", v => v.colorValue = colour);
Save(profile, main, white);
bool low = stack && wanted.ContainsKey("exposure") && main.FindProperty("gradingMode.value").enumValueIndex == 0;
return new { success = true, profile = AssetDatabase.GetAssetPath(profile), set = wanted.Keys.Concat(filter != null ? new[] { "colorFilter" } : new string[0]).ToArray(), warning = low ? "the grading mode of this profile is Low Definition Range, where exposure does nothing" : null };
```
