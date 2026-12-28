---
name: gogoloco_install
old_tool: gogoloco_install
request_type: goGoLocoInstall
description: "Put a GoGo Loco prefab under an avatar. Without prefabPath it lists the GoGo Loco prefabs of the project when there are several."
category: vrchat-avatar
tags: [vrchat, gogoloco, locomotion]
params:
  - {name: avatarName, type: string, required: false, desc: "Name of the avatar's active object, or of any object in it; empty = the selected object"}
  - {name: prefabPath, type: string, required: false, desc: "Which GoGo Loco prefab, from the list in the answer"}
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
bool Fits(string p) => System.Text.RegularExpressions.Regex.IsMatch(p, @"go\s*go\s*[-_]?\s*loco", System.Text.RegularExpressions.RegexOptions.IgnoreCase); const string Missing = "GoGo Loco is not in this project";
var candidates = AssetDatabase.FindAssets("t:Prefab").Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(Fits).OrderBy(p => p.Length).ToArray(); string prefabPath = (string)args["prefabPath"];
if (string.IsNullOrEmpty(prefabPath)) { if (candidates.Length == 1) prefabPath = candidates[0]; else return new { success = false, error = candidates.Length == 0 ? Missing : "several prefabs fit, give one of them as prefabPath", candidates }; }
var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath); if (prefab == null) return new { success = false, error = "prefabPath: no prefab at '" + prefabPath + "'", candidates };
var there = avatar.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t != avatar.transform && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) && Fits(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject)));
if (there != null) return new { success = false, error = "the avatar has GoGo Loco already: " + there.name };
var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, avatar.transform); Undo.RegisterCreatedObjectUndo(instance, "MCP GoGo Loco");
return new { success = true, avatar = avatar.name, prefabPath, instance = instance.name };
```
