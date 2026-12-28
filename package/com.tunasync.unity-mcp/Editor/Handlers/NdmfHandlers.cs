// ndmf.bake job executor. Entire file is compile-gated on MCP_NDMF
// (versionDefines: nadena.dev.ndmf present). NDMF is accessed via reflection
// (legacy BakeHandler pattern: nadena.dev.ndmf.AvatarProcessor,
// ProcessAvatar/ManualBakeAvatar(GameObject)) so the asmdef reference list
// stays empty. Unlike the legacy handler this runs inline in the job (no
// delayCall fire-and-forget): clone -> process -> save as prefab.
#if MCP_NDMF
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor
{
    internal static class NdmfHandlers
    {
        public static void RegisterAll()
        {
            JobManager.RegisterExecutor(new NdmfBakeExecutor());
        }
    }

    internal sealed class NdmfBakeExecutor : IJobExecutor
    {
        public string Method => "ndmf.bake";

        public Task<object> Run(JobContext ctx)
        {
            string avatarPath = ReadString(ctx.Params, "avatarPath");
            if (string.IsNullOrEmpty(avatarPath))
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams, "ndmf.bake: 'avatarPath' is required");
            }
            string outputDir = ReadString(ctx.Params, "outputDir");

            // Resolve the NDMF entry point first (fail fast).
            MethodInfo process = FindProcessMethod();
            if (process == null)
            {
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "NDMF AvatarProcessor.ProcessAvatar/ManualBakeAvatar(GameObject) not found");
            }

            // Resolve the source avatar: scene hierarchy path first, then asset path.
            GameObject source = HandlerUtil.FindSceneObjectByPath(avatarPath);
            GameObject clone;
            string baseName;
            if (source != null)
            {
                baseName = source.name;
                ctx.Report(5, "cloning scene avatar '" + baseName + "'", "clone");
                clone = UnityEngine.Object.Instantiate(source);
            }
            else if (avatarPath.StartsWith("Assets/", StringComparison.Ordinal))
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(avatarPath);
                if (prefab == null)
                {
                    throw new McpHandlerException(ErrorCodes.InvalidParams,
                        "ndmf.bake: no GameObject at asset path '" + avatarPath + "'");
                }
                baseName = prefab.name;
                ctx.Report(5, "instantiating prefab '" + baseName + "'", "clone");
                clone = UnityEngine.Object.Instantiate(prefab);
            }
            else
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams,
                    "ndmf.bake: avatar not found at scene path or asset path '" + avatarPath + "'");
            }

            string sanitizedBase = SanitizeName(baseName);
            clone.name = sanitizedBase + "_baked";

            try
            {
                // The destination is validated BEFORE the (long) bake: it is
                // also where NDMF now writes the generated assets (below).
                if (string.IsNullOrEmpty(outputDir))
                {
                    outputDir = "Assets/UnityMCP_Bakes/" + sanitizedBase + "_" +
                                DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
                }
                outputDir = outputDir.Replace('\\', '/').TrimEnd('/');
                // L-17 (audit): an unvalidated outputDir could create
                // directories anywhere on disk. Bakes are assets; the
                // destination must stay inside Assets/ with no traversal.
                if (!outputDir.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)
                    || outputDir.Contains(".."))
                {
                    throw new McpHandlerException(ErrorCodes.InvalidParams,
                        "ndmf.bake: outputDir must be a project-relative path under Assets/ " +
                        "without '..' (got '" + outputDir + "')");
                }
                EnsureAssetFolder(outputDir);
                // Unique per bake: NDMF deletes <root>/<avatar name> when it
                // exists, so a reused root would break the previous bake.
                string generatedRoot = AssetDatabase.GenerateUniqueAssetPath(outputDir + "/Generated");

                // Long synchronous main-thread call by design (real bakes are heavy;
                // ping/sys.status stay answerable on the transport thread).
                ctx.Report(25, "running NDMF processing", "process");
                object[] reportsBefore = ErrorReports();
                bool generatedRedirected;
                string[] logged;
                using (IDisposable scope = OverrideGeneratedAssetsRoot(generatedRoot))
                using (LogCapture.LogScope logs = LogCapture.BeginScope())
                {
                    generatedRedirected = scope != null;
                    process.Invoke(null, new object[] { clone });
                    logged = logs.ErrorMessages();
                }

                ctx.Report(75, "saving baked prefab", "save");
                string prefabPath = AssetDatabase.GenerateUniqueAssetPath(
                    outputDir + "/" + clone.name + ".prefab");
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(clone, prefabPath);
                if (saved == null)
                {
                    throw new McpHandlerException(ErrorCodes.HandlerException,
                        "ndmf.bake: SaveAsPrefabAsset failed for '" + prefabPath + "'");
                }
                AssetDatabase.SaveAssets();

                int gameObjects = clone.GetComponentsInChildren<Transform>(true).Length;
                List<KeyValuePair<GameObject, Mesh>> drawn = DrawnMeshes(clone);

                bool blocksUpload;
                List<object> problems = ProblemsSince(reportsBefore, out blocksUpload);
                List<object> broken = BrokenMeshes(drawn);
                ctx.Report(100, "done", "save");
                return Task.FromResult<object>(new
                {
                    outputPrefabPath = prefabPath,
                    // Meshes/materials/controllers the prefab references.
                    generatedAssetsPath = generatedRedirected ? generatedRoot : null,
                    problems,
                    // Not every tool tells NDMF about it when something goes wrong.
                    consoleErrors = logged.Length == 0 ? null : logged.Distinct().Take(10)
                        .Select(m => m.Length > 500 ? m.Substring(0, 500) + " ..." : m).ToArray(),
                    brokenMeshes = broken.Count > 0 ? broken : null,
                    note = blocksUpload
                        ? "NDMF reported an Error or InternalError: a VRChat upload of this avatar would stop " +
                          "there. The prefab was saved, but something in it is missing or wrong."
                        : broken.Count > 0
                        ? "The build left meshes with broken vertices (NaN) in the avatar: parts of them are missing " +
                          "or flicker. The tool that made them is the cause, most often a mesh simplifier."
                        : logged.Length > 0
                        ? "Errors were logged while the avatar was built. Look at the result before you trust it."
                        : null,
                    stats = new
                    {
                        gameObjects,
                        meshes = drawn.Select(d => d.Value).Distinct().Count(),
                        triangles = drawn.Sum(d => Triangles(d.Value)),
                    },
                });
            }
            catch (TargetInvocationException tie)
            {
                Exception inner = tie.InnerException ?? tie;
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "NDMF processing failed: " + inner.GetType().Name + ": " + inner.Message);
            }
            finally
            {
                if (clone != null) UnityEngine.Object.DestroyImmediate(clone);
            }
        }

        public bool CanResume(JobRecord record) => false;

        public Task<object> Resume(JobRecord record, JobContext ctx)
            => throw new NotSupportedException("ndmf.bake does not resume");

        // ---- internals ------------------------------------------------------

        /// <summary>
        /// AvatarProcessor.ProcessAvatar(GameObject) saves the generated assets
        /// (meshes, materials, animator controllers) under NDMF's TEMPORARY
        /// root, Packages/nadena.dev.ndmf/__Generated, which NDMF wipes after
        /// every VRChat avatar build and per avatar name on the next bake -
        /// leaving earlier baked prefabs with missing references. The public
        /// OverrideTemporaryDirectoryScope (NDMF 0.1+) redirects generation next
        /// to the baked prefab. Null (old behavior) when it cannot be created.
        /// </summary>
        private static IDisposable OverrideGeneratedAssetsRoot(string assetRoot)
        {
            Type scopeType = HandlerUtil.FindType("nadena.dev.ndmf.OverrideTemporaryDirectoryScope");
            if (scopeType == null) return null;
            try
            {
                return Activator.CreateInstance(scopeType, new object[] { assetRoot }) as IDisposable;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[UnityMCP] ndmf.bake: could not redirect NDMF generated assets (" +
                                 ex.Message + "); they stay in NDMF's temporary folder.");
                return null;
            }
        }

        /// <summary>
        /// NDMF's plugins do not throw when something goes wrong: NDMF notes it in
        /// a report, shows that in its own window, and carries on with the rest.
        /// Null when this NDMF keeps no reports (before 1.3).
        /// </summary>
        private static object[] ErrorReports()
        {
            Type type = HandlerUtil.FindType("nadena.dev.ndmf.ErrorReport");
            FieldInfo reports = type == null ? null : type.GetField("Reports",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            IEnumerable all = reports == null ? null : reports.GetValue(null) as IEnumerable;
            return all == null ? null : all.Cast<object>().ToArray();
        }

        /// <summary>What this bake has reported; null when that is unknown.</summary>
        private static List<object> ProblemsSince(object[] before, out bool blocksUpload)
        {
            blocksUpload = false;
            object[] reports = ErrorReports();
            Type type = HandlerUtil.FindType("nadena.dev.ndmf.IError");
            if (before == null || reports == null || type == null) return null;
            List<object> problems = new List<object>();
            try
            {
                foreach (object report in reports.Where(r => Array.IndexOf(before, r) < 0))
                {
                    foreach (object at in (IEnumerable)HandlerUtil.GetFieldOrProp(report, "Errors"))
                    {
                        object error = HandlerUtil.GetFieldOrProp(at, "TheError");
                        string severity = type.GetProperty("Severity").GetValue(error, null).ToString();
                        if (severity == "Error" || severity == "InternalError") blocksUpload = true;
                        string message = (string)type.GetMethod("ToMessage").Invoke(error, null) ?? "";
                        IEnumerable objects = HandlerUtil.GetFieldOrProp(error, "References") as IEnumerable;
                        problems.Add(new
                        {
                            severity,
                            message = message.Length > 1000 ? message.Substring(0, 1000) + " ..." : message,
                            plugin = HandlerUtil.GetFieldOrProp(
                                HandlerUtil.GetFieldOrProp(at, "Plugin"), "DisplayName") as string,
                            pass = HandlerUtil.GetFieldOrProp(at, "PassName") as string,
                            objects = objects == null ? null
                                : objects.Cast<object>().Select(o => o.ToString()).Distinct().Take(20).ToArray(),
                        });
                    }
                }
                return problems;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[UnityMCP] ndmf.bake: NDMF's error report could not be read: " + ex.Message);
                return null;
            }
        }

        private static MethodInfo FindProcessMethod()
        {
            Type processor = HandlerUtil.FindType("nadena.dev.ndmf.AvatarProcessor");
            if (processor == null) return null;
            MethodInfo[] methods = processor.GetMethods(BindingFlags.Public | BindingFlags.Static);
            // Prefer ProcessAvatar; ManualBakeAvatar is the menu-facing variant.
            for (int pass = 0; pass < 2; pass++)
            {
                string name = pass == 0 ? "ProcessAvatar" : "ManualBakeAvatar";
                for (int i = 0; i < methods.Length; i++)
                {
                    if (methods[i].Name != name) continue;
                    ParameterInfo[] prms = methods[i].GetParameters();
                    if (prms.Length == 1 && prms[0].ParameterType == typeof(GameObject))
                    {
                        return methods[i];
                    }
                }
            }
            return null;
        }

        private static void EnsureAssetFolder(string assetDir)
        {
            if (AssetDatabase.IsValidFolder(assetDir)) return;
            string full = Path.Combine(McpEditorInfo.ProjectPath, assetDir);
            Directory.CreateDirectory(full);
            AssetDatabase.Refresh();
        }

        /// <summary>Every object with a mesh, the ones that are switched off as well: VRChat counts those, too.</summary>
        private static List<KeyValuePair<GameObject, Mesh>> DrawnMeshes(GameObject root)
        {
            List<KeyValuePair<GameObject, Mesh>> drawn = new List<KeyValuePair<GameObject, Mesh>>();
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                Mesh mesh = skinned != null ? skinned.sharedMesh : filter != null ? filter.sharedMesh : null;
                if (mesh != null) drawn.Add(new KeyValuePair<GameObject, Mesh>(renderer.gameObject, mesh));
            }
            return drawn;
        }

        private static long Triangles(Mesh mesh)
        {
            long corners = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                if (mesh.GetTopology(i) == MeshTopology.Triangles) corners += mesh.GetIndexCount(i);
            }
            return corners / 3;
        }

        private static List<object> BrokenMeshes(List<KeyValuePair<GameObject, Mesh>> drawn)
        {
            List<object> broken = new List<object>();
            HashSet<Mesh> seen = new HashSet<Mesh>();
            foreach (KeyValuePair<GameObject, Mesh> d in drawn)
            {
                if (!seen.Add(d.Value)) continue;
                int vertices = BrokenVertices(d.Value);
                if (vertices == 0) continue;
                broken.Add(new
                {
                    at = HandlerUtil.GetHierarchyPath(d.Key.transform),
                    mesh = d.Value.name,
                    brokenVertices = vertices,
                    of = d.Value.vertexCount,
                });
            }
            return broken;
        }

        /// <summary>How many vertices have no place. Also reads meshes that are imported without Read/Write.</summary>
        internal static int BrokenVertices(Mesh mesh)
        {
            if (mesh.vertexCount == 0) return 0;
            int broken = 0;
            using (Mesh.MeshDataArray data = MeshUtility.AcquireReadOnlyMeshData(mesh))
            using (NativeArray<Vector3> places = new NativeArray<Vector3>(mesh.vertexCount, Allocator.Temp))
            {
                data[0].GetVertices(places);
                foreach (Vector3 place in places)
                {
                    float sum = place.x + place.y + place.z;
                    if (float.IsNaN(sum) || float.IsInfinity(sum)) broken++;
                }
            }
            return broken;
        }

        private static string SanitizeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "avatar";
            char[] invalid = Path.GetInvalidFileNameChars();
            char[] chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                for (int j = 0; j < invalid.Length; j++)
                {
                    if (chars[i] == invalid[j])
                    {
                        chars[i] = '_';
                        break;
                    }
                }
            }
            return new string(chars);
        }

        private static string ReadString(JObject p, string name)
        {
            JToken t = p != null ? p[name] : null;
            return t != null && t.Type != JTokenType.Null ? t.Value<string>() : null;
        }
    }
}
#endif
