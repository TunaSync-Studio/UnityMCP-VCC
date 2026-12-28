---
name: ik_constraint_setup
old_tool: ik_constraint_setup
request_type: ikConstraintSetup
description: "Add a Two Bone IK constraint of Unity's Animation Rigging package: an arm or leg that reaches for a target object. The character needs a rig first (animation_rigging_setup). VRChat does not run this package."
category: animation-rigging
tags: [unity, animation, rigging, ik, constraint]
params:
  - {name: tipName, type: string, required: true, desc: "Name or path of the last bone, the hand or foot; the two bones above it bend"}
  - {name: rigName, type: string, required: false, desc: "Name or path of the rig it goes under; empty = the first rig of the character"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
GameObject Named(string n)
{
    if (string.IsNullOrEmpty(n)) return null;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = T("UnityEngine.Animations.Rigging.TwoBoneIKConstraint"); var rigType = T("UnityEngine.Animations.Rigging.Rig"); if (type == null || rigType == null) return new { success = false, error = "the package Animation Rigging is not in this project" };
var end = Named((string)args["tipName"]); if (end == null) return new { success = false, error = "tipName required: the hand or foot bone" };
Transform tip = end.transform, mid = tip.parent, root = mid != null ? mid.parent : null; var animator = end.GetComponentInParent<Animator>(true);
if (animator == null || root == null || mid == animator.transform || root == animator.transform) return new { success = false, error = end.name + " needs two bones above it, below an object with an Animator" };
var named = Named((string)args["rigName"]); var rig = named != null ? named.GetComponent(rigType) : animator.GetComponentInChildren(rigType, true); if (rig == null) return new { success = false, error = named != null ? named.name + " is not a rig" : "the character has no rig yet: run animation_rigging_setup first" };
GameObject Make(string name, Transform parent) { var g = new GameObject(name); Undo.RegisterCreatedObjectUndo(g, "MCP two bone IK"); g.transform.SetParent(parent, false); return g; }
var holder = Make(tip.name + " IK", rig.transform); var target = Make(tip.name + " target", holder.transform); target.transform.SetPositionAndRotation(tip.position, tip.rotation);
var so = new SerializedObject(Undo.AddComponent(holder, type)); void Bone(string field, Transform t) => so.FindProperty("m_Data." + field).objectReferenceValue = t;
Bone("m_Root", root); Bone("m_Mid", mid); Bone("m_Tip", tip); Bone("m_Target", target.transform); so.FindProperty("m_Data.m_TargetPositionWeight").floatValue = 1; so.FindProperty("m_Data.m_TargetRotationWeight").floatValue = 1; so.ApplyModifiedProperties();
bool straight = Vector3.Angle(mid.position - root.position, tip.position - mid.position) < 1;
return new { success = true, constraint = At(holder.transform), target = At(target.transform), root = root.name, mid = mid.name, tip = tip.name, warning = straight ? "the limb is straight, so it may bend the wrong way: bend it a little, or give the constraint a hint" : null };
```
