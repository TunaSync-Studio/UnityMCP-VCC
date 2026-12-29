---
name: vrc_avatar_menu_try
old_tool: ""
request_type: ""
description: "Test the switches of an avatar's expression menu without play mode: tries every toggle, button and radial on a copy of the built avatar, and names what appears, disappears or changes, and the ones that do nothing. With set it leaves a copy in that state, to take a picture of: an outfit, a colour, a face."
category: vrchat-avatar
tags: [vrchat, avatar, expression-menu, toggle, test, preview, outfit, gesture, face]
params:
  - {name: avatarName, type: string, required: false, desc: "outputPrefabPath of ndmf_bake_run. An avatar that needs no build: the name of its active object, or of any object in it; empty = the selected object"}
  - {name: set, type: object, required: false, desc: "State for a picture, as {label or path in the menu: true, false, or 0 to 1 for a radial}, e.g. {Clothes/Suit: true}. Names of parameters work, too: {GestureRight: 3}. Empty = as it starts"}
  - {name: remove, type: boolean, required: false, desc: "true = only take the copy away again"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
object Get(object on, string name) => on?.GetType().GetField(name)?.GetValue(on);
object Fail(string error) => new { success = false, error };
var type = T("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor"); if (type == null) return Fail("the VRChat Avatars SDK is not in this project");
const string mark = " (menu try)", previewKey = "TunaSync.UnityMCP.MenuPreview";
var previous = AppDomain.CurrentDomain.GetData(previewKey) as Func<int>;
if ((bool?)args["remove"] ?? false) return new { success = true, removed = previous?.Invoke() ?? 0 };
Component Avatar(string n)
{
    if (n != null && n.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(n); if (prefab == null) throw new ArgumentException("there is no prefab at " + n);
        var inside = prefab.GetComponentInChildren(type, true); if (inside == null) throw new ArgumentException(n + " has no VRCAvatarDescriptor"); return inside;
    }
    var g = Selection.activeGameObject; if (string.IsNullOrEmpty(n) && g == null) throw new ArgumentException("avatarName required, or select the avatar");
    if (!string.IsNullOrEmpty(n))
    {
        var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
        if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
        if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
        g = same[0].t.gameObject;
    }
    var d = g.GetComponentInParent(type, true); if (d == null) throw new ArgumentException(g.name + " is not part of an avatar: there is no VRCAvatarDescriptor on it or above it"); return d;
}
var avatar = Avatar((string)args["avatarName"]);
var later = avatar.GetComponentsInChildren<MonoBehaviour>(true).Where(c => c != null && !(c.GetType().Namespace ?? "").StartsWith("nadena.dev.ndmf", StringComparison.Ordinal) && c.GetType().GetInterfaces().Any(i => i.Name == "IEditorOnly" || i.Name == "INDMFEditorOnly")).Select(c => c.GetType().Name).Distinct().Take(6).ToArray();
string notBuilt = later.Length == 0 ? null : "not built: what " + string.Join(", ", later) + " add is missing here. Unless this is the outputPrefabPath of ndmf_bake_run already, bake the avatar and give that as avatarName";
var fx = ((bool)Get(avatar, "customizeAnimationLayers") ? ((Array)Get(avatar, "baseAnimationLayers")).Cast<object>().Where(l => Get(l, "type").ToString() == "FX" && !(bool)Get(l, "isDefault")).Select(l => Get(l, "animatorController")).FirstOrDefault() : null) as RuntimeAnimatorController;
if (fx == null) return Fail("the avatar has no FX controller of its own, so nothing in its menu can change how it looks" + (notBuilt != null ? "; " + notBuilt : ""));

var controls = new List<(string path, string kind, string[] parameters, float value)>(); var seen = new HashSet<object>();
void Walk(object menu, string at)
{
    if (!(menu is UnityEngine.Object o) || o == null || !seen.Add(menu)) return;
    foreach (var c in (IEnumerable)Get(menu, "controls"))
    {
        string path = at + Get(c, "name"), kind = Get(c, "type").ToString(); if (kind == "SubMenu") { Walk(Get(c, "subMenu"), path + "/"); continue; }
        bool plain = kind == "Toggle" || kind == "Button"; var names = (plain ? new[] { Get(c, "parameter") } : ((Array)Get(c, "subParameters") ?? new object[0]).Cast<object>()).Select(p => (string)Get(p, "name")).Where(p => !string.IsNullOrEmpty(p)).ToArray();
        if (names.Length > 0) controls.Add((path, kind, names, plain ? (float)Get(c, "value") : 1f));
    }
}
Walk(Get(avatar, "expressionsMenu"), "");
if (controls.Count == 0 && args["set"] == null) return Fail("its expression menu has no toggle, button or radial to try" + (notBuilt != null ? "; " + notBuilt : ""));
// What VRChat sets for the wearer, then what the avatar starts with.
var start = new Dictionary<string, float> { ["IsLocal"] = 1, ["Grounded"] = 1, ["Upright"] = 1, ["TrackingType"] = 3, ["ScaleFactor"] = 1, ["ScaleFactorInverse"] = 1 };
foreach (var p in (Array)Get(Get(avatar, "expressionParameters"), "parameters") ?? new object[0]) if (!string.IsNullOrEmpty((string)Get(p, "name"))) start[(string)Get(p, "name")] = (float)Get(p, "defaultValue");

var copy = UnityEngine.Object.Instantiate(avatar.gameObject); bool keep = false;
try
{
    copy.name = avatar.name + mark; copy.tag = "EditorOnly"; foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
    UnityEngine.Object.DestroyImmediate(copy.GetComponent(type)); var pipeline = T("VRC.Core.PipelineManager"); if (pipeline != null && copy.GetComponent(pipeline) is Component id && id != null) UnityEngine.Object.DestroyImmediate(id);
    var beside = EditorUtility.IsPersistent(avatar) ? UnityEngine.Object.FindObjectsByType(type, FindObjectsSortMode.InstanceID).OfType<Component>().FirstOrDefault() : avatar;
    if (beside != null) copy.transform.SetPositionAndRotation(beside.transform.position, beside.transform.rotation); copy.SetActive(true);
    Bounds Size() { var all = copy.GetComponentsInChildren<Renderer>().Where(r => r.enabled && (r is SkinnedMeshRenderer || r is MeshRenderer)).Select(r => r.bounds).ToArray(); var b = all.Length > 0 ? all[0] : new Bounds(copy.transform.position + Vector3.up, Vector3.one * 2); foreach (var x in all) b.Encapsulate(x); return b; }
    float Wide(Bounds b, Vector3 way) => 2 * (Mathf.Abs(way.x) * b.extents.x + Mathf.Abs(way.y) * b.extents.y + Mathf.Abs(way.z) * b.extents.z);
    if (beside != null) copy.transform.position += beside.transform.right * Mathf.Clamp(Wide(Size(), beside.transform.right) + 0.5f, 2f, 10f); // the arms may be spread
    var animator = copy.GetComponent<Animator>(); if (animator == null) animator = copy.AddComponent<Animator>();
    animator.avatar = null; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; animator.enabled = true; animator.runtimeAnimatorController = fx; animator.Rebind(); animator.Update(0); // no humanoid: the pose stays
    var parameters = animator.parameters.Where(p => !animator.IsParameterControlledByCurve(p.nameHash)).ToArray();
    void Play(Dictionary<string, float> values, bool fromStart)
    {
        if (fromStart) { animator.Rebind(); animator.Update(0); }
        foreach (var p in parameters) if (values.TryGetValue(p.name, out float v))
        {
            if (p.type == AnimatorControllerParameterType.Bool) animator.SetBool(p.nameHash, v > 0.5f); else if (p.type == AnimatorControllerParameterType.Int) animator.SetInteger(p.nameHash, Mathf.RoundToInt(v));
            else if (p.type == AnimatorControllerParameterType.Float) animator.SetFloat(p.nameHash, v); else if (v > 0.5f) animator.SetTrigger(p.nameHash);
        }
        for (int i = 0; i < 40; i++) animator.Update(0.1f);
    }
    // Everything that the clips of the FX controller can change, and what it is now.
    var bindings = fx.animationClips.Where(c => c != null).Distinct().SelectMany(c => AnimationUtility.GetCurveBindings(c).Concat(AnimationUtility.GetObjectReferenceCurveBindings(c))).Where(b => b.type != typeof(Animator)).Distinct().Where(b => AnimationUtility.GetAnimatedObject(copy, b) != null).ToArray();
    object[] See() => bindings.Select(b => b.isPPtrCurve ? (AnimationUtility.GetObjectReferenceValue(copy, b, out var o) ? o : null) : AnimationUtility.GetFloatValue(copy, b, out float v) ? (object)v : null).ToArray();
    (string[] appears, string[] disappears, string[] materials, string[] blendShapes, string[] other) Changes(object[] before, object[] after, int most)
    {
        var lists = Enumerable.Range(0, 5).Select(_ => new List<string>()).ToArray();
        for (int i = 0; i < bindings.Length; i++)
        {
            var b = bindings[i]; object was = before[i], now = after[i]; string at = b.path == "" ? "/" : b.path, what = b.propertyName;
            if (was is float x && now is float y) { if (Mathf.Abs(x - y) < 0.001f) continue; } else if (Equals(was, now)) continue;
            if (what == "m_IsActive" || what == "m_Enabled" && typeof(Renderer).IsAssignableFrom(b.type)) lists[now is float on && on > 0.5f ? 0 : 1].Add(at);
            else if (b.isPPtrCurve && now is Material m) lists[2].Add(at + ": " + m.name);
            else if (what.StartsWith("blendShape.", StringComparison.Ordinal)) lists[3].Add(at + ": " + what.Substring(11) + " = " + Mathf.Round((float)now * 10) / 10);
            else lists[4].Add(at + ": " + (what.StartsWith("material.", StringComparison.Ordinal) ? "" : b.type.Name + ".") + (what.LastIndexOf('.') == what.Length - 2 ? what.Substring(0, what.Length - 2) : what));
        }
        string[] Some(List<string> all) { var l = all.Distinct().ToArray(); return l.Length == 0 ? null : l.Length > most ? l.Take(most).Append("and " + (l.Length - most) + " more").ToArray() : l; }
        return (Some(lists[0]), Some(lists[1]), Some(lists[2]), Some(lists[3]), Some(lists[4]));
    }

    // Compare two runs of equal length. Both warm up in the starting state before the switch.
    object[] baseline = null;
    void Preview(Dictionary<string, float> to)
    {
        if (baseline == null) { Play(start, true); Play(start, false); baseline = See(); }
        Play(start, true); Play(to, false);
    }

    if (args["set"] is JObject set)
    {
        var to = new Dictionary<string, float>(start);
        var choices = new List<(string parameter, float value, bool active)>();
        foreach (var s in set.Properties())
        {
            var hit = controls.Where(c => c.path == s.Name).ToArray(); if (hit.Length == 0) hit = controls.Where(c => c.path.EndsWith("/" + s.Name, StringComparison.Ordinal)).ToArray();
            if (hit.Length == 0 && (start.ContainsKey(s.Name) || parameters.Any(p => p.name == s.Name))) { choices.Add((s.Name, (float)s.Value, true)); continue; }
            if (hit.Length == 0) return Fail("neither the menu nor the FX controller has '" + s.Name + "'. The menu has: " + string.Join(", ", controls.Select(c => c.path).Take(60)) + (notBuilt != null ? "; " + notBuilt : ""));
            if (hit.Length > 1) return Fail("the menu has '" + s.Name + "' " + hit.Length + " times, give the path of one: " + string.Join(", ", hit.Select(c => c.path)));
            bool toggle = hit[0].kind == "Toggle" || hit[0].kind == "Button";
            foreach (var p in hit[0].parameters) choices.Add((p, toggle ? hit[0].value : (float)s.Value, !toggle || (float)s.Value > 0.5f));
        }
        // One integer can select many outfits. Turning another outfit off must not undo that choice.
        foreach (var group in choices.GroupBy(x => x.parameter))
        {
            var chosen = group.LastOrDefault(x => x.active);
            if (chosen.active) { to[group.Key] = chosen.value; continue; }
            if (!start.TryGetValue(group.Key, out float current))
            {
                var p = parameters.FirstOrDefault(x => x.name == group.Key);
                if (p == null) continue;
                current = p.type == AnimatorControllerParameterType.Int ? p.defaultInt : p.type == AnimatorControllerParameterType.Bool ? (p.defaultBool ? 1 : 0) : p.defaultFloat;
            }
            if (group.Any(x => Mathf.Approximately(x.value, current))) to[group.Key] = 0;
        }
        Preview(to); var c1 = Changes(baseline, See(), 60); keep = true;
        // Animated colours are in property blocks, which go with the Animator.
        var colours = copy.GetComponentsInChildren<Renderer>(true).Where(r => r.HasPropertyBlock()).Select(r => { var b = new MaterialPropertyBlock(); r.GetPropertyBlock(b); return (r, b); }).ToArray();
        UnityEngine.Object.DestroyImmediate(animator); foreach (var (r, b) in colours) r.SetPropertyBlock(b);
        // A camera in front of it, for the whole body and for the face.
        double[] Say(Vector3 v) => new[] { Math.Round(v.x, 2), Math.Round(v.y, 2), Math.Round(v.z, 2) }; Vector3 front = copy.transform.forward, eyes = copy.transform.position + copy.transform.rotation * (Vector3)Get(avatar, "ViewPosition"); var size = Size();
        object Camera(Vector3 at, float high, float deep) => new { position = Say(at + front * (deep + high / 2 / Mathf.Tan(15 * Mathf.Deg2Rad))), look_at = Say(at), fov = 30 };
        var pictures = new { body = Camera(size.center, 1.1f * Mathf.Max(size.size.y, Wide(size, copy.transform.right)), Wide(size, front) / 2), face = Camera(eyes - copy.transform.up * (size.size.y * 0.03f), size.size.y * 0.25f, 0) };
        bool same = c1.appears == null && c1.disappears == null && c1.materials == null && c1.blendShapes == null && c1.other == null;
        // Retire the last preview only when this one is ready. Names are not unique across scenes.
        void Closing(Scene scene, bool removing) => Away();
        void Created(Scene scene, NewSceneSetup setup, NewSceneMode mode) => Away();
        void PlayChanged(PlayModeStateChange state) => Away();
        void Away()
        {
            EditorSceneManager.sceneClosing -= Closing; EditorSceneManager.newSceneCreated -= Created;
            AssemblyReloadEvents.beforeAssemblyReload -= Away; EditorApplication.playModeStateChanged -= PlayChanged;
            AppDomain.CurrentDomain.SetData(previewKey, null);
            if (copy != null) UnityEngine.Object.DestroyImmediate(copy);
        }
        int Remove() { int count = copy == null ? 0 : 1; Away(); return count; }
        previous?.Invoke();
        AppDomain.CurrentDomain.SetData(previewKey, (Func<int>)Remove);
        EditorSceneManager.sceneClosing += Closing; EditorSceneManager.newSceneCreated += Created;
        AssemblyReloadEvents.beforeAssemblyReload += Away; EditorApplication.playModeStateChanged += PlayChanged;
        return new { success = true, copy = "/" + copy.name, set = to.Where(x => !start.TryGetValue(x.Key, out float s) || s != x.Value).ToDictionary(x => x.Key, x => x.Value), c1.appears, c1.disappears, c1.materials, c1.blendShapes, c1.other, warning = notBuilt ?? (same && set.Count > 0 ? "nothing changes with this: it looks as at the start" : null),
            pictures, note = "The copy stands beside the avatar and shows this state: camera_capture with the values of pictures.body or pictures.face. It is not saved, and goes when another scene is opened, scripts are compiled or play mode starts; remove: true takes it away now." };
    }

    var clock = System.Diagnostics.Stopwatch.StartNew(); var tried = new List<object>(); var nothing = new List<string>(); int left = 0;
    var fxNames = new HashSet<string>(animator.parameters.Select(p => p.name));
    foreach (var c in controls)
    {
        if (clock.Elapsed.TotalSeconds > 40 || tried.Count >= 150) { left++; continue; }
        if (!c.parameters.Any(fxNames.Contains)) { nothing.Add(c.path + ": the FX controller has no parameter " + string.Join(", ", c.parameters)); continue; }
        start.TryGetValue(c.parameters[0], out float now); bool on = Mathf.Approximately(now, c.value); if (on && c.value == 0) { tried.Add(new { menu = c.path, tried = "nothing: it is the state at the start" }); continue; }
        var to = new Dictionary<string, float>(start); foreach (var p in c.parameters) to[p] = on ? 0 : c.value;
        Preview(to); var r = Changes(baseline, See(), 12);
        if (r.appears == null && r.disappears == null && r.materials == null && r.blendShapes == null && r.other == null) nothing.Add(c.path + ": nothing changes");
        else tried.Add(new { menu = c.path, tried = on ? "off (it starts on)" : "on", r.appears, r.disappears, r.materials, r.blendShapes, r.other });
    }
    return new { success = true, avatar = avatar.name, switches = tried, nothing, notTried = left == 0 ? (int?)null : left, warning = notBuilt,
        note = "Only the FX layer runs here: no parameter drivers, contacts, PhysBones, sounds, poses of other layers." };
}
catch { keep = false; throw; }
finally { if (!keep) UnityEngine.Object.DestroyImmediate(copy); }
```
