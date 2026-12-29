---
name: anim_missing_paths
old_tool: ""
request_type: ""
description: "Find the animations of an avatar, or of another object with an Animator, that no longer fit: their object was renamed or moved, lost its component, or its mesh has no such blend shape. fix: true writes the new path into the clips, or say yourself which path became which."
category: animation
tags: [unity, animation, animator, avatar, vrchat, path, repair, blendshape]
params:
  - {name: rootName, type: string, required: false, desc: "Name of an active object: the avatar or something in it, or an object with an Animator; empty = the selected one"}
  - {name: fix, type: boolean, required: false, desc: "true = where exactly one object has the lost name, write its path into the clips; default false = only look"}
  - {name: oldPath, type: string, required: false, desc: "With newPath: a path as it is in the clips, e.g. Armature/Hips/Skirt. Changed there, also for everything below it"}
  - {name: newPath, type: string, required: false, desc: "Where that object is now, seen from the avatar"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
GameObject Resolve(string n)
{
    if (string.IsNullOrWhiteSpace(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
object Get(object on, string name) => on?.GetType().GetField(name)?.GetValue(on);
string At(Transform t, Transform from = null) => (from == null ? "/" : "") + AnimationUtility.CalculateTransformPath(t, from);
var go = Resolve((string)args["rootName"]); if (go == null) return new { success = false, error = "rootName required, or select the avatar" };
string oldPath = ((string)args["oldPath"])?.Trim('/'), newPath = ((string)args["newPath"])?.Trim('/'); bool rename = !string.IsNullOrWhiteSpace(oldPath);
if (rename != !string.IsNullOrWhiteSpace(newPath)) return new { success = false, error = "oldPath and newPath belong together" };
var avatarType = T("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor"); Component avatar = avatarType == null ? null : go.GetComponentInParent(avatarType, true), animator = go.GetComponentInParent<Animator>(true);
Transform root = avatar != null ? avatar.transform : animator != null ? animator.transform : go.transform;

// Paths count from the object whose Animator plays the clip; a Merge Animator of Modular Avatar can have another start.
var uses = new HashSet<(AnimationClip clip, Transform from)>();
void Add(object controller, Transform from) { if (controller is RuntimeAnimatorController c && c != null) foreach (var clip in c.animationClips) if (clip != null) uses.Add((clip, from)); }
foreach (var a in root.GetComponentsInChildren<Animator>(true)) Add(a.runtimeAnimatorController, a.transform);
if (avatar != null) foreach (var part in new[] { "baseAnimationLayers", "specialAnimationLayers" }) if (Get(avatar, part) is Array layers) foreach (var layer in layers) Add(Get(layer, "animatorController"), root);
var merge = T("nadena.dev.modular_avatar.core.ModularAvatarMergeAnimator");
if (merge != null) foreach (var m in root.GetComponentsInChildren(merge, true))
{
    var start = Get(m, "relativePathRoot"); var other = start?.GetType().GetMethod("Get", new[] { typeof(Component) })?.Invoke(start, new object[] { m }) as GameObject;
    Add(Get(m, "animator"), Get(m, "pathMode")?.ToString() != "Relative" ? root : other != null ? other.transform : m.transform);
}
if (uses.Count == 0) return new { success = false, error = "no animation clips are used by " + At(root) };
if (rename && !uses.Any(u => u.from.Find(newPath) != null)) return new { success = false, error = "newPath: there is no object at " + newPath + " in " + At(root) };

string Problem(Transform from, EditorCurveBinding b)
{
    if (b.type == typeof(Animator) || b.path.Contains("__vrc_internal_empty")) return null;
    var at = b.path == "" ? from : from.Find(b.path); if (at == null) return "there is no such object";
    if (b.type == null || b.type == typeof(GameObject)) return null;
    var c = at.GetComponent(b.type); if (c == null) return "it has no " + b.type.Name;
    string shape = c is SkinnedMeshRenderer && b.propertyName.StartsWith("blendShape.", StringComparison.Ordinal) ? b.propertyName.Substring(11) : null; var mesh = c is SkinnedMeshRenderer s ? s.sharedMesh : null;
    return shape != null && (mesh == null || mesh.GetBlendShapeIndex(shape) < 0) ? "its mesh has no blend shape " + shape : null;
}
var below = uses.Select(u => u.from).Distinct().ToDictionary(f => f, f => f.GetComponentsInChildren<Transform>(true).Where(t => t != f).Select(t => At(t, f)).ToArray());
// The one object whose path ends like the lost one, by as many names as possible.
var near = new Dictionary<(Transform, string), string>();
string Now(Transform from, string path)
{
    if (near.TryGetValue((from, path), out var known)) return known;
    for (var end = path; ; end = end.Substring(end.IndexOf('/') + 1))
    {
        var hits = below[from].Where(p => p == end || p.EndsWith("/" + end, StringComparison.Ordinal)).Take(2).ToArray();
        if (hits.Length > 0 || !end.Contains("/")) return near[(from, path)] = hits.Length == 1 ? hits[0] : null;
    }
}
EditorCurveBinding[] All(AnimationClip c) => AnimationUtility.GetCurveBindings(c).Concat(AnimationUtility.GetObjectReferenceCurveBindings(c)).ToArray();
int changed = 0; var notChanged = new SortedSet<string>(); var changedClips = new SortedSet<string>();
string Name(AnimationClip c) => AssetDatabase.GetAssetPath(c) is string p && p != "" ? (AssetDatabase.IsMainAsset(c) ? p : p + " > " + c.name) : c.name;
if (rename || ((bool?)args["fix"] ?? false)) foreach (var byClip in uses.GroupBy(u => u.clip))
{
    var clip = byClip.Key; var starts = byClip.Select(u => u.from).ToArray();
    if (rename && !starts.Any(from => from.Find(newPath) != null)) continue;
    // A shared clip has one set of bindings. Plan once, before moving any of them.
    string To(EditorCurveBinding b)
    {
        if (rename)
        {
            if (b.path != oldPath && !b.path.StartsWith(oldPath + "/", StringComparison.Ordinal)) return null;
            var target = b; target.path = newPath + b.path.Substring(oldPath.Length);
            bool Breaks(Transform from) => from.Find(b.path) != null && Problem(from, b) == null && (from.Find(target.path) == null || Problem(from, target) != null);
            if (starts.Length == 1 || !starts.Any(Breaks)) return target.path;
        }
        else
        {
            string Suggest(Transform from) => Problem(from, b) == "there is no such object" ? Now(from, b.path) : null;
            var path = Suggest(starts[0]);
            if (starts.Length == 1 || starts.Skip(1).All(from => Suggest(from) == path)) return path;
        }
        notChanged.Add(Name(clip) + ": the Animators disagree on where to move " + b.path);
        return null;
    }
    var have = new HashSet<EditorCurveBinding>(All(clip)); var plan = have.ToDictionary(b => b, To);
    EditorCurveBinding Moved(EditorCurveBinding b) { b.path = plan[b]; return b; }
    // Decide every destination before removing any source, including object reference curves.
    var move = have.Where(b => plan[b] != null).GroupBy(Moved).Where(group =>
    {
        if (group.Count() > 1) { notChanged.Add(Name(clip) + ": several curves would replace " + group.Key.path + " (" + group.Key.propertyName + ")"); return false; }
        if (have.Contains(group.Key)) { notChanged.Add(Name(clip) + ": it has curves for both paths"); return false; }
        return true;
    }).Select(group => group.Single()).ToArray();
    if (move.Length == 0) continue;
    if ((clip.hideFlags & HideFlags.NotEditable) != 0 || !AssetDatabase.IsOpenForEdit(clip)) { notChanged.Add(Name(clip) + ": read-only"); continue; }
    if (AssetDatabase.GetAssetPath(clip).StartsWith("Packages/", StringComparison.Ordinal)) { notChanged.Add(Name(clip) + ": belongs to a package, whose next version would bring the old file back. Use a copy in Assets"); continue; }
    var numbers = move.Where(b => !b.isPPtrCurve).ToArray(); var swaps = move.Where(b => b.isPPtrCurve).ToArray();
    var curves = numbers.Select(b => AnimationUtility.GetEditorCurve(clip, b)).ToArray(); var keys = swaps.Select(b => AnimationUtility.GetObjectReferenceCurve(clip, b)).ToArray();
    Undo.RegisterCompleteObjectUndo(clip, "MCP animation paths");
    AnimationUtility.SetEditorCurves(clip, numbers, new AnimationCurve[numbers.Length]); AnimationUtility.SetEditorCurves(clip, numbers.Select(Moved).ToArray(), curves);
    AnimationUtility.SetObjectReferenceCurves(clip, swaps, new ObjectReferenceKeyframe[swaps.Length][]); AnimationUtility.SetObjectReferenceCurves(clip, swaps.Select(Moved).ToArray(), keys);
    EditorUtility.SetDirty(clip); AssetDatabase.SaveAssetIfDirty(clip); changed += move.Length; changedClips.Add(Name(clip));
}
var broken = uses.SelectMany(u => All(u.clip).Select(b => (u.clip, u.from, b.path, problem: Problem(u.from, b)))).Where(x => x.problem != null).GroupBy(x => (x.from, x.path, x.problem)).OrderByDescending(g => g.Count()).ToArray();
return new { success = notChanged.Count == 0, error = notChanged.Count == 0 ? null : "Some curves were left in place. Check notChanged before trying again.", root = At(root), clips = uses.Select(u => u.clip).Distinct().Count(), curvesChanged = changed, clipsChanged = changedClips.Take(40).ToArray(), notChanged = notChanged.Take(20).ToArray(), problems = broken.Length,
    broken = broken.Take(60).Select(g => new { g.Key.path, from = g.Key.from == root ? null : At(g.Key.from), g.Key.problem, objectNow = g.Key.problem == "there is no such object" ? Now(g.Key.from, g.Key.path) : null, curves = g.Count(), clips = g.Select(x => Name(x.clip)).Distinct().Take(5).ToArray() }).ToArray(),
    note = "A clip can belong to several avatars: a changed path is changed for all of them. Listed as well: objects that a tool makes only in the build, and invented paths in clips that are meant to do nothing." };
```
