---
name: vrc_view_position_set
old_tool: ""
request_type: ""
description: "Put the view point of an avatar (View Position, viewpoint, viewball) between its eyes, at the front of the face. The wearer sees from there, and VRChat takes its height as the eye height of the avatar."
category: vrchat-avatar
tags: [vrchat, avatar, viewpoint, view-position, eye, height, descriptor]
params:
  - {name: avatarName, type: string, required: false, desc: "Name of the avatar's active object, or of any object in it; empty = the selected object"}
  - {name: forwardCm, type: number, required: false, desc: "This much further to the front than the face, in cm; negative = further back. Default 0"}
  - {name: position, type: array, required: false, desc: "Exactly there instead: [x, y, z] in metres from the avatar's root, e.g. [0, 1.2, 0.08]"}
kind: recipe
sync: sync
requires: [vrcsdk]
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
var avatar = Avatar((string)args["avatarName"]); var root = avatar.transform; var descriptor = avatar.GetComponent(T("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor"));
object Field(object o, string n) => o?.GetType().GetField(n)?.GetValue(o);
Vector3 In(Vector3 world) => Quaternion.Inverse(root.rotation) * (world - root.position); // as the SDK counts it: metres from the root
var so = new SerializedObject(descriptor); var view = so.FindProperty("ViewPosition"); var before = view.vector3Value; Vector3 after; string how;
var given = args["position"] as Newtonsoft.Json.Linq.JArray;
if (given != null) { if (given.Count != 3) return new { success = false, error = "position: three numbers, [x, y, z] in metres" }; after = new Vector3((float)given[0], (float)given[1], (float)given[2]); how = "position"; }
else
{
    var animator = avatar.GetComponent<Animator>(); var look = Field(descriptor, "customEyeLookSettings");
    Transform Eye(HumanBodyBones bone, string field) { var t = animator != null && animator.isHuman ? animator.GetBoneTransform(bone) : null; return t != null ? t : Field(look, field) as Transform; }
    var left = Eye(HumanBodyBones.LeftEye, "leftEye"); var right = Eye(HumanBodyBones.RightEye, "rightEye");
    if (left == null || right == null) return new { success = false, error = "the avatar has no eye bones, neither in its rig nor in the descriptor's Eye Look. Look with camera_capture where the eyes are and give position", viewPosition = new[] { before.x, before.y, before.z } };
    Vector3 l = In(left.position), r = In(right.position), middle = (l + r) / 2; float apart = Mathf.Max(0.01f, (l - r).magnitude), reach = Mathf.Abs(middle.y) * 0.15f;
    // the face, not the hair in front of it
    var face = Field(descriptor, "VisemeSkinnedMesh") as SkinnedMeshRenderer; if (face == null) face = Field(look, "eyelidsSkinnedMesh") as SkinnedMeshRenderer; if (face == null) face = avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => new[] { "body", "face", "head" }.Contains(s.name.ToLowerInvariant()));
    float? front = null;
    if (face != null && face.sharedMesh != null)
    {
        var baked = new Mesh(); face.BakeMesh(baked, true); var skin = baked.vertices.Select(v => In(face.transform.TransformPoint(v))).Where(v => v.z > middle.z && v.z < middle.z + reach).ToArray(); UnityEngine.Object.DestroyImmediate(baked);
        foreach (float near in new[] { 0.15f, 0.3f, 0.5f }) { var there = skin.Where(v => Mathf.Abs(v.x - middle.x) < near * apart && Mathf.Abs(v.y - middle.y) < near * apart).ToArray(); if (there.Length > 0) { front = there.Max(v => v.z); break; } }
    }
    after = new Vector3(Mathf.Abs(middle.x) < 0.002f ? 0 : middle.x, middle.y, (front ?? middle.z + Mathf.Abs(middle.y) * 0.025f) + ((float?)args["forwardCm"] ?? 0f) / 100f);
    how = front != null ? "between the eye bones, at the front of " + face.name : "between the eye bones, and a little in front of them: the face was not found";
}
view.vector3Value = after; so.ApplyModifiedProperties();
double[] Metres(Vector3 v) => new[] { Math.Round(v.x, 3), Math.Round(v.y, 3), Math.Round(v.z, 3) };
return new { success = true, avatar = avatar.name, before = Metres(before), after = Metres(after), movedCm = Math.Round((after - before).magnitude * 100, 1), how, next = "save the scene. In Unity it is the small grey ball that Edit next to View Position shows" };
```
