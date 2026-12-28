---
name: vrc_avatar_quest_port
old_tool: vrc_avatar_quest_port
request_type: vrcAvatarQuestPort
description: "Get an avatar ready for Quest, Android and iOS with VRCQuestTools: look whether it has the Avatar Converter Settings, add them, put the converted copy next to the avatar, to look at it without switching the build target, and take that away again. The PC avatar stays as it is."
category: vrchat-avatar
tags: [vrchat, quest, vrcquesttools, android, convert, mobile, preview]
params:
  - {name: avatarName, type: string, required: false, desc: "Name of the avatar's active object, or of any object in it; empty = the selected object"}
  - {name: addConverter, type: boolean, required: false, desc: "true = add the component when it is missing; default false = only look"}
  - {name: bake, type: boolean, required: false, desc: "true = build the avatar as for Android and put that copy into the scene, 2 m in front of the avatar; its files go to Assets/ZZZ_GeneratedAssets. Needs the converter. Takes minutes for large textures"}
  - {name: remove, type: string, required: false, desc: "enum: copy (what bake put into the scene, with its files)|all (the converter of the avatar, too)"}
kind: recipe
sync: job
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
var type = T("KRT.VRCQuestTools.Components.AvatarConverterSettings");
if (type == null) return new { success = false, error = "VRCQuestTools is not in this project; the tool vpm_manage adds it: com.github.kurotu.vrc-quest-tools" };
const string mark = " (mobile look)", generated = "Assets/ZZZ_GeneratedAssets/"; string remove = (string)args["remove"];
if (remove != null)
{
    if (remove != "copy" && remove != "all") return new { success = false, error = "remove: copy or all" };
    string of = avatar.name.EndsWith(mark, StringComparison.Ordinal) ? avatar.name.Substring(0, avatar.name.Length - mark.Length) : avatar.name; var settings = remove == "all" ? avatar.GetComponent(type) : null; bool converterRemoved = settings != null; if (converterRemoved) Undo.DestroyObjectImmediate(settings);
    var copies = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.parent == null && t.name == of + mark).Select(t => t.gameObject).ToArray();
    // Each bake has a folder of its own there.
    var files = EditorUtility.CollectDependencies(copies).Select(AssetDatabase.GetAssetPath).Where(p => p.StartsWith(generated, StringComparison.Ordinal)).Select(p => p.IndexOf('/', generated.Length) is int end && end > 0 ? p.Substring(0, end) : p).Distinct().ToArray();
    foreach (var c in copies) Undo.DestroyObjectImmediate(c); foreach (var f in files) AssetDatabase.MoveAssetToTrash(f);
    return new { success = true, avatar = of, copiesRemoved = copies.Length, filesInTheTrash = files, converterRemoved };
}
bool had = avatar.GetComponent(type) != null, add = !had && ((bool?)args["addConverter"] ?? false);
if (add) Undo.AddComponent(avatar, type);
GameObject copy = null;
if ((bool?)args["bake"] ?? false)
{
    if (!had && !add) return new { success = false, error = "the avatar has no Avatar Converter Settings yet: addConverter: true" };
    var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic; var util = T("KRT.VRCQuestTools.Ndmf.NdmfPluginUtility"); var run = util?.GetMethod("ManualBakeWithMobileSettings", flags) ?? util?.GetMethod("ManualBakeWithAndroidSettings", flags);
    if (run == null) return new { success = false, error = "bake needs NDMF in the project and a VRCQuestTools that works with it: update both" };
    try { copy = (GameObject)run.Invoke(null, new object[] { avatar }); } catch (System.Reflection.TargetInvocationException e) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw(); }
    if (copy == null) return new { success = false, error = "VRCQuestTools made no copy; the console says why (get_logs)" };
    copy.name = avatar.name + mark; Undo.RegisterCreatedObjectUndo(copy, "MCP Quest copy");
}
return new { success = true, avatar = avatar.name, present = had || add, added = add, copy = copy == null ? null : "/" + AnimationUtility.CalculateTransformPath(copy.transform, null),
    note = copy != null ? "Look at the copy: vrc_avatar_audit with it as avatar, check quest, and camera_capture. remove: copy takes it away again. The avatar itself is converted when it is built for Android: players there see it only after an upload of its own with Android as the build target (build_target_switch, then the tool vrc_upload)."
        : !had && !add ? "The avatar has no converter yet: addConverter: true adds it, together with bake: true it also makes the converted copy to look at."
        : "The avatar in the scene, and an audit of it, show the PC version: it is converted when it is built. bake: true makes the converted copy to look at. For the upload switch the build target to Android (build_target_switch), then use the tool vrc_upload." };
```
