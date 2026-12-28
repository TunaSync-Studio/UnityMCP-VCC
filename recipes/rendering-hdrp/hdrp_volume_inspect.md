---
name: hdrp_volume_inspect
old_tool: hdrp_volume_inspect
request_type: hdrpVolumeInspect
description: "Read a post-processing profile: its effects and the values they set. For the Volume Profiles of HDRP and URP and for profiles of the Post Processing package."
category: rendering-hdrp
tags: [unity, postprocessing, volume, hdrp, urp]
params:
  - {name: profilePath, type: string, required: false, desc: "Asset path of the profile; empty = the profile of the volume on the selected object"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
ScriptableObject Profile(string path)
{
    if (!string.IsNullOrEmpty(path)) return AssetDatabase.LoadMainAssetAtPath(path) as ScriptableObject;
    var volume = Selection.activeGameObject == null ? null : Selection.activeGameObject.GetComponents<MonoBehaviour>().FirstOrDefault(c => c != null && (c.GetType().Name == "PostProcessVolume" || c.GetType().FullName == "UnityEngine.Rendering.Volume"));
    return volume == null ? null : new SerializedObject(volume).FindProperty("sharedProfile")?.objectReferenceValue as ScriptableObject;
}
var profile = Profile((string)args["profilePath"]); string kind = profile == null ? null : profile.GetType().Name;
if (kind != "PostProcessProfile" && kind != "VolumeProfile") return new { success = false, error = "profilePath required: a profile of the Post Processing package, or a Volume Profile of URP or HDRP; or select an object whose volume has one" };
object Read(object o, string name) => o?.GetType().GetProperty(name)?.GetValue(o) ?? o?.GetType().GetField(name)?.GetValue(o);
string Text(object v) => v is UnityEngine.Object u ? (u != null ? AssetDatabase.GetAssetPath(u) + " (" + u.name + ")" : "none") : v is IFormattable f ? f.ToString(null, System.Globalization.CultureInfo.InvariantCulture) : v?.ToString() ?? "none";
var so = new SerializedObject(profile); var list = so.FindProperty("settings") ?? so.FindProperty("components"); var effects = Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
return new { success = true, profile = AssetDatabase.GetAssetPath(profile), type = kind, lost = effects.Count(e => e == null), effects = effects.Where(e => e != null).Select(e => new { effect = e.GetType().Name, active = Read(e, "active"), set = e.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => (f.Name, value: f.GetValue(e))).Where(x => Read(x.value, "overrideState") is bool on && on).ToDictionary(x => x.Name, x => Text(Read(x.value, "value"))) }).ToArray() };
```
