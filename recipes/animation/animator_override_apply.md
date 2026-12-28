---
name: animator_override_apply
old_tool: animator_override_apply
request_type: animatorOverrideApply
description: "Give the Animator of an object an Animator Override Controller. VRChat does not use this field of an avatar: there the layers of the VRCAvatarDescriptor count, so put it into the FX layer of that component."
category: animation
tags: [unity, animator, override]
params:
  - {name: overridePath, type: string, required: true, desc: "Asset path of the .overrideController"}
  - {name: targetGameObject, type: string, required: false, desc: "Name or path of an active object with an Animator; empty = the selected one"}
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
string overridePath = (string)args["overridePath"]; var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(overridePath);
if (controller == null) return new { success = false, error = "overridePath required: no Animator Override Controller at '" + overridePath + "'" };
var go = Resolve((string)args["targetGameObject"]); if (go == null) return new { success = false, error = "targetGameObject required, or select an object" };
var animator = go.GetComponent<Animator>(); if (animator == null) return new { success = false, error = go.name + " has no Animator" };
Undo.RecordObject(animator, "MCP override controller"); animator.runtimeAnimatorController = controller;
bool avatar = go.GetComponents<MonoBehaviour>().Any(c => c != null && c.GetType().Name == "VRCAvatarDescriptor");
return new { success = true, target = go.name, controller = controller.name, basedOn = controller.runtimeAnimatorController != null ? controller.runtimeAnimatorController.name : null, warning = avatar ? "this is a VRChat avatar: VRChat reads the playable layers of the VRCAvatarDescriptor, not the Animator's controller" : null };
```
