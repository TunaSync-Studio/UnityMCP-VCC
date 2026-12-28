---
name: vrc_avatar_import_fix
old_tool: ""
request_type: ""
description: "Find the import settings that keep the VRChat SDK from building an avatar: textures without Streaming Mip Maps or over 8192, sounds without Load In Background, models without Read/Write or with calculated blend shape normals. fix: true corrects them, like Auto Fix in the SDK panel."
category: vrchat-avatar
tags: [vrchat, avatar, import, texture, mipmap, streaming, audio, read-write, auto-fix]
params:
  - {name: avatarName, type: string, required: false, desc: "Name of the avatar's active object, or of any object in it; empty = the selected object"}
  - {name: fix, type: boolean, required: false, desc: "true = change the import settings, which imports these files again; default false = only list them"}
kind: recipe
sync: job
requires: [vrcsdk]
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
var avatar = Avatar((string)args["avatarName"]); bool fix = (bool?)args["fix"] ?? false;
var legacy = typeof(ModelImporter).GetProperty("legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
// What the SDK looks at. Icons of menus and tools need none of this, nor what is EditorOnly.
bool Built(Component c) { for (var t = c.transform; t != null; t = t.parent) if (t.CompareTag("EditorOnly")) return false; return true; }
IEnumerable<C> All<C>() where C : Component => avatar.GetComponentsInChildren<C>(true).Where(c => Built(c));
object Field(object o, string n) => o?.GetType().GetField(n)?.GetValue(o); IEnumerable<object> Items(object o, string n) => (Field(o, n) as System.Collections.IEnumerable)?.Cast<object>() ?? new object[0];
var assets = new HashSet<UnityEngine.Object>();
foreach (var m in All<Renderer>().SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct()) foreach (int id in m.GetTexturePropertyNameIDs()) assets.Add(m.GetTexture(id));
foreach (var s in All<AudioSource>()) assets.Add(s.clip);
foreach (var layer in Items(avatar.GetComponent(T("VRC.SDK3.Avatars.Components.VRCAvatarDescriptor")), "baseAnimationLayers")) if (Field(layer, "animatorController") is UnityEditor.Animations.AnimatorController c && c != null) foreach (var b in c.GetBehaviours<StateMachineBehaviour>()) foreach (var clip in Items(b, "Clips")) assets.Add(clip as AudioClip);
foreach (var s in All<SkinnedMeshRenderer>()) assets.Add(s.sharedMesh); foreach (var f in All<MeshFilter>()) assets.Add(f.sharedMesh);
foreach (var p in All<ParticleSystemRenderer>()) { var own = new Mesh[p.meshCount]; p.GetMeshes(own); assets.UnionWith(own); }

var found = new SortedDictionary<string, List<string>>(StringComparer.Ordinal); var importers = new List<AssetImporter>();
foreach (var asset in assets.Where(a => a != null))
{
    string path = AssetDatabase.GetAssetPath(asset); if (string.IsNullOrEmpty(path) || found.ContainsKey(path)) continue;
    var importer = AssetImporter.GetAtPath(path); var wrong = new List<string>();
    if (asset is Texture && importer is TextureImporter texture && texture.mipmapEnabled && !texture.streamingMipmaps) { wrong.Add("Streaming Mip Maps is off"); if (fix) texture.streamingMipmaps = true; }
    if (asset is Texture && importer is TextureImporter large && large.maxTextureSize > 8192) { wrong.Add("Max Size is over 8192"); if (fix) large.maxTextureSize = 8192; }
    if (asset is AudioClip clip && importer is AudioImporter sound && clip.loadType == AudioClipLoadType.DecompressOnLoad && !clip.loadInBackground) { wrong.Add("Load In Background is off"); if (fix) sound.loadInBackground = true; }
    if (asset is Mesh && importer is ModelImporter model)
    {
        if (!model.isReadable) { wrong.Add("Read/Write is off"); if (fix) model.isReadable = true; }
        if (legacy != null && model.importBlendShapeNormals == ModelImporterNormals.Calculate && !(bool)legacy.GetValue(model)) { wrong.Add("Blend Shape Normals are calculated, without Legacy Blend Shape Normals"); if (fix) legacy.SetValue(model, true); }
    }
    if (wrong.Count > 0) { found[path] = wrong; importers.Add(importer); }
}
if (fix) { AssetDatabase.StartAssetEditing(); try { foreach (var importer in importers) importer.SaveAndReimport(); } finally { AssetDatabase.StopAssetEditing(); } }
return new { success = true, avatar = avatar.name, files = found.Count, changed = fix ? found.Count : 0, list = found.Take(100).Select(f => new { path = f.Key, was = string.Join("; ", f.Value) }).ToArray(), next = found.Count == 0 ? "vrc_upload {dry_run: true} looks at everything else" : fix ? "vrc_upload {dry_run: true} says whether anything else is in the way" : "fix: true changes them" };
```
