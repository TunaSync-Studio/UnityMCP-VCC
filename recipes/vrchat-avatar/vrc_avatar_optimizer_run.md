---
name: vrc_avatar_optimizer_run
old_tool: vrc_avatar_optimizer_run
request_type: vrcAvatarOptimizerRun
description: "Look whether an avatar has AAO Trace And Optimize, or add it to the avatar root. It optimizes meshes, materials and animations in the build and changes nothing in the scene."
category: vrchat-avatar
tags: [vrchat, aao, optimizer, anatawa12]
params:
  - {name: avatarName, type: string, required: false, desc: "Name of the avatar's active object, or of any object in it; empty = the selected object"}
  - {name: addTraceAndOptimize, type: boolean, required: false, desc: "true = add the component when it is missing; default false = only look"}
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
var type = T("Anatawa12.AvatarOptimizer.TraceAndOptimize");
if (type == null) return new { success = false, error = "Avatar Optimizer (AAO) is not in this project" };
bool had = avatar.GetComponent(type) != null, add = !had && ((bool?)args["addTraceAndOptimize"] ?? false);
if (add) Undo.AddComponent(avatar, type);
return new { success = true, avatar = avatar.name, present = had || add, added = add, note = "It works when the avatar is built or enters play mode; test your menus there before the upload." };
```
