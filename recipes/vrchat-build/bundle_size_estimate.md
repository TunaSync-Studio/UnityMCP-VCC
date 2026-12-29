---
name: bundle_size_estimate
old_tool: bundle_size_estimate
request_type: bundleSizeEstimate
description: "Estimate the uncompressed size of the open world scene for the present build target: textures, lightmaps, meshes, audio and animations, inactive objects included, those with the tag EditorOnly not. Lists the 20 largest assets, each with an object that uses it. VRChat limits only the download of worlds for Android and iOS (100 MB)."
category: vrchat-build
tags: [vrchat, world, size, upload-limit, download, too-large]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var storage = typeof(Editor).Assembly.GetType("UnityEditor.TextureUtil").GetMethod("GetStorageMemorySizeLong");
long Size(UnityEngine.Object o) => o is Texture t ? (long)storage.Invoke(null, new object[] { t }) : o is AudioClip a ? (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(a)) is AudioImporter i ? Convert.ToInt64(typeof(AudioImporter).GetProperty("compSize", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?.GetValue(i) ?? 0) : 0) : o is Mesh || o is AnimationClip ? UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(o) : 0;
double MB(long bytes) => Math.Round(bytes / 1048576.0, 1);
var limit = T("VRC.ValidationHelpers")?.GetMethod("GetAssetBundleSizeLimit"); bool mobile = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android || EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS;
double? Limit(string what, bool compressed) { if (limit == null) return null; int v = (int)limit.Invoke(null, new object[] { Enum.Parse(limit.GetParameters()[0].ParameterType, what), mobile, compressed }); return v < 0 ? (double?)null : MB(v); }
object Report(Dictionary<UnityEngine.Object, string> users, string what)
{
    var list = users.Keys.Select(o => (o, size: Size(o))).Where(x => x.size > 0).ToList(); long total = list.Sum(x => x.size);
    object Kind(Func<UnityEngine.Object, bool> f) => new { count = list.Count(x => f(x.o)), megabytes = MB(list.Where(x => f(x.o)).Sum(x => x.size)) };
    double? uncompressed = Limit(what, false);
    return new { success = true, platform = mobile ? "mobile (" + EditorUserBuildSettings.activeBuildTarget + ")" : "PC", uncompressedMB = MB(total), textures = Kind(o => o is Texture), meshes = Kind(o => o is Mesh), audio = Kind(o => o is AudioClip), animations = Kind(o => o is AnimationClip),
        limitUncompressedMB = uncompressed, overUncompressedLimit = uncompressed != null ? MB(total) > uncompressed : (bool?)null, limitDownloadMB = Limit(what, true), largest = list.OrderByDescending(x => x.size).Take(20).Select(x => new { megabytes = MB(x.size), type = x.o.GetType().Name, asset = AssetDatabase.GetAssetPath(x.o) is string p && p != "" ? p : x.o.name, usedBy = users[x.o] }).ToArray(),
        note = "Estimate of the uncompressed files, for the present build target. Crunched textures count as they are stored; on the graphics card they take more. The download is compressed and smaller; only a build shows it. A limit of null means that VRChat has none." };
}
var used = new Dictionary<UnityEngine.Object, string>(); var followed = new HashSet<UnityEngine.Object>();
void Use(IEnumerable<UnityEngine.Object> objects, string by) { foreach (var o in objects) if (o != null && !used.ContainsKey(o)) used[o] = by; }
bool InBuild(Transform t) { for (; t != null; t = t.parent) if (t.CompareTag("EditorOnly")) return false; return true; }
// An instance leads to its prefab, too, and with it to all that it has replaced or removed: that is not in the build.
var links = new HashSet<string> { "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset", "m_GameObject", "m_Script" };
void Walk(GameObject root, string by)
{
    foreach (var t in root.GetComponentsInChildren<Transform>(true).Where(InBuild)) foreach (var c in t.GetComponents<Component>())
    {
        if (c == null || c is Transform) continue;
        using (var data = new SerializedObject(c))
        {
            // Managed reference IDs are local to the object being serialized.
            HashSet<long> seen = null;
            var p = data.GetIterator(); bool into = true;
            while (p.Next(into))
            {
                if (p.propertyType == SerializedPropertyType.ManagedReference)
                {
                    into = (seen ??= new HashSet<long>()).Add(p.managedReferenceId);
                    continue;
                }
                into = p.propertyType != SerializedPropertyType.String; if (p.propertyType != SerializedPropertyType.ObjectReference || links.Contains(p.name)) continue;
                var o = p.objectReferenceValue; if (o == null) continue; var part = o as GameObject ?? (o as Component)?.gameObject; string at = by ?? AnimationUtility.CalculateTransformPath(t, null);
                if (part != null) { if (EditorUtility.IsPersistent(part) && followed.Add(part.transform.root.gameObject)) Walk(part.transform.root.gameObject, at); } // a prefab that a script makes copies of
                else if (followed.Add(o)) Use(EditorUtility.CollectDependencies(new[] { o }), at);
            }
        }
    }
}
var scene = SceneManager.GetActiveScene(); foreach (var g in scene.GetRootGameObjects()) Walk(g, null);
Use(LightmapSettings.lightmaps.SelectMany(l => new UnityEngine.Object[] { l.lightmapColor, l.lightmapDir, l.shadowMask }), "(lightmaps)");
if (RenderSettings.skybox != null) Use(EditorUtility.CollectDependencies(new UnityEngine.Object[] { RenderSettings.skybox }), "(sky)");
Use(new UnityEngine.Object[] { RenderSettings.customReflectionTexture }, "(reflections)"); if (Lightmapping.lightingDataAsset != null) Use(EditorUtility.CollectDependencies(new UnityEngine.Object[] { Lightmapping.lightingDataAsset }).OfType<Texture>(), "(lighting data)");
return Report(used, "World");
```
