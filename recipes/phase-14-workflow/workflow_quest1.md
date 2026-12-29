---
name: workflow_quest1
old_tool: workflow_quest1
request_type: workflowQuest1
description: "Check whether an avatar or a world is ready and light enough for Quest, Android and iOS. Avatar: the materials with a shader that is not allowed there, and whether VRCQuestTools converts it; for its performance rank use the tool vrc_avatar_audit. World: triangles, textures, realtime lights and mirrors, against VRChat's advice."
category: phase-14-workflow
tags: [vrchat, avatar, world, quest, android, ios, mobile, shader, optimization, vrcquesttools]
params:
  - {name: avatarName, type: string, required: false, desc: "Name of the avatar's active object, or of any object in it; empty = the selected object. In a world project leave it out: the open scenes are checked"}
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
bool androidModule = BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android); string activeTarget = EditorUserBuildSettings.activeBuildTarget.ToString();
bool InBuild(Transform t) { for (; t != null; t = t.parent) if (t.CompareTag("EditorOnly")) return false; return true; }
object World()
{
    string At(Component c) => AnimationUtility.CalculateTransformPath(c.transform, null);
    Component[] All(Type type) => type == null ? new Component[0] : UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>().Where(c => InBuild(c.transform)).ToArray();
    long Triangles(Renderer r) { var m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null; return m == null ? 0 : Enumerable.Range(0, m.subMeshCount).Sum(i => (long)m.GetIndexCount(i) / 3); }
    int OnAndroid(Texture t) { var i = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) as TextureImporter; if (i == null) return 0; i.GetSourceTextureWidthAndHeight(out int w, out int h); var a = i.GetPlatformTextureSettings("Android"); return Math.Min(Math.Max(w, h), a.overridden ? a.maxTextureSize : i.maxTextureSize); }
    var renderers = All(typeof(Renderer)).Cast<Renderer>().Where(r => r.enabled).ToArray(); var shown = renderers.Where(r => r.gameObject.activeInHierarchy).ToArray(); long triangles = shown.Sum(Triangles);
    var materials = renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToArray();
    var large = materials.SelectMany(m => m.GetTexturePropertyNameIDs().Select(m.GetTexture)).Where(t => t != null).Distinct().Select(t => new { texture = AssetDatabase.GetAssetPath(t), size = OnAndroid(t) }).Where(x => x.size > 1024).OrderByDescending(x => x.size).ToArray();
    var lights = All(typeof(Light)).Cast<Light>().Where(l => l.isActiveAndEnabled && l.lightmapBakeType != LightmapBakeType.Baked).Select(At).ToArray();
    var probes = All(typeof(ReflectionProbe)).Cast<ReflectionProbe>().Where(p => p.isActiveAndEnabled && p.mode == UnityEngine.Rendering.ReflectionProbeMode.Realtime).Select(At).ToArray();
    var mirrors = All(T("VRC.SDK3.Components.VRCMirrorReflection")).Where(m => m.gameObject.activeInHierarchy).Select(At).ToArray(); int transparent = materials.Count(m => m.renderQueue >= 3000), effects = All(T("UnityEngine.Rendering.PostProcessing.PostProcessVolume")).Length;
    var toDo = new List<string>();
    if (!androidModule) toDo.Add("Android Build Support is missing: add the module to this Unity version in the Unity Hub, without it nothing can be built for Quest");
    if (triangles > 250000) toDo.Add("fewer triangles: VRChat advises about 250,000 for a whole world"); if (large.Length > 0) toDo.Add("smaller textures: VRChat advises 1024 at most; texture_compress_quest sets the size for Android only");
    if (lights.Length > 0) toDo.Add("realtime lights cost too much there: bake those that always shine; one that a switch turns on and off cannot be baked, leave it out on Android and let the switch change an emissive material instead"); if (probes.Length > 0) toDo.Add("bake the realtime reflection probes"); if (mirrors.Length > 0) toDo.Add("turn the mirrors off at the start: vrc_mirror_toggle_setup makes a switch"); if (effects > 0) toDo.Add("post processing does nothing on Android: look at the world without it");
    return new { success = true, world = SceneManager.GetActiveScene().name, toDo, androidModule, activeTarget, triangles, heaviest = shown.OrderByDescending(Triangles).Take(5).Select(r => At(r) + " " + Triangles(r)).ToArray(), renderers = shown.Length, materials = materials.Length, transparentMaterials = transparent,
        largeTextures = large.Length, largestTextures = large.Take(15).ToArray(), realtimeLights = lights, realtimeReflectionProbes = probes, mirrorsOnAtTheStart = mirrors, particleSystems = All(typeof(ParticleSystem)).Length, lightmaps = LightmapSettings.lightmaps.Length,
        note = "Players on Quest and Android find the world only after an upload of its own for them: build_target_switch to Android, then the tool vrc_upload with the same blueprint ID, after each change for both. The download may have 100 MB at most there: bundle_size_estimate shows what is large, only a build for Android shows the real size." };
}
if (T("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor") == null && T("VRC.SDK3.Components.VRCSceneDescriptor") != null) return string.IsNullOrEmpty((string)args["avatarName"]) ? World() : throw new ArgumentException("this is a world project: leave avatarName out, the open scenes are checked");
var avatar = Avatar((string)args["avatarName"]);
var allowed = T("VRC.SDKBase.Validation.AvatarValidation")?.GetField("ShaderWhiteList")?.GetValue(null) as string[]; var converter = T("KRT.VRCQuestTools.Components.AvatarConverterSettings");
if (allowed == null) return new { success = false, error = "the VRChat SDK in this project has no list of mobile shaders" };
var bad = avatar.GetComponentsInChildren<Renderer>(true).Where(x => InBuild(x.transform)).SelectMany(x => x.sharedMaterials).Where(m => m != null && m.shader != null && !allowed.Contains(m.shader.name)).Distinct().Select(m => new { material = m.name, shader = m.shader.name }).ToArray();
bool converts = converter != null && avatar.GetComponent(converter) != null;
return new { success = true, avatar = avatar.name, shadersReady = bad.Length == 0 || converts, notAllowedMaterials = bad, vrcQuestToolsInstalled = converter != null, convertedInTheBuild = converts, androidModule, activeTarget,
    note = "Players on Quest and Android see the avatar only after an upload of its own for them: build_target_switch to Android, then the tool vrc_upload with the same blueprint ID." };
```
