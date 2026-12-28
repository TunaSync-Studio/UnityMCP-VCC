---
name: vrc_world_audio_setup
old_tool: vrc_world_audio_setup
request_type: vrcWorldAudioSetup
description: "Look for AudioSources without the VRCSpatialAudioSource that the SDK asks for, or add it with the values the SDK itself uses: 10 dB gain, silent after 80 m in worlds and 40 m on avatars; 2D music stays 2D."
category: vrchat-audio
tags: [vrchat, world, audio, spatial, sound]
params:
  - {name: action, type: string, required: false, desc: "enum: report|set - default report"}
  - {name: rootName, type: string, required: false, desc: "Name or path of an active object to stay below; empty = all open scenes"}
  - {name: far, type: number, required: false, desc: "For set: meters until a 3D sound is silent; empty = 80, on avatars 40"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
GameObject Named(string n)
{
    if (string.IsNullOrEmpty(n)) return null;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = T("VRC.SDK3.Components.VRCSpatialAudioSource") ?? T("VRC.SDK3.Avatars.Components.VRCSpatialAudioSource"); string action = (string)args["action"] ?? "report", rootName = (string)args["rootName"]; float? far = (float?)args["far"];
if (type == null) return new { success = false, error = "the VRChat SDK is not in this project" };
if (action != "report" && action != "set") return new { success = false, error = "action: report or set" };
if (far <= 0f) return new { success = false, error = "far must be larger than 0" };
var root = Named(rootName);
var all = root != null ? root.GetComponentsInChildren<AudioSource>(true) : UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None); var bare = all.Where(a => a.GetComponent(type) == null).ToList();
object Read(AudioSource a) { var s = a.GetComponent(type); object F(string n) => s == null ? null : type.GetField(n).GetValue(s); return new { path = At(a.transform), a.spatialBlend, hasComponent = s != null, spatialized = F("EnableSpatialization"), gain = F("Gain"), near = F("Near"), far = F("Far") }; }
if (action == "set")
    foreach (var a in bare)
    {
        var s = Undo.AddComponent(a.gameObject, type); bool in3D = a.GetCustomCurve(AudioSourceCurveType.SpatialBlend).keys.Any(k => k.value != 0f || k.inTangent != 0f), onAvatar = T("VRC.SDKBase.VRC_AvatarDescriptor") is Type d && a.GetComponentInParent(d, true) != null;
        foreach (var (n, v) in new (string, object)[] { ("Gain", 10f), ("Near", 0f), ("Far", far ?? (onAvatar ? 40f : 80f)), ("UseAudioSourceVolumeCurve", false), ("EnableSpatialization", in3D) }) type.GetField(n).SetValue(s, v);
    }
return new { success = true, action, audioSources = all.Length, withoutComponent = bare.Count, added = action == "set" ? bare.Count : 0, list = all.Select(Read).Take(100).ToArray() };
```
