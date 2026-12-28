---
name: vrcft_facial_setup
old_tool: vrcft_facial_setup
request_type: vrcftFacialSetup
description: "See whether a mesh of an avatar has the 52 ARKit blend shapes that face tracking uses. Checks every mesh, takes upper and lower case and the endings _L/_R for Left/Right as the same, and lists what the best one lacks."
category: vrchat-avatar
tags: [vrchat, vrcft, facetracking]
params:
  - {name: avatarName, type: string, required: false, desc: "Name or path of an active object: an avatar, or only an outfit; empty = the selected object"}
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
var avatar = Resolve((string)args["avatarName"]);
if (avatar == null) return new { success = false, error = "avatarName required, or select an object" };
var arkit = ("browDownLeft browDownRight browInnerUp browOuterUpLeft browOuterUpRight cheekPuff cheekSquintLeft cheekSquintRight eyeBlinkLeft eyeBlinkRight eyeLookDownLeft eyeLookDownRight eyeLookInLeft eyeLookInRight eyeLookOutLeft eyeLookOutRight eyeLookUpLeft eyeLookUpRight eyeSquintLeft eyeSquintRight eyeWideLeft eyeWideRight jawForward jawLeft jawOpen jawRight mouthClose mouthDimpleLeft mouthDimpleRight mouthFrownLeft mouthFrownRight mouthFunnel mouthLeft "
    + "mouthLowerDownLeft mouthLowerDownRight mouthPressLeft mouthPressRight mouthPucker mouthRight mouthRollLower mouthRollUpper mouthShrugLower mouthShrugUpper mouthSmileLeft mouthSmileRight mouthStretchLeft mouthStretchRight mouthUpperUpLeft mouthUpperUpRight noseSneerLeft noseSneerRight tongueOut").Split(' ');
string Plain(string s) { s = s.Substring(s.LastIndexOf('.') + 1).ToLowerInvariant(); s = System.Text.RegularExpressions.Regex.Replace(s, "_l$", "left"); s = System.Text.RegularExpressions.Regex.Replace(s, "_r$", "right"); return s.Replace("_", ""); }
var meshes = avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.sharedMesh != null && s.sharedMesh.blendShapeCount > 0)
    .Select(s => { var names = new HashSet<string>(Enumerable.Range(0, s.sharedMesh.blendShapeCount).Select(i => Plain(s.sharedMesh.GetBlendShapeName(i)))); return new { mesh = s.name, blendShapes = s.sharedMesh.blendShapeCount, found = arkit.Count(n => names.Contains(Plain(n))), missing = arkit.Where(n => !names.Contains(Plain(n))).ToArray() }; }).OrderByDescending(m => m.found).ToList();
if (meshes.Count == 0) return new { success = false, error = "no mesh with blend shapes below " + avatar.name };
return new { success = true, avatar = avatar.name, complete = meshes[0].found == arkit.Length, best = meshes[0], others = meshes.Skip(1).Where(m => m.found > 0).Select(m => new { m.mesh, m.found }).ToArray(), note = "Face tracking also needs the parameters and animations of a VRCFaceTracking template, usually added with Modular Avatar or VRCFury." };
```
