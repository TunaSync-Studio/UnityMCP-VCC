---
name: animation_rigging_setup
old_tool: animation_rigging_setup
request_type: animationRiggingSetup
description: "Prepare a character for Unity's Animation Rigging package: a Rig Builder on the object with the Animator and an empty Rig below it for constraints. VRChat does not run this package; use VRChat constraints there."
category: animation-rigging
tags: [unity, animation, rigging, rig]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of the active object with the Animator; empty = the selected one"}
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
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var rig = T("UnityEngine.Animations.Rigging.Rig"); if (rig == null) return new { success = false, error = "the package Animation Rigging is not in this project" };
var setup = T("UnityEditor.Animations.Rigging.AnimationRiggingEditorUtils")?.GetMethod("RigSetup", new[] { typeof(Transform) }); if (setup == null) return new { success = false, error = "this version of the package works differently: use the menu Animation Rigging > Rig Setup" };
var go = Resolve((string)args["targetName"]); if (go == null) return new { success = false, error = "targetName required, or select an object" };
if (go.GetComponent<Animator>() == null) return new { success = false, error = go.name + " has no Animator; choose the object that has it" };
var before = go.GetComponentsInChildren(rig, true); setup.Invoke(null, new object[] { go.transform }); var made = go.GetComponentsInChildren(rig, true).Except(before).FirstOrDefault();
return new { success = made != null, target = At(go.transform), rig = made != null ? At(made.transform) : null, rigs = before.Length + 1, next = "add constraints below the rig, e.g. with ik_constraint_setup" };
```
