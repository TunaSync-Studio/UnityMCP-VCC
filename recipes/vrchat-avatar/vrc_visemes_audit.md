---
name: vrc_visemes_audit
old_tool: vrc_visemes_audit
request_type: vrcVisemesAudit
description: "Check the lip sync of an avatar: each of the 15 visemes needs a blend shape that the chosen face mesh really has. Lists the visemes without one."
category: vrchat-avatar
tags: [vrchat, lipsync, visemes, audit]
params:
  - {name: avatarName, type: string, required: false, desc: "Name of the avatar's active object, or of any object in it; empty = the selected object"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
GameObject Avatar(string n)
{
    var type = T("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor"); if (type == null) throw new ArgumentException("the VRChat Avatars SDK is not in this project");
    var g = Selection.activeGameObject; if (string.IsNullOrEmpty(n) && g == null) throw new ArgumentException("avatarName required, or select the avatar");
    if (!string.IsNullOrEmpty(n))
    {
        var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
        if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
        if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
        g = same[0].t.gameObject;
    }
    var d = g.GetComponentInParent(type, true); if (d == null) throw new ArgumentException(g.name + " is not part of an avatar: there is no VRCAvatarDescriptor on it or above it"); return d.gameObject;
}
var avatar = Avatar((string)args["avatarName"]);
var d = avatar.GetComponent(T("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor")); object Get(string n) => d.GetType().GetField(n)?.GetValue(d);
string mode = Get("lipSync")?.ToString(); var face = Get("VisemeSkinnedMesh") as SkinnedMeshRenderer; var shapes = Get("VisemeBlendShapes") as string[] ?? new string[0];
if (mode != "VisemeBlendShape") return new { success = true, avatar = avatar.name, lipSyncMode = mode, ok = mode != "Default", note = mode == "Default" ? "no lip sync is set up; VRChat's usual one is Viseme Blend Shape" : "this mode uses no viseme blend shapes" };
if (face == null || face.sharedMesh == null) return new { success = true, avatar = avatar.name, lipSyncMode = mode, ok = false, problem = "no face mesh is assigned" };
var visemes = new[] { "sil", "PP", "FF", "TH", "DD", "kk", "CH", "SS", "nn", "RR", "aa", "E", "ih", "oh", "ou" }.Select((v, i) => new { viseme = v, blendShape = i < shapes.Length ? shapes[i] : null }).ToList();
var unassigned = visemes.Where(v => string.IsNullOrEmpty(v.blendShape) || v.blendShape == "-none-").Select(v => v.viseme).ToArray();
var missing = visemes.Where(v => !unassigned.Contains(v.viseme) && face.sharedMesh.GetBlendShapeIndex(v.blendShape) < 0).ToArray();
return new { success = true, avatar = avatar.name, lipSyncMode = mode, faceMesh = face.name, ok = unassigned.Length + missing.Length == 0, unassigned, notOnTheMesh = missing };
```
