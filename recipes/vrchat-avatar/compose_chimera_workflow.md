---
name: compose_chimera_workflow
old_tool: compose_chimera_workflow
request_type: composeChimeraWorkflow
description: "Steps for the head of one avatar on the body of another with Modular Avatar. Looks up both objects and Modular Avatar and returns the plan; changes nothing."
category: vrchat-avatar
tags: [vrchat, chimera, modular-avatar, head, body, merge, vrcsdk]
params:
  - {name: baseAvatar, type: string, required: true, desc: "Active root of the avatar that gives the body"}
  - {name: sourceHead, type: string, required: true, desc: "Active object with the head: the other avatar or its head model"}
kind: recipe
sync: sync
requires: [vrcsdk]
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
string body = (string)args["baseAvatar"], head = (string)args["sourceHead"]; var a = Named(body); var b = Named(head);
if (a == null || b == null) return new { success = false, error = (a == null ? "baseAvatar" : "sourceHead") + " required" };
bool ma = T("nadena.dev.modular_avatar.core.ModularAvatarMergeArmature") != null;
return new { success = true, baseAvatar = a.name, sourceHead = b.name, modularAvatar = ma, steps = new[]
{
    ma ? "Modular Avatar is in the project." : "Add Modular Avatar to the project first (vpm_manage, nadena.dev.modular-avatar).",
    "Work on copies of both avatars. Remove the VRCAvatarDescriptor, the Pipeline Manager and the Animator of " + b.name + "; one avatar has only one of each.",
    "Put " + b.name + " directly under " + a.name + " and line up the necks by position and scale.",
    "Right-click " + b.name + " > Modular Avatar > Setup Outfit: this puts Merge Armature on its armature and points it to the armature of " + a.name + ".",
    "Hide the old head: switch off its mesh, or cut it away with an optimizer (AAO Remove Mesh) when head and body are one mesh.",
    "In the VRCAvatarDescriptor of " + a.name + " set the new face as the Face Mesh of the lip sync, choose its 15 visemes, and assign the new eye bones and eyelids under Eye Look. Then move the View Position between the new eyes.",
    "Expressions animate the old face by its path: change the clips to the new face mesh, or build them again (FaceEmo).",
    "Check with vrc_visemes_audit, vrc_eyelook_audit and the tool vrc_avatar_audit, then build with ndmf_bake_run and look at the neck in play mode."
} };
```
