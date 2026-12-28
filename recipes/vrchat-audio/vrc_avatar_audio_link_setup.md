---
name: vrc_avatar_audio_link_setup
old_tool: vrc_avatar_audio_link_setup
request_type: vrcAvatarAudioLinkSetup
description: "Read whether AudioLink is in the project, its version, and where it is in the open scenes."
category: vrchat-audio
tags: [vrchat, audiolink, audio-reactive, music]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = T("AudioLink.AudioLink") ?? T("VRCAudioLink.AudioLink"); // the second one up to version 0.3
if (type == null) return new { success = true, installed = false };
var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(type.Assembly);
return new { success = true, installed = true, version = package != null ? package.version : null, inScene = UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>().Select(c => At(c.transform)).ToArray(), note = "Worlds need one AudioLink object that points to their AudioSource. Avatars only need shaders that read it." };
```
