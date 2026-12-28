---
name: vrc_avatar_proximity_audio
old_tool: vrc_avatar_proximity_audio
request_type: vrcAvatarProximityAudio
description: "Make a sound on an avatar that only people close by hear: adds an AudioSource and VRChat's VRCSpatialAudioSource if they are missing and sets where the sound ends."
category: vrchat-audio
tags: [vrchat, avatar, audio, spatial, sound]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: far, type: number, required: false, desc: "Meters until it is silent, default 5; VRChat allows up to 40 on avatars"}
  - {name: gain, type: number, required: false, desc: "Decibels, default 10, the most that avatars may use"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var go = Resolve((string)args["targetName"]);
if (go == null) return new { success = false, error = "targetName required, or select an object" };
var type = T("VRC.SDK3.Avatars.Components.VRCSpatialAudioSource"); float far = (float?)args["far"] ?? 5f, gain = (float?)args["gain"] ?? 10f;
if (type == null) return new { success = false, error = "the VRChat Avatars SDK is not in this project" };
if (far <= 0f || far > 40f || gain < 0f || gain > 10f) return new { success = false, error = "far: above 0 to 40 meters; gain: 0 to 10 decibels" };
var audio = go.GetComponent<AudioSource>(); if (audio == null) audio = Undo.AddComponent<AudioSource>(go); var spatial = go.GetComponent(type); if (spatial == null) spatial = Undo.AddComponent(go, type);
Undo.RecordObjects(new UnityEngine.Object[] { audio, spatial }, "MCP proximity audio"); audio.spatialBlend = 1f; audio.maxDistance = far;
foreach (var (n, v) in new (string, object)[] { ("Gain", gain), ("Near", 0f), ("Far", far), ("EnableSpatialization", true), ("UseAudioSourceVolumeCurve", false) }) type.GetField(n).SetValue(spatial, v);
return new { success = true, target = go.name, far, gain, clip = audio.clip != null ? audio.clip.name : null, warning = audio.clip == null ? "the AudioSource has no clip yet" : null };
```
