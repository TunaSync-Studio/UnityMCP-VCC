---
name: vrc_avatar_dynamics_pose_test
old_tool: vrc_avatar_dynamics_pose_test
request_type: vrcAvatarDynamicsPoseTest
description: "See how far hair, skirts and tails hang down by themselves: start enters play mode, result compares every PhysBone with its place in edit mode after some seconds and leaves play mode. Large distances mean too much Gravity or too little Pull or Stiffness, or that a bone starts inside a collider, which startsInCollider names."
category: vrchat-sdk-3-10
tags: [vrchat, physbone, pose, collider, gravity, vrcsdk]
params:
  - {name: action, type: string, required: false, desc: "enum: start|result - default start. Call result with allow_play_mode: true"}
  - {name: seconds, type: number, required: false, desc: "For result: how long the PhysBones must have moved, default 3"}
  - {name: avatarName, type: string, required: false, desc: "Name of the avatar's active object, or of any object in it; empty = the selected object"}
kind: recipe
sync: sync
requires: [vrcsdk]
qa: clean
---
```csharp
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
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
string action = (string)args["action"] ?? "start"; const string key = "UnityMcp.PhysBoneRest", key2 = "UnityMcp.PhysBoneInside"; var type = T("VRC.Dynamics.VRCPhysBoneBase");
object Field(object o, string n) => o.GetType().GetField(n)?.GetValue(o); Transform Root(Component c) { var set = Field(c, "rootTransform") as Transform; return set != null ? set : c.transform; } float Size(Transform t) { var s = t.lossyScale; return Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)); }
// Read the SDK exclusions without reinitializing a running simulation. An ignored transform excludes its whole branch.
Transform[] Affected(Component pb, Transform root)
{
    var bones = root.GetComponentsInChildren<Transform>(true);
    var ignored = (Field(pb, "ignoreTransforms") as IEnumerable<Transform>)?.Where(t => t != null && t.IsChildOf(root)).ToArray();
    return ignored == null || ignored.Length == 0 ? bones : bones.Where(t => !ignored.Any(t.IsChildOf)).ToArray();
}
// By path, because tools that work on play move things.
Dictionary<string, (string chain, Vector3 at)> Bones(List<(string chain, string where)> inside = null)
{
    var found = new Dictionary<string, (string, Vector3)>();
    foreach (var pb in avatar.GetComponentsInChildren(type, true))
    {
        var root = Root(pb); var chain = At(root); var bones = Affected(pb, root);
        foreach (var t in bones) found[At(t)] = (chain, avatar.transform.InverseTransformPoint(t.position));
        if (inside != null && Inside(pb, root, bones) is string hit) inside.Add((chain, hit));
    }
    return found;
}
// a bone that starts in a collider is pushed out of it, whatever the settings are
string Inside(Component pb, Transform root, Transform[] bones)
{
    float deepest = 0.005f, thick = (float)Field(pb, "radius"); string where = null; if (thick <= 0) return null; // without a radius it collides with nothing
    foreach (var c in ((System.Collections.IEnumerable)Field(pb, "colliders") ?? new object[0]).OfType<Component>().Where(c => c != null && !(bool)Field(c, "insideBounds")))
    {
        var on = Root(c); float radius = (float)Field(c, "radius") * Size(on), half = Mathf.Max(0, (float)Field(c, "height") * Size(on) / 2 - radius); string shape = Field(c, "shapeType").ToString(); var center = on.TransformPoint((Vector3)Field(c, "position")); var axis = on.rotation * (Quaternion)Field(c, "rotation") * Vector3.up;
        foreach (var t in bones)
        {
            if (t == root) continue;
            var off = t.position - center; float along = Vector3.Dot(off, axis), deep = thick * Size(t) + (shape == "Plane" ? -along : radius - (off - axis * (shape == "Capsule" ? Mathf.Clamp(along, -half, half) : 0)).magnitude);
            if (deep > deepest) { deepest = deep; where = At(c.transform) + ": " + t.name + " is " + Math.Round(deep * 100, 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + " cm inside"; }
        }
    }
    return where;
}
if (action == "start")
{
    if (EditorApplication.isPlayingOrWillChangePlaymode) return new { success = false, error = "leave play mode first" };
    var inside = new List<(string chain, string where)>();
    var rest = Bones(inside); if (rest.Count == 0) return new { success = false, error = avatar.name + " has no PhysBones" };
    SessionState.SetString(key, string.Join("\n", rest.Select(b => b.Key + "|" + b.Value.at.x.ToString("R") + "|" + b.Value.at.y.ToString("R") + "|" + b.Value.at.z.ToString("R"))));
    SessionState.SetString(key2, string.Join("\n", inside.Select(x => x.chain + "|" + x.where)));
    EditorApplication.EnterPlaymode();
    return new { success = true, avatar = avatar.name, bones = rest.Count, startsInCollider = inside.Count > 0 ? inside.Take(50).Select(x => new { root = x.chain, x.where }).ToArray() : null, next = "call this again with action: result and allow_play_mode: true" };
}
if (action != "result") return new { success = false, error = "action: start or result" };
if (!EditorApplication.isPlaying || SessionState.GetString(key, "") == "") return new { success = false, error = "call it with action: start first" };
float seconds = (float?)args["seconds"] ?? 3f;
if (Time.timeSinceLevelLoad < seconds) return new { success = true, finished = false, playedSeconds = Time.timeSinceLevelLoad, next = "call result again; if playedSeconds does not grow, Unity pauses in the background: bring its window to the front" };
var now = Bones(); var moved = new List<(string chain, string bone, float distance)>(); int gone = 0;
foreach (var line in SessionState.GetString(key, "").Split('\n')) { var p = line.Split('|'); if (now.TryGetValue(p[0], out var b)) moved.Add((b.chain, p[0].Split('/').Last(), Vector3.Distance(b.at, new Vector3(float.Parse(p[1]), float.Parse(p[2]), float.Parse(p[3]))))); else gone++; }
var pushed = SessionState.GetString(key2, "").Split('\n').Select(l => l.Split('|')).Where(l => l.Length == 2).GroupBy(l => l[0]).ToDictionary(g => g.Key, g => g.First()[1]);
float played = Time.timeSinceLevelLoad; SessionState.EraseString(key); SessionState.EraseString(key2); EditorApplication.ExitPlaymode();
return new { success = moved.Count > 0, finished = true, avatar = avatar.name, playedSeconds = played, bonesCompared = moved.Count, bonesNotFoundInPlayMode = gone, chains = moved.GroupBy(m => m.chain).Select(g => g.OrderByDescending(m => m.distance).First()).OrderByDescending(m => m.distance).Take(50).Select(m => new { root = m.chain, m.bone, movedCm = Math.Round(m.distance * 100, 1), startsInCollider = pushed.TryGetValue(m.chain, out var where) ? where : null }).ToArray(), note = pushed.Count > 0 ? "a strand that starts in a collider is pushed out of it: no Pull, Gravity or Stiffness changes that. Make the collider smaller, or take it off the PhysBone" : null };
```
