---
name: vrc_avatar_build_size
old_tool: vrc_avatar_build_size
request_type: vrcAvatarBuildSize
description: "Estimate the uncompressed size of an avatar for the present build target from what it uses - textures, meshes, audio, animations - next to the SDK's limits (PC: 200 MB download, 500 MB uncompressed; Android and iOS: 10 and 40). Lists the 20 largest assets."
category: vrchat-avatar
tags: [vrchat, avatar, size, upload-limit, quest, pc, download, too-large]
params:
  - {name: avatarName, type: string, required: false, desc: "Name or path of an active object: an avatar, or only an outfit; empty = the selected object"}
kind: recipe
sync: sync
requires: []
qa: review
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
var storage = typeof(Editor).Assembly.GetType("UnityEditor.TextureUtil").GetMethod("GetStorageMemorySizeLong");
long Size(UnityEngine.Object o) => o is Texture t ? (long)storage.Invoke(null, new object[] { t }) : o is AudioClip a ? (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(a)) is AudioImporter i ? Convert.ToInt64(typeof(AudioImporter).GetProperty("compSize", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?.GetValue(i) ?? 0) : 0) : o is Mesh || o is AnimationClip ? UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(o) : 0;
double MB(long bytes) => Math.Round(bytes / 1048576.0, 1);
var limit = T("VRC.ValidationHelpers")?.GetMethod("GetAssetBundleSizeLimit"); bool mobile = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android || EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS;
double? Limit(string what, bool compressed) { if (limit == null) return null; int v = (int)limit.Invoke(null, new object[] { Enum.Parse(limit.GetParameters()[0].ParameterType, what), mobile, compressed }); return v < 0 ? (double?)null : MB(v); }
object Report(IEnumerable<UnityEngine.Object> objects, string what)
{
    var list = objects.Where(o => o != null).Distinct().Select(o => (o, size: Size(o))).Where(x => x.size > 0).ToList(); long total = list.Sum(x => x.size);
    object Kind(Func<UnityEngine.Object, bool> f) => new { count = list.Count(x => f(x.o)), megabytes = MB(list.Where(x => f(x.o)).Sum(x => x.size)) };
    double? uncompressed = Limit(what, false);
    return new { success = true, platform = mobile ? "mobile (" + EditorUserBuildSettings.activeBuildTarget + ")" : "PC", uncompressedMB = MB(total), textures = Kind(o => o is Texture), meshes = Kind(o => o is Mesh), audio = Kind(o => o is AudioClip), animations = Kind(o => o is AnimationClip),
        limitUncompressedMB = uncompressed, overUncompressedLimit = uncompressed != null ? MB(total) > uncompressed : (bool?)null, limitDownloadMB = Limit(what, true), largest = list.OrderByDescending(x => x.size).Take(20).Select(x => new { megabytes = MB(x.size), type = x.o.GetType().Name, asset = AssetDatabase.GetAssetPath(x.o) is string p && p != "" ? p : x.o.name }).ToArray(),
        note = "Estimate of the uncompressed size that VRChat limits, for the present build target. Crunched textures count as they are stored; what all of them take on the graphics card is textureMegabytes of vrc_avatar_audit. The download is compressed and smaller; only a build shows it. A limit of null means that VRChat has none." };
}
var avatar = Resolve((string)args["avatarName"]);
if (avatar == null) return new { success = false, error = "avatarName required, or select an object" };
return Report(EditorUtility.CollectDependencies(new UnityEngine.Object[] { avatar }), "Avatar");
```
