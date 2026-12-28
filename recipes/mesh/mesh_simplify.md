---
name: mesh_simplify
old_tool: mesh_simplify
request_type: meshSimplify
description: "Reduce the triangles of a mesh with a tool that is in the project. Meshia Mesh Simplification and NDMF Mesh Simplifier get a component on the object and reduce only the avatar that is built; the answer says how many triangles that leaves. With outputPath the simpler mesh is written as a new asset and put on the object."
category: mesh
tags: [unity, mesh, simplify, decimate, triangles, polygon, ndmf]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active object with a mesh; empty = the selected one"}
  - {name: quality, type: number, required: false, desc: "Share of the triangles to keep, between 0 and 1; default 0.5"}
  - {name: tool, type: string, required: false, desc: "enum: meshia|ndmf-mesh-simplifier|unity-mesh-simplifier - empty = the first that is in the project"}
  - {name: outputPath, type: string, required: false, desc: "New .asset file for the simpler mesh, e.g. Assets/MyAvatar/Hat_light.asset; empty = the component does it in the build. unity-mesh-simplifier always needs it"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
using Unity.Collections;
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var tools = new (string name, Type type)[] { ("meshia", T("Meshia.MeshSimplification.Ndmf.MeshiaMeshSimplifier")), ("ndmf-mesh-simplifier", T("jp.lilxyzw.ndmfmeshsimplifier.runtime.NDMFMeshSimplifier")), ("unity-mesh-simplifier", T("UnityMeshSimplifier.MeshSimplifier")) }.Where(x => x.type != null).ToArray();
if (tools.Length == 0) return new { success = false, error = "no tool for this is in the project. For avatars add Meshia Mesh Simplification or NDMF Mesh Simplifier with the Creator Companion; for any mesh there is UnityMeshSimplifier" };
string wanted = (string)args["tool"], outputPath = (string)args["outputPath"]; var use = string.IsNullOrEmpty(wanted) ? tools[0] : tools.FirstOrDefault(x => x.name == wanted); if (use.type == null) return new { success = false, error = wanted + " is not in this project; there is: " + string.Join(", ", tools.Select(x => x.name)) };
float quality = (float?)args["quality"] ?? 0.5f; if (quality <= 0 || quality >= 1) return new { success = false, error = "quality is the share of the triangles to keep, between 0 and 1" };
var go = Resolve((string)args["targetName"]); if (go == null) return new { success = false, error = "targetName required, or select an object" };
var skinned = go.GetComponent<SkinnedMeshRenderer>(); var filter = go.GetComponent<MeshFilter>(); var mesh = skinned != null ? skinned.sharedMesh : filter != null ? filter.sharedMesh : null; if (mesh == null || go.GetComponent<Renderer>() == null) return new { success = false, error = go.name + " has no mesh that is drawn" };
bool inBuild = string.IsNullOrEmpty(outputPath), component = use.name != "unity-mesh-simplifier";
if (inBuild ? !component : !outputPath.StartsWith("Assets/") || !outputPath.EndsWith(".asset") || File.Exists(outputPath)) return new { success = false, error = "outputPath required: a new .asset file in Assets/ for the mesh" };
if (!inBuild && !mesh.isReadable) return new { success = false, error = "turn on Read/Write in the import settings of the model first" };

long Triangles(Mesh m) => Enumerable.Range(0, m.subMeshCount).Where(i => m.GetTopology(i) == MeshTopology.Triangles).Sum(i => (long)m.GetIndexCount(i)) / 3;
(Vector3[] places, int[][] corners) Read(Mesh m) // also without Read/Write
{
    using var all = MeshUtility.AcquireReadOnlyMeshData(m); var data = all[0]; using var v = new NativeArray<Vector3>(m.vertexCount, Allocator.Temp); data.GetVertices(v);
    return (v.ToArray(), Enumerable.Range(0, m.subMeshCount).Select(i => { if (m.GetTopology(i) != MeshTopology.Triangles) return null; using var c = new NativeArray<int>((int)m.GetIndexCount(i), Allocator.Temp); data.GetIndices(c, i); return c.ToArray(); }).ToArray());
}
int Broken(Mesh m) => Read(m).places.Count(p => float.IsNaN(p.x + p.y + p.z) || float.IsInfinity(p.x + p.y + p.z));
bool Flat(Vector3 a, Vector3 b, Vector3 c) => Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-30f;

// Triangles without area are invisible, but one of them can be enough for Meshia to spoil every vertex around it.
long before = Triangles(mesh); var (places, corners) = Read(mesh);
var flat = corners.SelectMany((c, part) => c == null ? new (int part, int at)[0] : Enumerable.Range(0, c.Length / 3).Where(t => Flat(places[c[3 * t]], places[c[3 * t + 1]], places[c[3 * t + 2]])).Select(t => (part, at: t))).ToHashSet();
int opened = 0; // by a blend shape: those have to stay
if (flat.Count > 0 && mesh.isReadable && mesh.blendShapeCount > 0)
{
    var by = new Vector3[mesh.vertexCount]; var open = new HashSet<(int part, int at)>();
    for (int s = 0; s < mesh.blendShapeCount; s++) for (int f = 0; f < mesh.GetBlendShapeFrameCount(s); f++) { mesh.GetBlendShapeFrameVertices(s, f, by, null, null); open.UnionWith(flat.Where(t => { var c = corners[t.part]; int i = c[3 * t.at], j = c[3 * t.at + 1], k = c[3 * t.at + 2]; return !Flat(places[i] + by[i], places[j] + by[j], places[k] + by[k]); })); }
    opened = open.Count; flat.ExceptWith(open);
}
string other = tools.Any(x => x.name == "ndmf-mesh-simplifier") ? " The tool ndmf-mesh-simplifier does not mind them." : "";
if (use.name == "meshia" && opened > 0) return new { success = false, error = "nothing was changed: " + opened + " triangles of this mesh have an area only in a blend shape. Meshia can make broken vertices of them, and then parts of the mesh disappear." + other };
if (use.name == "meshia" && inBuild && flat.Count > 0) return new { success = false, error = "nothing was changed: " + flat.Count + " triangles of this mesh have no area. Meshia can make broken vertices of them, and then parts of the mesh disappear. With outputPath this recipe leaves them out and writes the simpler mesh as a new asset." + other };

void Set(Component c)
{
    var so = new SerializedObject(c);
    if (use.name == "meshia") { var unit = so.FindProperty("target.Kind"); int i = Array.IndexOf(unit.enumNames, "RelativeTriangleCount"); unit.enumValueIndex = i < 0 ? 0 : i; so.FindProperty("target.Value").floatValue = quality; } else so.FindProperty("quality").floatValue = quality;
    so.ApplyModifiedProperties();
}
var existing = component ? go.GetComponent(use.type) : null;
Mesh Simplify(Mesh from) // null when this version of the tool cannot be asked
{
    if (!component)
    {
        var simplifier = Activator.CreateInstance(use.type); use.type.GetMethod("Initialize", new[] { typeof(Mesh) }).Invoke(simplifier, new object[] { from }); use.type.GetMethod("SimplifyMesh", new[] { typeof(float) }).Invoke(simplifier, new object[] { quality });
        return (Mesh)use.type.GetMethod("ToMesh", Type.EmptyTypes).Invoke(simplifier, null);
    }
    var hidden = new GameObject("UnityMCP_Simplify") { hideFlags = HideFlags.HideAndDontSave };
    try
    {
        hidden.AddComponent<MeshRenderer>(); var settings = hidden.AddComponent(use.type); if (existing != null) EditorUtility.CopySerialized(existing, settings); Set(settings);
        if (use.name == "meshia")
        {
            var way = (T("Meshia.MeshSimplification.Editor.EditorMeshSimplifier") ?? T("Meshia.MeshSimplification.MeshSimplifier"))?.GetMethods().FirstOrDefault(m => m.Name == "Simplify" && m.GetParameters().Length == 4); if (way == null) return null;
            var small = new Mesh(); way.Invoke(null, new[] { from, use.type.GetField("target").GetValue(settings), use.type.GetField("options").GetValue(settings), small }); return small;
        }
        return (Mesh)T("jp.lilxyzw.ndmfmeshsimplifier.NDMF.NDMFPlugin")?.GetMethod("Simplify", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(null, new object[] { settings, from });
    }
    finally { UnityEngine.Object.DestroyImmediate(hidden); }
}
string Spoiled(int vertices) => "nothing was changed: " + use.name + " leaves " + vertices + " broken vertices in this mesh, and parts of it would disappear. Try another quality or tool";

if (inBuild)
{
    long asked = (long)Math.Round(before * quality); long? inTheBuild = null;
    if (before <= 500000)
    {
        var trial = Simplify(mesh);
        if (trial != null) { int bad = Broken(trial); inTheBuild = Triangles(trial); UnityEngine.Object.DestroyImmediate(trial); if (bad > 0) return new { success = false, error = Spoiled(bad) }; }
    }
    Set(existing != null ? existing : Undo.AddComponent(go, use.type));
    return new { success = true, target = go.name, tool = use.name, added = existing == null, quality, trianglesNow = before, trianglesInBuild = inTheBuild, note = "the mesh in the project stays as it is, only the avatar that is built gets the simpler one. " + (inTheBuild == null ? "About " + asked + " triangles were asked for, but not every mesh can be reduced that far: stats.triangles of ndmf_bake_run counts those of the whole avatar" : (inTheBuild > asked * 1.1 ? asked + " were asked for: the tool does not get further with this mesh. " : "") + "Look at it with camera_capture or ndmf_bake_run") };
}
var clean = mesh;
if (flat.Count > 0) { clean = UnityEngine.Object.Instantiate(mesh); foreach (var part in flat.GroupBy(t => t.part)) { var gone = part.Select(t => t.at).ToHashSet(); clean.SetIndices(corners[part.Key].Where((_, i) => !gone.Contains(i / 3)).ToArray(), MeshTopology.Triangles, part.Key, false); } }
var result = Simplify(clean); if (clean != mesh) UnityEngine.Object.DestroyImmediate(clean);
if (result == null) return new { success = false, error = "this version of " + use.name + " cannot be asked for a mesh; leave outputPath out" };
int spoiled = Broken(result); if (spoiled > 0) return new { success = false, error = Spoiled(spoiled) };
result.name = Path.GetFileNameWithoutExtension(outputPath); Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))); AssetDatabase.CreateAsset(result, outputPath);
if (skinned != null) { Undo.RecordObject(skinned, "MCP simpler mesh"); skinned.sharedMesh = result; } else { Undo.RecordObject(filter, "MCP simpler mesh"); filter.sharedMesh = result; }
string removedComponent = existing != null ? use.type.Name : null; if (existing != null) Undo.DestroyObjectImmediate(existing); // it would reduce the new mesh once more
return new { success = true, target = go.name, tool = use.name, quality, trianglesBefore = before, triangles = Triangles(result), leftOutWithoutArea = flat.Count, outputPath, blendShapes = result.blendShapeCount + " of " + mesh.blendShapeCount, removedComponent, note = "the old mesh is still in the project; Undo puts it back on the object" };
```
