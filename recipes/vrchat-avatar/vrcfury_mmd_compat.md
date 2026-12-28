---
name: vrcfury_mmd_compat
old_tool: vrcfury_mmd_compat
request_type: vrcfuryMMDCompat
description: "Add VRCFury's MMD Compatibility to an avatar, so that its face still moves in MMD dance worlds after VRCFury has merged the layers."
category: vrchat-avatar
tags: [vrchat, vrcfury, mmd, vrcsdk]
params:
  - {name: avatarName, type: string, required: false, desc: "Name of the avatar's active object, or of any object in it; empty = the selected object"}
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
var avatar = Avatar((string)args["avatarName"]);
var component = T("VF.Model.VRCFury"); var feature = T("VF.Model.Feature.MmdCompatibility"); var content = component?.GetField("content");
if (content == null || feature == null) return new { success = false, error = component == null ? "VRCFury is not in this project" : "this version of VRCFury has no MMD Compatibility that can be added from here; use Add Component > VRCFury > MMD Compatibility" };
if (avatar.GetComponentsInChildren(component, true).Any(c => feature.IsInstanceOfType(content.GetValue(c)))) return new { success = true, avatar = avatar.name, added = false };
var added = Undo.AddComponent(avatar, component); content.SetValue(added, Activator.CreateInstance(feature, true)); EditorUtility.SetDirty(added);
return new { success = true, avatar = avatar.name, added = true };
```
