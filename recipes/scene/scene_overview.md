---
name: scene_overview
old_tool: get_project_state_probe
request_type: getProjectStateProbe
description: "Overview of the open scenes, for a first look at a world or an avatar project: every object at the top with its place, its size and what is on and below it, the lights, sky and lightmaps, the avatars, and where players arrive in a world."
category: scene
tags: [unity, scene, overview, summary, world, avatar, objects]
params:
  - {name: depth, type: integer, required: false, desc: "Levels of the hierarchy to describe, default 1 = only the objects at the top"}
  - {name: maxObjects, type: integer, required: false, desc: "Default 60"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
double[] Say(Vector3 v) => new[] { Math.Round(v.x, 2), Math.Round(v.y, 2), Math.Round(v.z, 2) };
int depth = Math.Max(1, (int?)args["depth"] ?? 1), left = Math.Max(1, (int?)args["maxObjects"] ?? 60), leftOut = 0;
string Parts(IEnumerable<Component> all) { var s = string.Join(", ", all.Where(c => c == null || !(c is Transform || c is MeshFilter || c is CanvasRenderer)).GroupBy(c => c == null ? "missing script" : c.GetType().Name).OrderByDescending(g => g.Count()).Take(12).Select(g => g.Count() == 1 ? g.Key : g.Count() + " " + g.Key)); return s == "" ? null : s; }
object[] Describe(IEnumerable<Transform> list, int level)
{
    var found = new List<object>();
    foreach (var t in list)
    {
        if (left-- <= 0) { leftOut++; continue; }
        Bounds? box = null; foreach (var r in t.GetComponentsInChildren<Renderer>()) if (r.enabled) { var b = r.bounds; if (box is Bounds a) b.Encapsulate(a); box = b; }
        found.Add(new { t.name, active = t.gameObject.activeSelf ? (bool?)null : false, position = Say(t.position), rotation = t.rotation == Quaternion.identity ? null : Say(t.eulerAngles), size = box is Bounds all ? Say(all.size) : null, on = Parts(t.GetComponents<Component>()), below = Parts(t.Cast<Transform>().SelectMany(c => c.GetComponentsInChildren<Component>(true))),
            childCount = t.childCount == 0 ? (int?)null : t.childCount, children = level < depth && t.childCount > 0 ? Describe(t.Cast<Transform>(), level + 1) : null });
    }
    return found.ToArray();
}
Component[] All(Type type) => type == null ? new Component[0] : UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>().ToArray();
var scenes = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s => s.isLoaded && !s.isSubScene).Select(s => new { scene = s.path == "" ? "(never saved)" : s.path, unsavedChanges = s.isDirty, objects = Describe(s.GetRootGameObjects().Where(g => (g.hideFlags & HideFlags.HideInHierarchy) == 0).Select(g => g.transform), 1) }).ToArray();
var lights = All(typeof(Light)).Cast<Light>().ToArray(); var worldType = T("VRC.SDK3.Components.VRCSceneDescriptor"); var world = All(worldType).FirstOrDefault(); object Of(string n) => worldType.GetField(n).GetValue(world);
return new { success = true, scenes, objectsLeftOut = leftOut > 0 ? leftOut : (int?)null, lights = lights.Take(20).Select(l => new { l.name, active = l.isActiveAndEnabled ? (bool?)null : false, type = l.type.ToString(), mode = l.lightmapBakeType.ToString(), intensity = Math.Round(l.intensity, 2), color = "#" + ColorUtility.ToHtmlStringRGB(l.color) }).ToArray(), moreLights = lights.Length > 20 ? lights.Length - 20 : (int?)null,
    sky = RenderSettings.skybox != null ? RenderSettings.skybox.name : null, ambient = RenderSettings.ambientMode.ToString(), fog = RenderSettings.fog, lightmaps = LightmapSettings.lightmaps.Length, cameras = All(typeof(Camera)).Select(c => c.name).Take(10).ToArray(), avatars = All(T("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor")).Select(a => a.name + (a.gameObject.activeInHierarchy ? "" : " (inactive)")).ToArray(),
    worldDescriptor = world == null ? null : new { world.name, spawnPoints = ((Transform[])Of("spawns") ?? new Transform[0]).Where(s => s != null).Select(s => new { s.name, position = Say(s.position) }).ToArray(), respawnHeightY = Of("RespawnHeightY") } };
```
