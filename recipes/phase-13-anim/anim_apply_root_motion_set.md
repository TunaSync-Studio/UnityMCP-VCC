---
name: anim_apply_root_motion_set
old_tool: anim_apply_root_motion_set
request_type: animApplyRootMotionSet
description: "Turn Apply Root Motion of an object's Animator component on or off."
category: phase-13-anim
tags: [animator, root-motion, component]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: applyRootMotion, type: boolean, required: false, desc: "default false"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
// alias: HandleAnimApplyRootMotionSet delegates to HandleAnimRootMotionSet in legacy code
// --- injected helper shims (from Phase20RealHandler.cs) ---
Dictionary<string, object> Args() { try { return args.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>(); } catch { return new Dictionary<string, object>(); } }
bool GetB(Dictionary<string, object> a, string k, bool def = false) { var s = GetS(a, k); if (s != null && bool.TryParse(s, out var b)) return b; return def; }
string GetS(Dictionary<string, object> a, string k) { if (a != null && a.TryGetValue(k, out var v) && v != null) return v.ToString(); return null; }
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
// --- end shims ---
try { var a = Args(); var go = Resolve(GetS(a, "targetName")); var apply = GetB(a, "applyRootMotion"); if (go == null) { return new { success = false, error = "targetName required, or select an object" };  } var anim = go.GetComponent<Animator>(); if (anim == null) { return new { success = false, error = "no Animator" };  } Undo.RecordObject(anim, "MCP root motion"); anim.applyRootMotion = apply; return new { success = true, applyRootMotion = anim.applyRootMotion }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
