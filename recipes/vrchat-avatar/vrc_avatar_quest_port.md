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
  - {name: remove, type: string, required: false, desc: "enum: copy (previews made since the last script reload)|all (the converter too). Files stay because other avatars may use them."}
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
const string mark = " (mobile look)", key = "TunaSync.UnityMCP.QuestPreviews"; string remove = (string)args["remove"];
if (type == null && remove != "copy") return new { success = false, error = "VRCQuestTools is not in this project; the tool vpm_manage adds it: com.github.kurotu.vrc-quest-tools" };
// A name is not proof of ownership. Keep the actual instances across calls in this editor domain.
var previews = AppDomain.CurrentDomain.GetData(key) as Dictionary<GameObject, GameObject> ?? new Dictionary<GameObject, GameObject>();
if (!string.IsNullOrWhiteSpace(remove))
{
    if (remove != "copy" && remove != "all") return new { success = false, error = "remove: copy or all" };
    var source = previews.TryGetValue(avatar, out var original) && original != null ? original : avatar;
    var settings = remove == "all" ? source.GetComponent(type) : null; bool converterRemoved = settings != null;
    var copies = previews.Where(p => p.Value == source && p.Key != null && p.Key.transform.parent == null && p.Key.name == source.name + mark).Select(p => p.Key).ToArray();
    if (!converterRemoved && copies.Length == 0)
        return new { success = false, error = "No tracked preview found. Remove older copies by hand. No files were changed.", copiesRemoved = 0, filesInTheTrash = Array.Empty<string>(), converterRemoved };
    if (converterRemoved) Undo.DestroyObjectImmediate(settings);
    foreach (var c in copies) Undo.DestroyObjectImmediate(c);
    // Dependencies can belong to another avatar, even inside ZZZ_GeneratedAssets.
    return new { success = true, avatar = source.name, copiesRemoved = copies.Length, filesInTheTrash = Array.Empty<string>(), converterRemoved,
        note = (copies.Length == 0 ? "No tracked preview found. Remove older copies by hand. " : "") + "Generated files were kept. Other avatars may use them." };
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
    foreach (var gone in previews.Keys.Where(g => g == null).ToArray()) previews.Remove(gone);
    previews[copy] = avatar; AppDomain.CurrentDomain.SetData(key, previews);
}
return new { success = true, avatar = avatar.name, present = had || add, added = add, copy = copy == null ? null : "/" + AnimationUtility.CalculateTransformPath(copy.transform, null),
    note = copy != null ? "Look at the copy: vrc_avatar_audit with it as avatar, check quest, and camera_capture. remove: copy takes it away again. The avatar itself is converted when it is built for Android: players there see it only after an upload of its own with Android as the build target (build_target_switch, then the tool vrc_upload)."
        : !had && !add ? "The avatar has no converter yet: addConverter: true adds it, together with bake: true it also makes the converted copy to look at."
        : "The avatar in the scene, and an audit of it, show the PC version: it is converted when it is built. bake: true makes the converted copy to look at. For the upload switch the build target to Android (build_target_switch), then use the tool vrc_upload." };
```
