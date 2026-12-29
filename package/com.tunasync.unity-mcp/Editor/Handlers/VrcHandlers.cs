// VRChat SDK surface: vrc.upload job executor (avatars/worlds) and
// vrc.avatarAudit (avatars). Entire file is compile-gated on the VRC SDK
// versionDefines. All SDK access is reflection/name-based (legacy-proven
// pattern from UnityMCPPlugin VRCUploadHandler/VRCAuditHandler): the VRC SDK
// ships precompiled dlls that this asmdef deliberately does not reference.
// A real upload drives the SDK's public builder API
// (VRCSdkControlPanel.TryGetBuilder<IVRCSdk*BuilderApi>().BuildAndUpload).
#if MCP_VRCSDK3_AVATARS || MCP_VRCSDK3_WORLDS
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.UIElements;

namespace TunaSync.UnityMCP.Editor
{
    internal static class VrcHandlers
    {
        public static void RegisterAll()
        {
            JobManager.RegisterExecutor(new VrcUploadExecutor());
#if MCP_VRCSDK3_AVATARS
            Dispatcher.RegisterMethod("vrc.avatarAudit", false, AvatarAudit);
#endif
        }

#if MCP_VRCSDK3_AVATARS
        // ---- vrc.avatarAudit ------------------------------------------------

        private static readonly string[] AllChecks =
            { "performance", "physbones", "expressions", "viewpoint", "eyelook", "visemes", "quest" };

        private static Task<object> AvatarAudit(JObject p, RequestContext ctx)
        {
            Component descriptor;
            using (HandlerUtil.ResolvedObject resolved = ResolveAvatar(p, "vrc.avatarAudit", out descriptor))
            {
            GameObject avatar = descriptor.gameObject;

            string[] checks = ReadStringArray(p, "checks");
            if (checks == null || checks.Length == 0) checks = AllChecks;

            JObject result = DescribeAvatar(resolved, descriptor);
            // Measured once, on the first check that needs it.
            Lazy<object> stats = new Lazy<object>(() => CalculatePerformanceStats(avatar, false));
            JObject byCheck = new JObject();
            result["checks"] = byCheck;

            for (int i = 0; i < checks.Length; i++)
            {
                string check = (checks[i] ?? "").Trim();
                // Each check is independent: one failure must not kill the audit.
                try
                {
                    switch (check)
                    {
                        case "performance": byCheck[check] = CheckPerformance(avatar, descriptor, stats.Value); break;
                        case "physbones": byCheck[check] = CheckPhysBones(avatar, stats.Value); break;
                        case "expressions": byCheck[check] = CheckExpressions(descriptor); break;
                        case "viewpoint": byCheck[check] = CheckViewpoint(descriptor); break;
                        case "eyelook": byCheck[check] = CheckEyeLook(descriptor); break;
                        case "visemes": byCheck[check] = CheckVisemes(descriptor); break;
                        case "quest": byCheck[check] = CheckQuest(avatar); break;
                        default:
                            byCheck[check] = new JObject { ["error"] = "unknown check" };
                            break;
                    }
                }
                catch (Exception ex)
                {
                    byCheck[check] = new JObject { ["error"] = ex.GetType().Name + ": " + ex.Message };
                }
            }
            return Task.FromResult<object>(result);
            }
        }

        private static JToken CheckPerformance(GameObject avatar, Component descriptor, object stats)
        {
            JObject o = new JObject();
            if (stats == null)
            {
                o["error"] = "AvatarPerformance.CalculatePerformanceStats not available";
                return o;
            }
            Dictionary<string, object> fields = HandlerUtil.HarvestSimpleFields(stats);
            JObject statsObj = new JObject();
            foreach (KeyValuePair<string, object> kv in fields)
            {
                statsObj[kv.Key] = JToken.FromObject(kv.Value, Protocol.Json);
            }
            JObject physBone = PhysBoneStats(stats);
            if (physBone != null) statsObj["physBone"] = physBone;
            o["stats"] = statsObj;
            o["overall"] = Rating(stats, "Overall");
            o["belowExcellent"] = BelowExcellent(stats, false);
            AddAnimTextureSupplement(avatar, descriptor, o);
            return o;
        }

        /// <summary>
        /// P2-2: stats.textureMegabytes counts renderer-reachable textures
        /// only - textures reached exclusively through animation
        /// object-reference curves (the Modular Avatar material-swap case)
        /// are invisible to it (~8% of the real total on a measured avatar).
        /// Sum those separately as a runtime-memory estimate so the audit
        /// stops under-reporting near the limits.
        /// </summary>
        private static void AddAnimTextureSupplement(GameObject avatar, Component descriptor, JObject o)
        {
            try
            {
                HashSet<Texture> rendererTex = new HashSet<Texture>();
                Renderer[] renderers = avatar.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Material[] mats = renderers[i].sharedMaterials;
                    if (mats == null) continue;
                    for (int m = 0; m < mats.Length; m++) AddMaterialTextures(mats[m], rendererTex);
                }

                HashSet<RuntimeAnimatorController> controllers = new HashSet<RuntimeAnimatorController>();
#if MCP_VRCSDK3_AVATARS
                VrcMenuHandlers.CollectDescriptorControllers(descriptor, controllers);
#endif
                Animator[] animators = avatar.GetComponentsInChildren<Animator>(true);
                for (int i = 0; i < animators.Length; i++)
                {
                    if (animators[i].runtimeAnimatorController != null)
                    {
                        controllers.Add(animators[i].runtimeAnimatorController);
                    }
                }

                HashSet<Texture> animTex = new HashSet<Texture>();
                foreach (RuntimeAnimatorController rc in controllers)
                {
                    AnimationClip[] clips = rc.animationClips;
                    if (clips == null) continue;
                    for (int c = 0; c < clips.Length; c++)
                    {
                        AnimationClip clip = clips[c];
                        if (clip == null) continue;
                        EditorCurveBinding[] bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
                        for (int b = 0; b < bindings.Length; b++)
                        {
                            ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip, bindings[b]);
                            if (keys == null) continue;
                            for (int k = 0; k < keys.Length; k++)
                            {
                                UnityEngine.Object v = keys[k].value;
                                Texture t = v as Texture;
                                if (t != null)
                                {
                                    animTex.Add(t);
                                    continue;
                                }
                                AddMaterialTextures(v as Material, animTex);
                            }
                        }
                    }
                }

                double extraMb = 0;
                int extraCount = 0;
                foreach (Texture t in animTex)
                {
                    if (t == null || rendererTex.Contains(t)) continue;
                    extraCount++;
                    extraMb += Megabytes(t);
                }
                o["textureMegabytesAnimOnly"] = Math.Round(extraMb, 2);
                o["textureMegabytesAnimOnlyCount"] = extraCount;
                o["textureMegabytesNote"] =
                    "stats.textureMegabytes counts renderer-reachable textures only (treat as a " +
                    "lower bound); textureMegabytesAnimOnly adds textures reached exclusively " +
                    "through animation object-reference curves (e.g. Modular Avatar material " +
                    "swaps). NOTE: on an UNBAKED avatar this is always 0 " +
                    "- Modular Avatar material swaps become animation curves only during the " +
                    "NDMF build. Run ndmf_bake_run and audit the baked result for the true " +
                    "figure: pass its outputPrefabPath straight back as 'avatar' (a prefab asset " +
                    "path is instantiated for the audit and discarded afterwards)";
            }
            catch (Exception ex)
            {
                o["textureMegabytesNote"] = "anim-texture supplement failed: " + ex.Message;
            }
        }

        /// <summary>
        /// On the graphics card, by size and format, which is what the SDK counts too. The
        /// profiler's figure has the copy in it that only the editor keeps.
        /// </summary>
        internal static double Megabytes(Texture t)
        {
            Texture3D volume = t as Texture3D;
            Texture2DArray array = t as Texture2DArray;
            CubemapArray cubes = t as CubemapArray;
            int images = t is Cubemap ? 6 : array != null ? array.depth : cubes != null ? cubes.cubemapCount * 6 : 1;
            return (double)GraphicsFormatUtility.ComputeMipChainSize(t.width, t.height, volume != null ? volume.depth : 1,
                t.graphicsFormat, t.mipmapCount) * images / (1024 * 1024);
        }

        private static void AddMaterialTextures(Material mat, HashSet<Texture> into)
        {
            if (mat == null) return;
            string[] names;
            try { names = mat.GetTexturePropertyNames(); }
            catch { return; }
            if (names == null) return;
            for (int i = 0; i < names.Length; i++)
            {
                try
                {
                    Texture t = mat.GetTexture(names[i]);
                    if (t != null) into.Add(t);
                }
                catch { }
            }
        }

        private static MethodInfo RatingMethod(object stats)
        {
            MethodInfo[] methods = stats.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public);
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name != "GetPerformanceRatingForCategory") continue;
                ParameterInfo[] prms = methods[i].GetParameters();
                if (prms.Length == 1 && prms[0].ParameterType.IsEnum) return methods[i];
            }
            return null;
        }

        private static string Rating(object stats, string category)
        {
            try
            {
                MethodInfo method = RatingMethod(stats);
                if (method == null) return null;
                object value = Enum.Parse(method.GetParameters()[0].ParameterType, category);
                object rating = method.Invoke(stats, new[] { value });
                return rating != null ? rating.ToString() : null;
            }
            catch { }
            return null;
        }

        private static readonly string[] Ranks = { "Excellent", "Good", "Medium", "Poor" };

        /// <summary>
        /// Which categories pull the rank down, as {category: {rank, value, limits}}:
        /// `limits` has the most that each better rank allows.
        /// </summary>
        private static JObject BelowExcellent(object stats, bool mobile)
        {
            JObject o = new JObject();
            MethodInfo method = RatingMethod(stats);
            if (method == null) return o;
            foreach (string category in Enum.GetNames(method.GetParameters()[0].ParameterType))
            {
                if (category == "Overall") continue;
                // "None": not measured (the sizes exist only after a build) or not a category.
                string rank = Rating(stats, category);
                if (rank == null || rank == "Excellent" || rank == "None") continue;
                JObject limits = new JObject();
                for (int i = 0; i < Ranks.Length && Ranks[i] != rank; i++)
                {
                    JToken most = CategoryValue(LimitsOf(stats, Ranks[i], mobile), category);
                    if (most != null) limits[Ranks[i]] = most;
                }
                o[category] = new JObject
                {
                    ["rank"] = rank,
                    ["value"] = CategoryValue(stats, category),
                    ["limits"] = limits,
                };
            }
            return o;
        }

        /// <summary>The SDK's limits of a rank (AvatarPerformanceStatsLevel), or null.</summary>
        private static object LimitsOf(object stats, string rank, bool mobile)
        {
            try
            {
                MethodInfo method = stats.GetType().GetMethod("GetStatLevelForRating",
                    BindingFlags.Static | BindingFlags.Public);
                return method.Invoke(null, new[] { Enum.Parse(method.GetParameters()[0].ParameterType, rank), mobile });
            }
            catch { return null; }
        }

        /// <summary>
        /// What the stats, or the limits of a rank, have for a category: both name their
        /// fields after it (PolyCount: polyCount, PhysBoneColliderCount: physBone.colliderCount).
        /// </summary>
        private static JToken CategoryValue(object holder, string category)
        {
            const string physBone = "PhysBone";
            if (category.StartsWith(physBone, StringComparison.Ordinal))
            {
                holder = HandlerUtil.GetFieldOrProp(holder, "physBone");
                category = category.Substring(physBone.Length);
            }
            FieldInfo field = holder != null
                ? holder.GetType().GetField(category, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase)
                : null;
            object value = field != null ? field.GetValue(holder) : null;
            if (value is Bounds)
            {
                Vector3 size = ((Bounds)value).size;
                return new JArray(Math.Round(size.x, 2), Math.Round(size.y, 2), Math.Round(size.z, 2));
            }
            if (value is float) return Math.Round((float)value, 2);
            return value != null ? JToken.FromObject(value, Protocol.Json) : null;
        }

        /// <summary>PhysBone numbers as the SDK counts them for the rank, or null.</summary>
        private static JObject PhysBoneStats(object stats)
        {
            object value = stats != null ? HandlerUtil.GetFieldOrProp(stats, "physBone") : null;
            Dictionary<string, object> fields = HandlerUtil.HarvestSimpleFields(value);
            return fields.Count > 0 ? JObject.FromObject(fields, Protocol.Json) : null;
        }

        private static JToken CheckPhysBones(GameObject avatar, object stats)
        {
            JObject counted = PhysBoneStats(stats);
            if (counted != null && counted["transformCount"] != null)
            {
                return new JObject
                {
                    ["count"] = counted["componentCount"],
                    ["colliders"] = counted["colliderCount"],
                    ["affectedTransforms"] = counted["transformCount"],
                    ["collisionChecks"] = counted["collisionCheckCount"],
                };
            }
            List<Component> pbs = HandlerUtil.ComponentsByTypeName(avatar, "VRCPhysBone");
            List<Component> colliders = HandlerUtil.ComponentsByTypeName(avatar, "VRCPhysBoneCollider");
            int affected = 0;
            for (int i = 0; i < pbs.Count; i++)
            {
                Transform root = HandlerUtil.GetFieldOrProp(pbs[i], "rootTransform") as Transform;
                if (root == null) root = pbs[i].transform;
                affected += root.GetComponentsInChildren<Transform>(true).Length;
            }
            return new JObject
            {
                ["count"] = pbs.Count,
                ["colliders"] = colliders.Count,
                ["affectedTransforms"] = affected,
            };
        }

        /// <summary>Also for what derives from them: every menu component of lilycalInventory has the one named here as its base.</summary>
        private static readonly string[] MenuOfTheBuild =
        {
            "nadena.dev.modular_avatar.core.ModularAvatarMenuItem",
            "nadena.dev.modular_avatar.core.ModularAvatarMenuInstaller",
            "nadena.dev.modular_avatar.core.ModularAvatarParameters",
            "jp.lilxyzw.lilycalinventory.runtime.MenuBaseComponent",
            "VF.Model.VRCFury",
        };

        /// <summary>
        /// Some components put their items into the menu, and their parameters into the
        /// list, only when the avatar is built. Without a word about them an avatar full
        /// of Modular Avatar toggles looks as if it had no menu.
        /// </summary>
        internal static void AddMenuOfTheBuild(JObject into, GameObject avatar)
        {
            JObject components = new JObject();
            foreach (MonoBehaviour component in avatar.GetComponentsInChildren<MonoBehaviour>(true))
            {
                for (Type t = component != null ? component.GetType() : null; t != null; t = t.BaseType)
                {
                    if (Array.IndexOf(MenuOfTheBuild, t.FullName) < 0) continue;
                    string name = component.GetType().Name;
                    components[name] = ((int?)components[name] ?? 0) + 1;
                    break;
                }
            }
            if (components.Count == 0) return;
            JObject added = new JObject { ["components"] = components };
            into["addedInBuild"] = added;
            // VRCFury does not tell NDMF what it adds.
            int? built = components["VRCFury"] == null ? AvatarBuildErrors.SyncedBitsInBuild(avatar) : null;
            if (built != null)
            {
                int most;
                object own = HandlerUtil.GetFieldOrProp(avatar.GetComponent("VRCAvatarDescriptor"), "expressionParameters");
                added["syncedBits"] = built - (AvatarBuildErrors.SyncedBits(own, out most) ?? 0);
            }
            added["note"] = "these add their menu items and parameters only when the avatar is built: none of them is " +
                "in this answer" + (built != null ? ", only the synced bits that they add, as NDMF counts them" : "") +
                ". To see what Modular Avatar and other NDMF tools add, run ndmf_bake_run and pass its " +
                "outputPrefabPath as 'avatar'";
        }

        private static JToken CheckExpressions(Component descriptor)
        {
            object prms = HandlerUtil.GetFieldOrProp(descriptor, "expressionParameters");
            JObject o = new JObject();
            AddMenuOfTheBuild(o, descriptor.gameObject);
            if (prms == null || prms.Equals(null))
            {
                o["present"] = false;
                return o;
            }
            o["present"] = true;

            Array list = HandlerUtil.GetFieldOrProp(prms, "parameters") as Array;
            o["parameterCount"] = list != null ? list.Length : 0;

            int most;
            int? bits = AvatarBuildErrors.SyncedBits(prms, out most);
            if (bits != null) o["totalCostBits"] = bits;
            o["maxBits"] = most;
            return o;
        }

        /// <summary>
        /// Where the wearer sees from, next to where the avatar's eyes are. Both in metres from the
        /// avatar's root, as the SDK counts it: the scale of the root is in it.
        /// </summary>
        private static JToken CheckViewpoint(Component descriptor)
        {
            Transform root = descriptor.transform;
            Vector3 view = (Vector3)HandlerUtil.GetFieldOrProp(descriptor, "ViewPosition");
            JObject o = new JObject { ["position"] = Metres(view) };
            object look = HandlerUtil.GetFieldOrProp(descriptor, "customEyeLookSettings");
            Transform left = Bone(descriptor, HumanBodyBones.LeftEye) ?? HandlerUtil.GetFieldOrProp(look, "leftEye") as Transform;
            Transform right = Bone(descriptor, HumanBodyBones.RightEye) ?? HandlerUtil.GetFieldOrProp(look, "rightEye") as Transform;
            Transform head = Bone(descriptor, HumanBodyBones.Head);
            bool eyes = left != null && right != null;
            if (!eyes && head == null)
            {
                o["note"] = "the avatar's rig has neither eye bones nor a head: whether this is right only a look can tell";
                return o;
            }
            Vector3 at = Quaternion.Inverse(root.rotation) *
                ((eyes ? (left.position + right.position) / 2 : head.position) - root.position);
            o[eyes ? "eyeBones" : "headBone"] = Metres(at);
            float off = (view - at).magnitude;
            o[eyes ? "cmFromEyes" : "cmFromHeadBone"] = Math.Round(off * 100, 1);
            // The bones are inside the head; the view point belongs in front of the face.
            if (off > Mathf.Abs(at.y) * (eyes ? 0.15f : 0.3f))
            {
                o["note"] = "the view point is far from the " + (eyes ? "eyes" : "head") + ". The wearer sees from there, and " +
                    "VRChat takes its height for the avatar's size: the recipe vrc_view_position_set puts it between the eyes";
            }
            return o;
        }

        private static Transform Bone(Component descriptor, HumanBodyBones bone)
        {
            Animator animator = descriptor.GetComponent<Animator>();
            // Unity's null is not C#'s, which is what ?? looks at.
            Transform found = animator != null && animator.isHuman ? animator.GetBoneTransform(bone) : null;
            return found != null ? found : null;
        }

        private static JArray Metres(Vector3 v) =>
            new JArray(Math.Round(v.x, 3), Math.Round(v.y, 3), Math.Round(v.z, 3));

        private static JToken CheckEyeLook(Component descriptor)
        {
            bool enabled = false;
            object flag = HandlerUtil.GetFieldOrProp(descriptor, "enableEyeLook");
            if (flag is bool b) enabled = b;
            object settings = HandlerUtil.GetFieldOrProp(descriptor, "customEyeLookSettings");
            Transform left = HandlerUtil.GetFieldOrProp(settings, "leftEye") as Transform;
            Transform right = HandlerUtil.GetFieldOrProp(settings, "rightEye") as Transform;
            return new JObject
            {
                ["enabled"] = enabled,
                ["leftEye"] = left != null,
                ["rightEye"] = right != null,
            };
        }

        private static JToken CheckVisemes(Component descriptor)
        {
            object mode = HandlerUtil.GetFieldOrProp(descriptor, "lipSync");
            UnityEngine.Object mesh = HandlerUtil.GetFieldOrProp(descriptor, "VisemeSkinnedMesh") as UnityEngine.Object;
            string[] shapes = HandlerUtil.GetFieldOrProp(descriptor, "VisemeBlendShapes") as string[];
            int mapped = 0;
            if (shapes != null)
            {
                for (int i = 0; i < shapes.Length; i++)
                {
                    if (!string.IsNullOrEmpty(shapes[i])) mapped++;
                }
            }
            return new JObject
            {
                ["mode"] = mode != null ? mode.ToString() : null,
                ["hasVisemeMesh"] = mesh != null,
                ["mappedBlendShapes"] = mapped,
                ["expected"] = 15,
            };
        }

        private static JToken CheckQuest(GameObject avatar)
        {
            ICollection<string> offenders = AvatarBuildErrors.ShadersNotForMobile(avatar);
            JArray offenderList = new JArray();
            int listed = 0;
            foreach (string name in offenders)
            {
                if (listed++ >= 20) break;
                offenderList.Add(name);
            }
            // The same measurements against the limits for Android, Quest and iOS.
            object mobile = CalculatePerformanceStats(avatar, true);
            string overall = mobile != null ? Rating(mobile, "Overall") : null;
            JObject below = mobile != null ? BelowExcellent(mobile, true) : null;
            return new JObject
            {
                ["overall"] = overall,
                ["belowExcellent"] = below,
                ["whatVRChatDoes"] = below != null ? OnMobile(overall, below) : null,
                ["nonMobileShaderCount"] = offenders.Count,
                ["nonMobileShaders"] = offenderList,
                ["lights"] = avatar.GetComponentsInChildren<Light>(true).Length,
                ["cloth"] = avatar.GetComponentsInChildren<Cloth>(true).Length,
                ["cameras"] = avatar.GetComponentsInChildren<Camera>(true).Length,
                ["audioSources"] = avatar.GetComponentsInChildren<AudioSource>(true).Length,
                ["particleSystems"] = avatar.GetComponentsInChildren<ParticleSystem>(true).Length,
            };
        }

        /// <summary>
        /// What the ranks mean on Quest, Android and iOS, from VRChat's page about avatar performance
        /// ranks ("Mobile Limits"). Null when nothing happens.
        /// </summary>
        internal static JArray OnMobile(string overall, JObject below)
        {
            JArray effects = new JArray();
            if (overall == "Poor" || overall == "VeryPoor")
                effects.Add("others there do not see an avatar of the rank " + overall + " unless they " + (overall == "Poor"
                    ? "allow Poor ones in their settings or choose 'Show Avatar' for it" : "choose 'Show Avatar' for it"));
            List<string> above = new List<string>();
            foreach (JProperty category in below.Properties())
            {
                if ((string)category.Value["rank"] == "VeryPoor" &&
                    Array.Exists(LimitedOnMobile, kind => category.Name.StartsWith(kind, StringComparison.Ordinal)))
                    above.Add(category.Name + " " + category.Value["value"] + " (limit " + category.Value["limits"]["Poor"] + ")");
            }
            if (above.Count > 0)
                effects.Add("VRChat takes all PhysBones, contacts and constraints off the avatar there, also with 'Show " +
                    "Avatar', because of " + string.Join(", ", above));
            return effects.Count > 0 ? effects : null;
        }

        private static readonly string[] LimitedOnMobile = { "PhysBone", "Contact", "Constraint" };

        /// <summary>
        /// The avatar of one read-only call: `avatar` names a scene object or a
        /// prefab asset (F-13: what ndmf.bake answers with); without it the first
        /// active avatar of the open scenes. Always use with `using`: of a
        /// prefab this is a throwaway copy, and Dispose leaves the scene as it was.
        /// </summary>
        internal static HandlerUtil.ResolvedObject ResolveAvatar(
            JObject p, string method, out Component descriptor)
        {
            string path = ReadString(p, "avatar");
            bool named = !string.IsNullOrEmpty(path);
            List<GameObject> inScenes = HandlerUtil.SceneAvatars();
            HandlerUtil.ResolvedObject r = new HandlerUtil.ResolvedObject();
            if (named)
            {
                r = HandlerUtil.ResolveSceneOrPrefab(path);
                // A bare name also finds an active object further down.
                if (r.Instance == null) r.Instance = HandlerUtil.FindActive(path);
            }
            else if (inScenes.Count > 0)
            {
                r.Instance = inScenes[0];
                if (inScenes.Count > 1)
                    r.OtherAvatars = HandlerUtil.Paths(inScenes.GetRange(1, inScenes.Count - 1));
            }
            // The object's own descriptor comes first; an object above several avatars names none of them.
            List<Component> found = HandlerUtil.ComponentsByTypeName(r.Instance, "VRCAvatarDescriptor");
            if (found.Count == 0 || (found.Count > 1 && found[0].gameObject != r.Instance))
            {
                r.Dispose();
                throw new McpHandlerException(ErrorCodes.InvalidParams, method + ": " +
                    (named ? "'" + path + "' is not an avatar (a scene object or prefab asset with a VRCAvatarDescriptor)" : "no avatar found") +
                    "; avatars in the open scenes: " + HandlerUtil.Paths(inScenes));
            }
            descriptor = found[0];
            return r;
        }

        /// <summary>The first fields of an answer about an avatar: which one it was, and what else it could have been.</summary>
        internal static JObject DescribeAvatar(HandlerUtil.ResolvedObject resolved, Component descriptor)
        {
            JObject result = new JObject { ["avatar"] = HandlerUtil.GetHierarchyPath(descriptor.transform) };
            if (resolved.Temporary) result["avatarAssetPath"] = resolved.AssetPath;
            if (resolved.OtherAvatars != null) result["otherAvatars"] = resolved.OtherAvatars;
            return result;
        }
#endif // MCP_VRCSDK3_AVATARS

        // ---- shared helpers -------------------------------------------------

        internal static Component FirstComponentByName(GameObject root, string shortName)
        {
            List<Component> found = HandlerUtil.ComponentsByTypeName(root, shortName);
            return found.Count > 0 ? found[0] : null;
        }

        internal static object CalculatePerformanceStats(GameObject avatar, bool mobile)
        {
            // Live SDK 3.10 signature (verified on-device 2026-08-05):
            //   CalculatePerformanceStats(string avatarName, GameObject avatarObject,
            //                             AvatarPerformanceStats perfStats, bool mobilePlatform)
            // The caller constructs the stats object and the method fills it.
            Type perf = HandlerUtil.FindType("VRC.SDKBase.Validation.Performance.AvatarPerformance");
            if (perf == null) return null;
            MethodInfo[] methods = perf.GetMethods(BindingFlags.Static | BindingFlags.Public);
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name != "CalculatePerformanceStats") continue;
                ParameterInfo[] prms = methods[i].GetParameters();
                if (prms.Length < 2 || prms[0].ParameterType != typeof(string) ||
                    prms[1].ParameterType != typeof(GameObject))
                {
                    continue;
                }
                object statsArg = null;
                object[] args = new object[prms.Length];
                args[0] = avatar.name;
                args[1] = avatar;
                bool usable = true;
                for (int j = 2; j < prms.Length && usable; j++)
                {
                    Type pt = prms[j].ParameterType;
                    if (pt == typeof(bool))
                    {
                        args[j] = mobile;
                    }
                    else if (pt.Name == "AvatarPerformanceStats")
                    {
                        statsArg = MakeStatsInstance(pt, mobile);
                        if (statsArg == null) { usable = false; break; }
                        args[j] = statsArg;
                    }
                    else
                    {
                        usable = false;
                    }
                }
                if (!usable) continue;
                try
                {
                    object ret = methods[i].Invoke(null, args);
                    // Fill-in-place overloads return void; the stats arg is the result.
                    return statsArg ?? ret;
                }
                catch { return null; }
            }
            return null;
        }

        private static object MakeStatsInstance(Type statsType, bool mobile)
        {
            try
            {
                ConstructorInfo boolCtor = statsType.GetConstructor(new[] { typeof(bool) });
                if (boolCtor != null) return boolCtor.Invoke(new object[] { mobile });
                ConstructorInfo defCtor = statsType.GetConstructor(Type.EmptyTypes);
                if (defCtor != null) return defCtor.Invoke(null);
            }
            catch { }
            return null;
        }

        internal static string ReadString(JObject p, string name)
        {
            JToken t = p != null ? p[name] : null;
            return t != null && t.Type != JTokenType.Null ? t.Value<string>() : null;
        }

        internal static string[] ReadStringArray(JObject p, string name)
        {
            JArray arr = (p != null ? p[name] : null) as JArray;
            if (arr == null) return null;
            List<string> result = new List<string>(arr.Count);
            for (int i = 0; i < arr.Count; i++)
            {
                if (arr[i] != null && arr[i].Type == JTokenType.String) result.Add(arr[i].Value<string>());
            }
            return result.ToArray();
        }
    }

    /// <summary>
    /// vrc.upload job: {target:"avatar"|"world", objectName?, blueprintId?,
    /// thumbnailPath?, aiUsage?, aiUsageDetails?, dryRun?}. dryRun runs
    /// validation only. Real upload uses the modern builder API via reflection.
    /// </summary>
    internal sealed class VrcUploadExecutor : IJobExecutor
    {
        public string Method => "vrc.upload";

        private static readonly bool AvatarsSupported =
#if MCP_VRCSDK3_AVATARS
            true;
#else
            false;
#endif

        private static readonly bool WorldsSupported =
#if MCP_VRCSDK3_WORLDS
            true;
#else
            false;
#endif

        public async Task<object> Run(JobContext ctx)
        {
            string target = VrcHandlers.ReadString(ctx.Params, "target");
            if (target != "avatar" && target != "world")
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams,
                    "vrc.upload: 'target' must be avatar|world");
            }
            if (target == "avatar" && !AvatarsSupported)
            {
                throw new McpHandlerException(ErrorCodes.MethodNotFound,
                    "vrc.upload: avatars SDK not present (MCP_VRCSDK3_AVATARS off)");
            }
            if (target == "world" && !WorldsSupported)
            {
                throw new McpHandlerException(ErrorCodes.MethodNotFound,
                    "vrc.upload: worlds SDK not present (MCP_VRCSDK3_WORLDS off)");
            }

            string objectName = VrcHandlers.ReadString(ctx.Params, "objectName");
            string blueprintId = VrcHandlers.ReadString(ctx.Params, "blueprintId");
            string thumbnailPath = VrcHandlers.ReadString(ctx.Params, "thumbnailPath");
            WorldAiUsage aiUsage = WorldAiUsage.Read(ctx.Params, target);
            bool dryRun = ReadBool(ctx.Params, "dryRun", false);

            GameObject content = null;
            if (target == "avatar")
            {
                content = ResolveAvatarContent(objectName);
            }

            JObject subject = Subject(ctx.Params, target, content);
            if (dryRun)
            {
                ctx.Report(50, "running SDK validation (dryRun)", "validate");
                JObject found = target == "avatar"
                    ? DryRunAvatar(content, blueprintId, thumbnailPath)
                    : DryRunWorld(objectName, blueprintId, thumbnailPath, aiUsage);
                if (UnitySixRefusal(Application.unityVersion) == null)
                {
                    found["permission"] = UploadPermission.Needs(
                        subject, (bool)found["valid"], (string)found["info"]["blueprintId"]);
                }
                return found;
            }

            // A real upload PUBLISHES content to VRChat. Require an explicit,
            // per-call confirmation so a misdirected AI call can never publish
            // by accident. (dryRun needs no confirm - it validates only.)
            if (!ReadBool(ctx.Params, "confirm", false))
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams,
                    "vrc.upload: real upload publishes content to VRChat; pass confirm:true " +
                    "(or use dryRun:true to validate without publishing)");
            }

            // States in which the SDK cannot make this upload (or must not):
            // refused before the permission is even looked at, so it stays good.
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new McpHandlerException(ErrorCodes.PlayModeActive, "vrc.upload: " + PlayModeRefusal);
            string unityRefusal = UnitySixRefusal(Application.unityVersion);
            if (unityRefusal != null)
                throw new McpHandlerException(ErrorCodes.InvalidParams, "vrc.upload: " + unityRefusal);
            if (_uploading != null)
            {
                throw Refused("another upload is running in this editor (job " + _uploading + "). Wait for its end " +
                    "with job_status, then see whether this one is still needed");
            }

            // Without a permission the call ends here, before the SDK control panel is
            // opened. It is used up only in RealUpload, when everything else is ready.
            UploadPermission permission = UploadPermission.Find(
                VrcHandlers.ReadString(ctx.Params, "ticket"), VrcHandlers.ReadString(ctx.Params, "approval"), subject);
            _uploading = ctx.JobId;
            try
            {
                JObject done = await RealUpload(ctx, permission, subject, target, content, objectName, blueprintId,
                    thumbnailPath, aiUsage);
                permission.Ended("uploaded", new JObject { ["id"] = done["blueprintId"], ["version"] = done["version"] });
                return done;
            }
            catch (OperationCanceledException)
            {
                permission.Ended(UploadArmClaim.MayHaveArrived(ctx.Phase) ? UploadHistory.Unknown : "cancelled");
                throw;
            }
            catch (Exception ex)
            {
                permission.Ended(UploadArmClaim.MayHaveArrived(ctx.Phase) ? UploadHistory.Unknown : "failed",
                    new JObject { ["error"] = ex.Message });
                throw;
            }
            finally
            {
                _uploading = null;
            }
        }

        // The job that prepares or makes an upload now. The SDK has one builder: a second
        // upload would build into the first. A reload of the scripts ends the job as well.
        private static string _uploading;

        /// <summary>
        /// What would be uploaded, by the names of the tool's parameters: the ticket of a
        /// dry run is good for this only. What is in the scene can still change.
        /// </summary>
        private static JObject Subject(JObject p, string target, GameObject avatar)
        {
            Component pipeline = avatar != null ? null : FindSceneComponent("PipelineManager");
            if (avatar != null) AvatarIdentityRefusal(avatar, out pipeline);
            GameObject root = avatar != null ? avatar : pipeline != null ? pipeline.gameObject : null;
            string id = pipeline != null ? HandlerUtil.GetFieldOrProp(pipeline, "blueprintId") as string : null;
            return new JObject
            {
                ["target"] = target,
                ["scene"] = root != null ? root.scene.path : null,
                ["avatar"] = avatar != null ? HandlerUtil.GetHierarchyPath(avatar.transform) : null,
                ["id"] = string.IsNullOrEmpty(id) ? null : id,
                ["platform"] = EditorUserBuildSettings.activeBuildTarget.ToString(),
                // For an avatar it only says which one is meant, for a new world it is the name.
                ["object_name"] = avatar != null ? null : p["objectName"],
                ["blueprint_id"] = p["blueprintId"],
                ["thumbnail_path"] = p["thumbnailPath"],
                ["thumbnail"] = PictureMark(VrcHandlers.ReadString(p, "thumbnailPath")),
                ["ai_usage"] = p["aiUsage"],
                ["ai_usage_details"] = p["aiUsageDetails"],
            };
        }

        /// <summary>Tells two pictures at the same path apart: the next capture may have replaced the first.</summary>
        internal static string PictureMark(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            using (SHA256 sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(File.ReadAllBytes(path)));
        }

        private const string PlayModeRefusal =
            "the editor is in play mode, and VRChat content cannot be built from there; exit play mode first";

        /// <summary>
        /// Real uploads stay off on Unity 6 until they have been tested there:
        /// VRChat's Unity 6 SDK is a beta, and an upload from Unity 6 locks the
        /// content out of Unity 2022 for good. Null on Unity 2022.
        /// </summary>
        internal static string UnitySixRefusal(string unityVersion)
        {
            int major;
            if (!int.TryParse((unityVersion ?? "").Split('.')[0], out major) || major < 6000) return null;
            return "real uploads from Unity 6 are off in this version (this editor is " + unityVersion +
                "): a world or avatar that was uploaded from Unity 6 once can no longer be updated " +
                "from Unity 2022. If the user wants that, they can upload it themselves in the " +
                "VRChat SDK control panel.";
        }

        public bool CanResume(JobRecord record) => false;

        public Task<object> Resume(JobRecord record, JobContext ctx)
            => throw new NotSupportedException("vrc.upload does not resume");

        // ---- dry run --------------------------------------------------------

        private static void CheckEditor(List<JObject> issues)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) Issue(issues, "error", PlayModeRefusal);
            string scripts = ScriptsRefusal();
            if (scripts != null) Issue(issues, "error", scripts);
            string unityRefusal = UnitySixRefusal(Application.unityVersion);
            if (unityRefusal != null) Issue(issues, "warning", unityRefusal);
        }

        /// <summary>Why nothing can be built with the project's scripts as they are now, or null.</summary>
        private static string ScriptsRefusal()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return "Unity is still compiling or importing; wait until it is done";
            return EditorUtility.scriptCompilationFailed
                ? "script compilation failed (fix the errors in the console before uploading)"
                : null;
        }

        /// <summary>
        /// The SDK refuses to build a world until VRChat's layers and collision matrix
        /// are set up ("You must address Layers and Collision Matrix issues") - in a
        /// fresh project, and only after the permission was spent (2026-11-09). Asks the SDK's
        /// own UpdateLayers; null when all is well or that type is missing.
        /// </summary>
        private static string LayersRefusal()
        {
            Type updateLayers = HandlerUtil.FindType("UpdateLayers");
            if (updateLayers == null) return null;
            const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            foreach (string check in new[] { "AreLayersSetup", "IsCollisionLayerMatrixSetup" })
            {
                object done = null;
                try { done = updateLayers.GetMethod(check, any, null, Type.EmptyTypes, null)?.Invoke(null, null); }
                catch (Exception) { } // must never break the dry run
                if (done is bool && !(bool)done)
                {
                    return "VRChat's layers or collision matrix are not set up, and the SDK builds no world without " +
                        "them: run the recipe layer_collision_matrix_set with action \"set\", or press 'Setup Layers for VRChat' and " +
                        "'Set Collision Matrix' in the VRChat SDK control panel (Builder)";
                }
            }
            return null;
        }

        /// <summary>
        /// UdonSharp stops the SDK's build when one of its scripts has an error, also in a
        /// script that is fine as C#. Null when all is well or there is no UdonSharp.
        /// </summary>
        private static string UdonSharpRefusal()
        {
            const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            try
            {
                object failed = HandlerUtil.FindType("UdonSharp.UdonSharpProgramAsset")?
                    .GetMethod("AnyUdonSharpScriptHasError", any, null, Type.EmptyTypes, null)?.Invoke(null, null);
                if (!Equals(failed, true)) return null;
                object settings = HandlerUtil.FindType("UdonSharpEditor.UdonSharpSettings")?
                    .GetMethod("GetSettings", any, null, Type.EmptyTypes, null)?.Invoke(null, null);
                return Equals(HandlerUtil.GetFieldOrProp(settings, "disableUploadCompile"), true)
                    ? null
                    : "an UdonSharp script has an error, and the SDK builds no world until it is fixed: " +
                      "the recipe udonsharp_compile lists the errors";
            }
            catch (Exception) { return null; } // must never break the dry run
        }

        /// <summary>For Android the SDK builds only with ASTC as the default texture format.</summary>
        internal static string TextureFormatRefusal()
        {
            return EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android &&
                   EditorUserBuildSettings.androidBuildSubtarget != MobileTextureSubtarget.ASTC
                ? "the default texture format for Android is " + EditorUserBuildSettings.androidBuildSubtarget +
                  ", and the SDK builds only with ASTC: choose it in the Build Settings " +
                  "(EditorUserBuildSettings.androidBuildSubtarget); Unity then imports the textures again"
                : null;
        }

        /// <summary>Asks the SDK which spawns count. Null when there is one, or when this SDK does not ask for any.</summary>
        private static string SpawnRefusal(Component descriptor)
        {
            try
            {
                ICollection spawns = descriptor.GetType().GetMethod("GetValidatedSpawnList", Type.EmptyTypes)?
                    .Invoke(descriptor, null) as ICollection;
                return spawns == null || spawns.Count > 0
                    ? null
                    : "VRCSceneDescriptor.spawns has no spawn point, and the SDK builds no world without one: " +
                      "the recipe vrc_world_camera_setup sets it";
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Why the SDK will not build the open world. It says so itself, but only after the
        /// permission is used - for UdonSharp even with a dialog that waits for a click.
        /// </summary>
        internal static List<string> WorldRefusals(Component descriptor)
        {
            List<string> reasons = new List<string>
            {
                LayersRefusal(), TextureFormatRefusal(), UdonSharpRefusal(),
                descriptor == null ? null : SpawnRefusal(descriptor),
                NotInAWorld(OpenComponents("VRC.SDKBase.VRC_EventHandler"), "a VRC_EventHandler, which is from the old SDK2"),
            };
            Type udon = HandlerUtil.FindType("VRC.Udon.UdonBehaviour");
            Type pool = HandlerUtil.FindType("VRC.SDK3.Components.VRCObjectPool");
            List<Component> synced = OpenComponents("VRC.SDK3.Components.VRCObjectSync");
            reasons.Add(NotInAWorld(
                synced.FindAll(sync => udon != null && Array.Exists(sync.GetComponents(udon),
                    behaviour => Equals(HandlerUtil.GetFieldOrProp(behaviour, "SyncIsManual"), true))),
                "VRCObjectSync and a manually synced Udon behaviour on one object"));
            reasons.Add(NotInAWorld(
                synced.FindAll(sync => pool != null && sync.GetComponent(pool) != null),
                "VRCObjectSync and VRCObjectPool on one object"));
            reasons.RemoveAll(reason => reason == null);
            return reasons;
        }

        private static string NotInAWorld(List<Component> found, string what)
        {
            return found.Count == 0
                ? null
                : "the SDK builds no world with " + what + ": " +
                  HandlerUtil.Paths(found.ConvertAll(component => component.gameObject));
        }

        private static JObject DryRunAvatar(GameObject avatar, string blueprintId, string thumbnailPath)
        {
            List<JObject> issues = new List<JObject>();
            CheckEditor(issues);
            List<string> doubts = new List<string>();
            foreach (string reason in AvatarBuildErrors.Of(avatar, doubts)) Issue(issues, "error", reason);
            foreach (string doubt in doubts) Issue(issues, "warning", doubt);

            // Neither the SDK nor NDMF says a word about them.
            List<GameObject> lost = new List<GameObject>();
            foreach (Transform t in avatar.GetComponentsInChildren<Transform>(true))
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0) lost.Add(t.gameObject);
            }
            if (lost.Count > 0)
            {
                Issue(issues, "warning", "components whose script is lost, because its package is not in the project or " +
                    "it was deleted: what they did will be missing on the avatar. The recipe missing_scripts_remove " +
                    "takes them off: " + HandlerUtil.Paths(lost));
            }

            Component pipeline;
            string refusal = AvatarIdentityRefusal(avatar, out pipeline);
            if (refusal != null) Issue(issues, "error", refusal);
            string stored = HandlerUtil.GetFieldOrProp(pipeline, "blueprintId") as string;
            string blueprint = string.IsNullOrEmpty(blueprintId) ? stored : blueprintId;
            if (!string.IsNullOrEmpty(stored) && blueprint != stored)
            {
                Issue(issues, "warning", "the upload replaces the avatar's own ID (" + stored + ") with blueprint_id");
            }
            if (string.IsNullOrEmpty(blueprint))
            {
                Issue(issues, "warning", "PipelineManager.blueprintId empty (new content)");
                if (string.IsNullOrEmpty(thumbnailPath))
                {
                    Issue(issues, "error",
                        "thumbnailPath is required when creating a new VRChat avatar");
                }
            }

            CheckThumbnail(thumbnailPath, issues);
            CheckLastUpload(blueprint, avatar, issues);

            string overall = null;
            bool changes = AvatarBuildErrors.BuildTools(avatar).Count > 0;
            try
            {
                BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
                object stats = VrcHandlers.CalculatePerformanceStats(avatar,
                    target == BuildTarget.Android || target == BuildTarget.iOS);
                if (stats != null)
                {
                    overall = OverallRatingOf(stats);
                    if (overall == "VeryPoor")
                    {
                        Issue(issues, "warning", "overall performance rating is VeryPoor" +
                            (changes ? " as the avatar is now, before it is built" : ""));
                    }
                }
            }
            catch { }

            return FinishDryRun(issues, new JObject
            {
                ["avatar"] = HandlerUtil.GetHierarchyPath(avatar.transform),
                ["platform"] = Platform(),
                ["blueprintId"] = blueprint,
                ["performanceOverall"] = overall,
                ["performanceNote"] = !changes ? null
                    : "measured on the avatar as it is in the scene. The tools on it change that in the build: for the " +
                      "rank of what is uploaded run ndmf_bake_run and give its outputPrefabPath to vrc_avatar_audit",
            });
        }

        /// <summary>
        /// Why the SDK would not build this avatar because of its PipelineManager,
        /// or null: there has to be one on the root, and no second one below.
        /// </summary>
        private static string AvatarIdentityRefusal(GameObject avatar, out Component pipeline)
        {
            List<Component> all = HandlerUtil.ComponentsByTypeName(avatar, "PipelineManager");
            pipeline = all.Find(c => c.gameObject == avatar);
            if (pipeline == null) return "no PipelineManager on the avatar root";
            return all.Count == 1 ? null : all.Count + " PipelineManager components on the avatar (" +
                HandlerUtil.Paths(all.ConvertAll(c => c.gameObject)) + "); the SDK wants only the one on its root";
        }

        private const string WorldIdDiffers =
            "requested blueprint differs from scene; no identity reassignment allowed";

        // Covers (F-18): SceneDescriptor / PipelineManager count+blueprintId /
        // what a new world needs (name, thumbnail, AI usage) / play mode /
        // WorldRefusals / AudioListener count / ReferenceCamera / RespawnHeightY /
        // scriptCompilationFailed / BuildTarget / ColorSpace / thumbnail
        // existence, plus info counts (audioListeners, canvases,
        // eventSystems - a VRChat world normally has NO EventSystem; the
        // client supplies input, so absence is informational, never a
        // warning: live-checked against a published world with 73 Canvases
        // and 0 EventSystems). NOT covered (heavy or noisy): lightmap state,
        // layer table anomalies, InternalErrorShader scan - and nothing on
        // VRChat's side: an existing world's owner, visibility and saved AI
        // usage are only read (and enforced) at the start of a real upload.
        private static JObject DryRunWorld(string objectName, string blueprintId, string thumbnailPath,
            WorldAiUsage aiUsage)
        {
            List<JObject> issues = new List<JObject>();
            CheckEditor(issues);

            Component sceneDescriptor = FindSceneComponent("VRCSceneDescriptor");
            if (sceneDescriptor == null)
            {
                Issue(issues, "error", "no VRCSceneDescriptor in loaded scenes");
            }
            foreach (string reason in WorldRefusals(sceneDescriptor)) Issue(issues, "error", reason);

            Component pipeline = FindSceneComponent("PipelineManager");
            string blueprint = pipeline != null
                ? HandlerUtil.GetFieldOrProp(pipeline, "blueprintId") as string
                : null;
            if (pipeline == null)
            {
                Issue(issues, "error", "no PipelineManager in loaded scenes");
            }
            else if (!string.IsNullOrEmpty(blueprintId) && blueprintId != blueprint)
            {
                Issue(issues, "error", WorldIdDiffers);
            }
            else if (string.IsNullOrWhiteSpace(blueprint))
            {
                Issue(issues, "warning", "PipelineManager.blueprintId empty (new world)");
                if (string.IsNullOrWhiteSpace(objectName))
                {
                    Issue(issues, "error",
                        "object_name (the world's name) is required when creating a new VRChat world");
                }
                if (string.IsNullOrEmpty(thumbnailPath))
                {
                    Issue(issues, "error",
                        "thumbnailPath is required when creating a new VRChat world");
                }
                string aiRefusal = WorldAiUsage.NewWorldRefusal(
                    HasAiUsageSetting(HandlerUtil.FindType("VRC.SDKBase.Editor.Api.VRCWorld")), aiUsage);
                if (aiRefusal != null) Issue(issues, "error", aiRefusal);
            }
            int pipelines = CountPipelineManagers();
            if (pipelines > 1) Issue(issues, "error", ManyPipelines(pipelines));

            List<GameObject> roots = HandlerUtil.GetAllSceneRoots();
            int listeners = 0;
            int canvases = 0;
            int eventSystems = 0;
            for (int i = 0; i < roots.Count; i++)
            {
                listeners += roots[i].GetComponentsInChildren<AudioListener>(true).Length;
                canvases += HandlerUtil.ComponentsByTypeName(roots[i], "Canvas").Count;
                eventSystems += HandlerUtil.ComponentsByTypeName(roots[i], "EventSystem").Count;
            }
            if (listeners > 1)
            {
                Issue(issues, "warning", "multiple AudioListeners (" + listeners + ")");
            }

            if (sceneDescriptor != null)
            {
                Array spawns = HandlerUtil.GetFieldOrProp(sceneDescriptor, "spawns") as Array;
                bool hasSpawn = false;
                if (spawns != null)
                {
                    foreach (object s in spawns)
                    {
                        Transform t = s as Transform;
                        if (t != null) { hasSpawn = true; break; }
                    }
                }
                if (!hasSpawn && SpawnRefusal(sceneDescriptor) == null)
                {
                    Issue(issues, "warning",
                        "VRCSceneDescriptor.spawns has no spawn Transform (players spawn at descriptor origin)");
                }

                object refCam = HandlerUtil.GetFieldOrProp(sceneDescriptor, "ReferenceCamera");
                UnityEngine.Object refCamUo = refCam as UnityEngine.Object;
                // UnityEngine.Object's implicit bool handles destroyed fake-nulls.
                bool refCamSet = refCamUo != null ? (bool)refCamUo : refCam != null;
                if (!refCamSet)
                {
                    Issue(issues, "warning",
                        "VRCSceneDescriptor.ReferenceCamera not set (clipping planes / post fall back to defaults)");
                }

                object respawnY = HandlerUtil.GetFieldOrProp(sceneDescriptor, "RespawnHeightY");
                if (respawnY is float ry && ry >= 0f)
                {
                    Issue(issues, "warning",
                        "VRCSceneDescriptor.RespawnHeightY is " + ry +
                        " (>= 0; players below this height respawn - a floor at y=0 respawns instantly)");
                }
            }

            BuildTarget bt = EditorUserBuildSettings.activeBuildTarget;
            if (bt != BuildTarget.StandaloneWindows64 && bt != BuildTarget.Android && bt != BuildTarget.iOS)
            {
                Issue(issues, "warning", "activeBuildTarget is " + bt + " (VRChat targets Windows64/Android/iOS)");
            }

            if (PlayerSettings.colorSpace != ColorSpace.Linear)
            {
                Issue(issues, "warning",
                    "PlayerSettings.colorSpace is " + PlayerSettings.colorSpace + " (VRChat expects Linear)");
            }

            CheckThumbnail(thumbnailPath, issues);
            if (pipeline != null) CheckLastUpload(blueprint, pipeline.gameObject, issues);

            return FinishDryRun(issues, new JObject
            {
                ["platform"] = Platform(),
                ["blueprintId"] = blueprint,
                ["audioListenerCount"] = listeners,
                ["canvasCount"] = canvases,
                ["eventSystemCount"] = eventSystems,
                ["aiUsage"] = aiUsage != null ? new JArray(aiUsage.Selected) : null,
            });
        }

        /// <summary>VRCWorld.AiDisclosure came with the AI usage selection (SDK 3.10.7).</summary>
        private static bool HasAiUsageSetting(Type worldType)
            => worldType != null && worldType.GetProperty("AiDisclosure") != null;

        private static string ManyPipelines(int count)
            => count + " PipelineManager components are open; the SDK uploads a world only when there is " +
               "exactly one (look for an avatar left in the scene, a second world descriptor or an open prefab)";

        private static int CountPipelineManagers()
            => OpenComponents("VRC.Core.PipelineManager").Count;

        /// <summary>Finds what the SDK's own checks find: also on inactive objects and in an open prefab.</summary>
        private static List<Component> OpenComponents(string typeName)
        {
            List<Component> open = new List<Component>();
            Type type = HandlerUtil.FindType(typeName);
            if (type == null) return open;
            foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(type))
            {
                if (found.hideFlags == HideFlags.NotEditable || found.hideFlags == HideFlags.HideAndDontSave) continue;
                Component component = (Component)found;
                if (!EditorUtility.IsPersistent(component.transform.root.gameObject)) open.Add(component);
            }
            return open;
        }

        private static void CheckThumbnail(string thumbnailPath, List<JObject> issues)
        {
            if (!string.IsNullOrEmpty(thumbnailPath) && !File.Exists(thumbnailPath))
            {
                Issue(issues, "error", "thumbnailPath not found: " + thumbnailPath);
            }
        }

        /// <summary>People work with copies of a project: the wrong one would bring an old state back.</summary>
        private static void CheckLastUpload(string contentId, GameObject from, List<JObject> issues)
        {
            string elsewhere = UploadHistory.FromElsewhere(
                McpUiModel.UploadArmPath, contentId, McpEditorInfo.ProjectPath, from.scene.path);
            if (elsewhere != null) Issue(issues, "warning", elsewhere);
        }

        /// <summary>Who can use what is uploaded now: one upload is for one platform.</summary>
        private static string Platform()
        {
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            return target == BuildTarget.StandaloneWindows64
                ? "PC. For players on Quest and Android upload it once more, with Android as the build target (recipe build_target_switch)"
                : target == BuildTarget.Android
                    ? "Quest and Android. For players on PC upload it once more, with StandaloneWindows64 as the build target"
                    : target.ToString();
        }

        private static JObject FinishDryRun(List<JObject> issues, JObject info)
        {
            bool valid = true;
            JArray arr = new JArray();
            for (int i = 0; i < issues.Count; i++)
            {
                arr.Add(issues[i]);
                if ((string)issues[i]["severity"] == "error") valid = false;
            }
            JObject result = new JObject
            {
                ["valid"] = valid,
                ["issues"] = arr,
                ["info"] = info,
            };
            return result;
        }

        private static void Issue(List<JObject> issues, string severity, string message)
        {
            issues.Add(new JObject { ["severity"] = severity, ["message"] = message });
        }

        private static string OverallRatingOf(object stats)
        {
            try
            {
                MethodInfo[] methods = stats.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public);
                for (int i = 0; i < methods.Length; i++)
                {
                    if (methods[i].Name != "GetPerformanceRatingForCategory") continue;
                    ParameterInfo[] prms = methods[i].GetParameters();
                    if (prms.Length != 1 || !prms[0].ParameterType.IsEnum) continue;
                    object overall = Enum.Parse(prms[0].ParameterType, "Overall");
                    object rating = methods[i].Invoke(stats, new[] { overall });
                    return rating != null ? rating.ToString() : null;
                }
            }
            catch { }
            return null;
        }

        // ---- real upload (reflection over the modern builder API) -----------

        private async Task<JObject> RealUpload(JobContext ctx, UploadPermission permission, JObject subject,
            string target, GameObject content, string objectName, string blueprintId, string thumbnailPath,
            WorldAiUsage aiUsage)
        {
            try
            {
                // 1. The control panel must exist for builders to register.
                Type panelType = HandlerUtil.FindType("VRC.SDKBase.Editor.VRCSdkControlPanel")
                                 ?? HandlerUtil.FindType("VRCSdkControlPanel");
                if (panelType == null)
                {
                    throw new McpHandlerException(ErrorCodes.HandlerException,
                        "vrc.upload: VRCSdkControlPanel type not found (SDK version mismatch?)");
                }
                ctx.Report(5, "opening VRC SDK control panel", "panel");
                EditorWindow.GetWindow(panelType);

                // 2. Poll for the builder API (registers when the panel enables).
                string ifaceName = target == "avatar"
                    ? "VRC.SDK3A.Editor.IVRCSdkAvatarBuilderApi"
                    : "VRC.SDK3.Editor.IVRCSdkWorldBuilderApi";
                Type iface = HandlerUtil.FindType(ifaceName);
                if (iface == null)
                {
                    throw new McpHandlerException(ErrorCodes.HandlerException,
                        "vrc.upload: builder interface not found: " + ifaceName);
                }
                object builder = await PollForBuilder(panelType, iface, ctx);
                if (builder == null)
                {
                    throw new McpHandlerException(ErrorCodes.HandlerException,
                        "vrc.upload: builder unavailable; is the SDK control panel logged in?");
                }

                // 3. Content data struct (VRCAvatar / VRCWorld) and the
                // BuildAndUpload overload - lookups only, nothing changed yet.
                string dataTypeName = target == "avatar"
                    ? "VRC.SDKBase.Editor.Api.VRCAvatar"
                    : "VRC.SDKBase.Editor.Api.VRCWorld";
                Type dataType = HandlerUtil.FindType(dataTypeName);
                if (dataType == null)
                {
                    throw new McpHandlerException(ErrorCodes.HandlerException,
                        "vrc.upload: content data type not found: " + dataTypeName);
                }
                MethodInfo bau = PickBuildAndUpload(iface, dataType);
                if (bau == null)
                {
                    throw new McpHandlerException(ErrorCodes.HandlerException,
                        "vrc.upload: BuildAndUpload method not found on " + iface.Name);
                }
                // 4. SDK credentials, in memory only. APIUser.Login uses
                // BestHTTP while the modern VRCApi upload layer uses a separate
                // HttpClient populated from ApiCredentials. Some SDK login
                // paths leave the valid auth cookie only in BestHTTP's
                // CookieJar, making the UI appear logged in while
                // Create*Record fails with "Missing Credentials". Synchronize
                // those two SDK-owned stores before any remote metadata call.
                ctx.Report(7, "synchronizing SDK API credentials", "auth");
                EnsureUploadCredentials();
                string accountRefusal = AccountRefusal(target);
                if (accountRefusal != null) throw Refused(accountRefusal);

                // 5. Identity and metadata - remote reads only, nothing in the
                // project is changed yet.
                string requestedName = content != null ? content.name : objectName ?? "Untitled";
                string effectiveBlueprintId = blueprintId;
                // Looked at here, and once more in step 6.
                Component pipeline;
                string storedId;
                string sdkUser = CurrentSdkUserId();
                if (string.IsNullOrEmpty(sdkUser)) throw Refused("SDK user not logged in");
                object data;
                if (target == "world")
                {
                    // Private worlds only, fail closed: the scene's
                    // PipelineManager owns the identity (never reassigned), an
                    // existing world must belong to the signed-in SDK user and
                    // already be private, and visibility is never changed.
                    pipeline = FindSceneComponent("PipelineManager");
                    if (pipeline == null) throw Refused("PipelineManager missing");
                    int pipelines = CountPipelineManagers();
                    if (pipelines > 1) throw Refused(ManyPipelines(pipelines));
                    storedId = HandlerUtil.GetFieldOrProp(pipeline, "blueprintId") as string;
                    if (!string.IsNullOrEmpty(blueprintId) && blueprintId != storedId) throw Refused(WorldIdDiffers);
                    effectiveBlueprintId = storedId;
                    if (!string.IsNullOrWhiteSpace(storedId))
                    {
                        // Preserve fetched Name, Description, Tags, capacities,
                        // image/thumbnail and all other metadata, plus exact ID.
                        ctx.Report(8, "loading existing VRChat metadata", "metadata");
                        data = await LoadExistingContentData(dataType, target, storedId, ctx.Token);
                        if ((HandlerUtil.GetFieldOrProp(data, "ID") as string) != storedId ||
                            (HandlerUtil.GetFieldOrProp(data, "AuthorId") as string) != sdkUser)
                            throw Refused("world identity or ownership mismatch");
                        if ((HandlerUtil.GetFieldOrProp(data, "ReleaseStatus") as string) != "private")
                            throw Refused("existing world is not private; no visibility transition allowed");
                        string aiRefusal = WorldAiUsage.ExistingWorldRefusal(
                            HasAiUsageSetting(dataType),
                            HandlerUtil.GetFieldOrProp(data, "Tags") as IEnumerable<string>,
                            HandlerUtil.GetFieldOrProp(data, "AiDisclosure") as string,
                            aiUsage);
                        if (aiRefusal != null) throw Refused(aiRefusal);
                    }
                    else
                    {
                        data = NewPrivateWorldData(dataType, objectName, thumbnailPath, aiUsage);
                    }
                }
                else
                {
                    // An explicit ID may attach existing content; otherwise keep
                    // the ID already stored on the avatar's PipelineManager.
                    string identityRefusal = AvatarIdentityRefusal(content, out pipeline);
                    if (identityRefusal != null) throw Refused(identityRefusal);
                    storedId = HandlerUtil.GetFieldOrProp(pipeline, "blueprintId") as string;
                    if (string.IsNullOrEmpty(effectiveBlueprintId)) effectiveBlueprintId = storedId;
                    if (!string.IsNullOrEmpty(effectiveBlueprintId))
                    {
                        // Never synthesize empty metadata for an update: that
                        // could erase the remote description/tags or change
                        // visibility.
                        ctx.Report(8, "loading existing VRChat metadata", "metadata");
                        data = await LoadExistingContentData(dataType, target, effectiveBlueprintId, ctx.Token);
                        // 2.6.10: same fail-closed rule as worlds - an existing
                        // avatar must belong to the signed-in SDK user and
                        // already be private. Publishing is a human decision,
                        // so a public avatar is never updated from here.
                        string refusal = ExistingContentRefusal(
                            effectiveBlueprintId,
                            HandlerUtil.GetFieldOrProp(data, "ID") as string,
                            HandlerUtil.GetFieldOrProp(data, "AuthorId") as string,
                            sdkUser,
                            HandlerUtil.GetFieldOrProp(data, "ReleaseStatus") as string);
                        if (refusal != null) throw Refused(refusal);
                    }
                    else
                    {
                        // The SDK's Create*Record endpoints require all four
                        // fields to be non-null. Match the SDK UI's safe
                        // new-content defaults and keep uploads private unless
                        // a human changes visibility later.
                        if (string.IsNullOrEmpty(thumbnailPath))
                            throw Refused("a new avatar needs a thumbnail (thumbnailPath)");
                        data = Activator.CreateInstance(dataType);
                        SetRequiredContentProperty(data, "Name", requestedName);
                        SetRequiredContentProperty(data, "Description", string.Empty);
                        SetRequiredContentProperty(data, "Tags", new List<string>());
                        SetRequiredContentProperty(data, "ReleaseStatus", "private");
                    }
                }
                ValidateRequiredContentMetadata(data);
                if (!string.IsNullOrEmpty(thumbnailPath) && !File.Exists(thumbnailPath))
                    throw new McpHandlerException(ErrorCodes.InvalidParams,
                        "vrc.upload: thumbnailPath not found: " + thumbnailPath);
                string name = HandlerUtil.GetFieldOrProp(data, "Name") as string ?? requestedName;
                object[] args = BuildArgs(bau, content, data, dataType, thumbnailPath, ctx);
                bool agreementOnRecord = await VrcCopyright.OnRecord(effectiveBlueprintId);

                // 6. Re-verify after every awaited preparation step, before the
                // permission is spent: the SDK builds what is open now, for whoever is
                // signed in now.
                string changed = ChangedMeanwhile(target, content, pipeline, storedId, sdkUser, (string)subject["platform"])
                    ?? OtherThanPermitted(subject, Subject(ctx.Params, target, content));
                if (changed != null) throw Refused(changed);
                if (EditorApplication.isPlayingOrWillChangePlaymode) throw Refused(PlayModeRefusal);
                string notReady = ScriptsRefusal();
                if (notReady != null) throw Refused(notReady);
                Component descriptor = target == "world" ? FindSceneComponent("VRCSceneDescriptor") : null;
                List<string> reasons = target == "world" ? WorldRefusals(descriptor) : AvatarBuildErrors.Of(content);
                if (reasons.Count > 0) throw Refused(string.Join("; ", reasons));
                if (target == "world") notReady = WorldBuilderRefusal(builder) ?? SdkListRefusal(builder, descriptor);
                if (notReady != null) throw Refused(notReady);
                ctx.Token.ThrowIfCancellationRequested();
                // The stop file may have been placed while the steps above waited.
                McpEditorInfo.ThrowIfDisabled();

                // 7. The permission of a person (M-1, 2026-08-12 audit) is used up
                // here and nowhere else, so a client that skips the npm server
                // cannot upload without it either. It is used up after the SDK
                // builder, credentials, metadata and the checks above are ready and
                // before the first change (blueprintId pin) and the build: a failed
                // preparation (control panel not logged in, SDK types missing,
                // metadata, ownership or visibility refused) leaves it good, while
                // every attempt that goes on to build uses it up (L-3: one permission
                // = one attempt, also across editors). Run has refused calls without
                // one already; this claim is what counts.
                permission.Claim(ctx.JobId, new JObject
                {
                    ["target"] = target,
                    ["name"] = name,
                    ["id"] = effectiveBlueprintId,
                    ["platform"] = subject["platform"],
                    ["scene"] = subject["scene"],
                    ["avatar"] = subject["avatar"],
                });
                // From this phase on it is used up (UploadArmClaim.Aftermath).
                ctx.Report(10, VrcCopyright.AsksNow(effectiveBlueprintId, agreementOnRecord, permission.Agreement)
                    ? VrcCopyright.Question
                    : "starting build+upload", "build");

                // 8. Pin blueprintId on the avatar's PipelineManager when
                // provided. Worlds never get a new identity (checked above).
                if (target == "avatar" && !string.IsNullOrEmpty(blueprintId) && blueprintId != storedId)
                {
                    Undo.RecordObject(pipeline, "Set blueprint ID");
                    if (HandlerUtil.TrySetField(pipeline, "blueprintId", blueprintId) ||
                        HandlerUtil.TrySetProp(pipeline, "blueprintId", blueprintId))
                    {
                        EditorUtility.SetDirty(pipeline);
                        // Without this, a prefab in the scene loses it when the scene is saved.
                        PrefabUtility.RecordPrefabInstancePropertyModifications(pipeline);
                    }
                }

                // 9. Phase markers via builder events (best effort). Once upload
                // starts we are past the point of no return.
                TryHookEvent(builder, iface, "OnSdkBuildStart",
                    () => ctx.Report(20, "building bundle", "build"));
                TryHookEvent(builder, iface, "OnSdkUploadStart",
                    () => ctx.Report(60, "uploading (point of no return)", "upload"));

                // 10. BuildAndUpload(...) with the arguments matched above.
                // 2.6.10: the control panel polls the blueprintId every second.
                // For new content it sees the fresh ID before GetWorld/GetAvatar
                // can find it, decides "we do not own this", clears the ID, and
                // the copyright step then fails with "Failed to agree" (seen
                // 2026-10-25). The panel's own Upload button disables the UI for
                // the duration; do the same and restore it afterwards.
                bool? uiWas = SetBuilderUiEnabled(builder, false);
                string platform = RecordPlatform(EditorUserBuildSettings.activeBuildTarget);
                HashSet<string> filesBefore = ContentFiles(data, platform);
                Task task;
                try
                {
                    object taskObj;
                    try
                    {
                        taskObj = bau.Invoke(builder, args);
                    }
                    catch (TargetInvocationException tie)
                    {
                        Exception inner = tie.InnerException ?? tie;
                        throw new McpHandlerException(ErrorCodes.HandlerException,
                            "vrc.upload: BuildAndUpload threw: " + inner.GetType().Name + ": " + inner.Message);
                    }
                    task = taskObj as Task;
                    if (task == null)
                    {
                        throw new McpHandlerException(ErrorCodes.HandlerException,
                            "vrc.upload: BuildAndUpload did not return a Task");
                    }
                    await task;
                }
                finally
                {
                    if (uiWas.HasValue) SetBuilderUiEnabled(builder, uiWas.Value);
                }

                object uploadResult = null;
                Type taskType = task.GetType();
                if (taskType.IsGenericType)
                {
                    PropertyInfo rp = taskType.GetProperty("Result");
                    if (rp != null) uploadResult = rp.GetValue(task, null);
                }
                object resultId = HandlerUtil.GetFieldOrProp(uploadResult, "ID");
                string finalId = resultId != null ? resultId.ToString() : effectiveBlueprintId;
                if (string.IsNullOrWhiteSpace(finalId))
                {
                    // New content: BuildAndUpload returns a plain Task, and the
                    // fresh ID is only on the PipelineManager the SDK assigned
                    // (2026-11-09: the result reported "" for a new avatar/world).
                    Component idSource = pipeline;
                    if (pipeline == null && target == "world")
                    {
                        // The build has opened the scene again. Another scene has another world's ID.
                        idSource = FindSceneComponent("PipelineManager");
                        string scene = (string)subject["scene"];
                        if (idSource == null || (!string.IsNullOrEmpty(scene) && idSource.gameObject.scene.path != scene))
                        {
                            throw new McpHandlerException(ErrorCodes.HandlerException,
                                "vrc.upload: another scene was opened while the upload ran, so the ID of the new world " +
                                "is not known here. See on the VRChat website whether it has arrived before anything else");
                        }
                    }
                    finalId = HandlerUtil.GetFieldOrProp(idSource, "blueprintId") as string;
                }

                ctx.Report(95, "checking that VRChat has the new version", "verify");
                object uploaded = await ConfirmUpload(dataType, target, finalId, filesBefore, platform);

                ctx.Report(100, "upload complete", "upload");
                JObject done = new JObject
                {
                    ["uploaded"] = true,
                    ["target"] = target,
                    ["platform"] = Platform(),
                    ["name"] = name,
                    ["blueprintId"] = finalId,
                    ["version"] = HandlerUtil.GetFieldOrProp(uploaded, "Version") as int?,
                };
                if (content != null) done["avatar"] = HandlerUtil.GetHierarchyPath(content.transform);
                if (target == "world" && HasAiUsageSetting(dataType))
                {
                    done["aiUsage"] = new JArray(WorldAiUsage.SavedIn(
                        HandlerUtil.GetFieldOrProp(uploaded, "Tags") as IEnumerable<string>));
                }
                if (string.IsNullOrWhiteSpace(effectiveBlueprintId))
                {
                    // New content: the SDK wrote the new ID into the scene /
                    // prefab in memory only. Saving is left to the user.
                    done["note"] = "new content: save the scene so the new blueprintId is kept for the next upload";
                }
                return done;
            }
            catch (OperationCanceledException)
            {
                if (ctx.Token.IsCancellationRequested) throw; // job cancellation
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "vrc.upload: a request to VRChat timed out");
            }
            catch (McpHandlerException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // SDK 3.10.7+: its own check of the world's AI usage tags.
                if (ex.GetType().Name == "AiUsageException")
                    throw new McpHandlerException(ErrorCodes.InvalidParams,
                        "vrc.upload: the VRChat SDK refused the world's AI usage selection: " + ex.Message);
                // ValidationException carries what the control panel would list.
                List<string> reasons = HandlerUtil.GetFieldOrProp(ex, "Errors") as List<string>;
                if (reasons != null && reasons.Count > 0)
                    throw new McpHandlerException(ErrorCodes.HandlerException,
                        "vrc.upload failed: " + ex.Message + ": " + string.Join(" / ", reasons));
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "vrc.upload failed: " + ex.GetType().Name + ": " + MessageOf(ex) +
                    " (SDK control panel must be open and logged in; API surface may need adjustment)");
            }
        }

        /// <summary>
        /// Whether what has been checked is still what the SDK would build: null, or
        /// what has changed. A component of a scene that was closed meanwhile still
        /// answers with its old ID, but for Unity it is null.
        /// </summary>
        private static string ChangedMeanwhile(string target, GameObject avatar, Component pipeline,
            string storedId, string sdkUser, string platform)
        {
            if (CurrentSdkUserId() != sdkUser) return "the signed-in SDK user changed during preparation";
            if (EditorUserBuildSettings.activeBuildTarget.ToString() != platform) return "the build target changed during preparation";
            bool open = pipeline != null && (target == "avatar"
                ? avatar != null
                : pipeline == FindSceneComponent("PipelineManager") && CountPipelineManagers() == 1);
            if (!open) return "another scene was opened during preparation";
            return (HandlerUtil.GetFieldOrProp(pipeline, "blueprintId") as string) == storedId
                ? null
                : "the ID on the PipelineManager changed during preparation";
        }

        /// <summary>
        /// Null when the permission is for what is open now, else why it is not. It was looked up
        /// before the wait for the SDK's builder; ChangedMeanwhile knows only what came after that.
        /// </summary>
        internal static string OtherThanPermitted(JObject permitted, JObject now)
        {
            List<string> different = UploadTickets.Differences(permitted, now);
            return different.Count == 0
                ? null
                : string.Join(" and ", different) + " changed during preparation; the permission is not for what is open now";
        }

        /// <summary>
        /// The content's record as VRChat has it after the upload. Throws unless
        /// it lists a content file it did not list before. That BuildAndUpload
        /// returned is no proof: the SDK (3.10.7) swallows network timeouts and
        /// only logs it when a file could not be stored, up to its success event.
        /// A job.cancel does not stop this check: the upload is over by now.
        /// </summary>
        private static async Task<object> ConfirmUpload(Type dataType, string target, string id,
            HashSet<string> filesBefore, string platform)
        {
            string found = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (attempt > 0) await Task.Delay(3000);
                try
                {
                    object record = await LoadExistingContentData(dataType, target, id, CancellationToken.None);
                    if (!ContentFiles(record, platform).IsSubsetOf(filesBefore)) return record;
                    found = "no new content file in the record";
                }
                catch (Exception ex)
                {
                    found = MessageOf(ex);
                }
            }
            throw new McpHandlerException(ErrorCodes.HandlerException,
                "vrc.upload: the SDK returned without an error, but the new version could not be found on " +
                "VRChat (" + found + "). The SDK hides network timeouts, so the upload probably did not " +
                "arrive.");
        }

        /// <summary>The build target as VRChat's records name it.</summary>
        internal static string RecordPlatform(BuildTarget target)
            => target == BuildTarget.Android ? "android" : target == BuildTarget.iOS ? "ios" : "standalonewindows";

        /// <summary>
        /// URLs of the files (one per platform and Unity version) in a VRCWorld / VRCAvatar record.
        /// With a platform, those of another one are left out: another editor may be uploading them.
        /// </summary>
        internal static HashSet<string> ContentFiles(object record, string platform = null)
        {
            HashSet<string> urls = new HashSet<string>();
            IEnumerable packages = HandlerUtil.GetFieldOrProp(record, "UnityPackages") as IEnumerable;
            if (packages == null) return urls;
            foreach (object package in packages)
            {
                string of = HandlerUtil.GetFieldOrProp(package, "Platform") as string;
                if (platform != null && !string.IsNullOrEmpty(of) && of != platform) continue;
                string url = HandlerUtil.GetFieldOrProp(package, "AssetUrl") as string;
                if (!string.IsNullOrEmpty(url)) urls.Add(url);
            }
            return urls;
        }

        /// <summary>The SDK's ApiErrorException keeps VRChat's answer in ErrorMessage.</summary>
        private static string MessageOf(Exception ex)
        {
            if (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException;
            return HandlerUtil.GetFieldOrProp(ex, "ErrorMessage") as string ?? ex.Message;
        }

        /// <summary>The SDK checks this only after the permission is used, and then opens a dialog.</summary>
        private static string AccountRefusal(string target)
        {
            object user = CurrentSdkUser();
            if (user == null) return "SDK user not logged in";
            object allowed = HandlerUtil.GetFieldOrProp(user,
                target == "avatar" ? "canPublishAvatars" : "canPublishWorlds");
            return allowed is bool && !(bool)allowed
                ? "VRChat does not let this account upload " + target + "s yet"
                : null;
        }

        /// <summary>
        /// The SDK's own reason why it cannot build a world now, or null. The
        /// call also fills the scene list its build needs, which otherwise
        /// happens only when the panel shows its Builder tab.
        /// </summary>
        private static string WorldBuilderRefusal(object builder)
        {
            MethodInfo check = builder.GetType().GetMethod("IsValidBuilder", new[] { typeof(string).MakeByRefType() });
            if (check == null) return null;
            object[] args = { null };
            if ((bool)check.Invoke(builder, args)) return null;
            return "the VRChat SDK cannot build this world: " + (args[0] as string ?? "no reason given").Replace('\n', ' ');
        }

        /// <summary>
        /// The errors that the SDK itself lists for this world, or null. Its build refuses
        /// with the same list, but by then the permission is used. CreateValidationsGUI fills the
        /// list whenever the panel shows its Builder tab; what it draws here is seen by nobody.
        /// </summary>
        internal static string SdkListRefusal(object builder, Component descriptor)
        {
            try
            {
                object panel = HandlerUtil.GetFieldOrProp(builder, "_builder");
                MethodInfo fill = builder.GetType().GetMethod("CreateValidationsGUI", new[] { typeof(VisualElement) });
                MethodInfo reset = panel?.GetType().GetMethod("ResetIssues", Type.EmptyTypes);
                MethodInfo errors = panel?.GetType().GetMethod("GetGuiErrorsOrIssuesForItem",
                    new[] { typeof(UnityEngine.Object) });
                if (fill == null || reset == null || errors == null) return null;
                reset.Invoke(panel, null); // for some worlds the next line leaves what was found earlier
                fill.Invoke(builder, new object[] { new VisualElement() });
                List<string> found = new List<string>();
                foreach (object subject in new[] { descriptor, panel })
                {
                    foreach (object issue in (IEnumerable)errors.Invoke(panel, new[] { subject }))
                        found.Add((HandlerUtil.GetFieldOrProp(issue, "issueText") as string ?? "?").Replace('\n', ' '));
                }
                return found.Count == 0
                    ? null
                    : "the VRChat SDK will not build this world: " + string.Join("; ", found);
            }
            catch (Exception) { return null; } // never in the way of a build that the SDK accepts
        }

        /// <summary>A refusal before the permission is claimed: nothing has been changed yet.</summary>
        private static McpHandlerException Refused(string detail)
        {
            return new McpHandlerException(ErrorCodes.InvalidParams,
                "vrc.upload: not started (nothing was changed, the permission was not used): " + detail);
        }

        /// <summary>
        /// Set the SDK builder's UiEnabled (property or field) and return the
        /// previous value, or null when this SDK has no such member.
        /// </summary>
        private static bool? SetBuilderUiEnabled(object builder, bool value)
        {
            try
            {
                if (builder == null) return null;
                object prev = HandlerUtil.GetFieldOrProp(builder, "UiEnabled");
                if (!(prev is bool)) return null;
                if (HandlerUtil.TrySetProp(builder, "UiEnabled", value) ||
                    HandlerUtil.TrySetField(builder, "UiEnabled", value))
                {
                    return (bool)prev;
                }
                return null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Why updating existing content must be refused, or null when it may
        /// go ahead: the fetched record must be exactly the requested ID, owned
        /// by the signed-in SDK user, and already private. Anything unknown
        /// (no user, no author, no status) refuses.
        /// </summary>
        internal static string ExistingContentRefusal(
            string requestedId, string fetchedId, string authorId, string sdkUserId, string releaseStatus)
        {
            if (string.IsNullOrEmpty(sdkUserId)) return "SDK user not logged in";
            if (string.IsNullOrEmpty(requestedId) || fetchedId != requestedId)
                return "content identity mismatch";
            if (string.IsNullOrEmpty(authorId) || authorId != sdkUserId)
                return "content is not owned by the signed-in SDK user";
            if (releaseStatus != "private")
                return "existing content is not private; no update of public content allowed";
            return null;
        }

        private static object CurrentSdkUser()
        {
            Type apiUser = HandlerUtil.FindType("VRC.Core.APIUser");
            PropertyInfo current = apiUser == null ? null : apiUser.GetProperty("CurrentUser",
                BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
            return current == null ? null : current.GetValue(null, null);
        }

        private static string CurrentSdkUserId()
            => HandlerUtil.GetFieldOrProp(CurrentSdkUser(), "id") as string;

        private static object NewPrivateWorldData(Type dataType, string objectName, string thumbnailPath,
            WorldAiUsage aiUsage)
        {
            if (string.IsNullOrWhiteSpace(objectName))
                throw Refused("new world requires an explicit name");
            if (string.IsNullOrEmpty(thumbnailPath) || !File.Exists(thumbnailPath))
                throw Refused("new world requires an existing thumbnail");
            string aiRefusal = WorldAiUsage.NewWorldRefusal(HasAiUsageSetting(dataType), aiUsage);
            if (aiRefusal != null) throw Refused(aiRefusal);
            object data = Activator.CreateInstance(dataType);
            PropertyInfo release = dataType.GetProperty("ReleaseStatus");
            PropertyInfo worldName = dataType.GetProperty("Name");
            PropertyInfo capacity = dataType.GetProperty("Capacity");
            PropertyInfo recommended = dataType.GetProperty("RecommendedCapacity");
            PropertyInfo description = dataType.GetProperty("Description");
            PropertyInfo tags = dataType.GetProperty("Tags");
            if (release == null || !release.CanWrite || release.PropertyType != typeof(string) ||
                worldName == null || !worldName.CanWrite || worldName.PropertyType != typeof(string) ||
                capacity == null || !capacity.CanWrite || capacity.PropertyType != typeof(int) ||
                recommended == null || !recommended.CanWrite || recommended.PropertyType != typeof(int) ||
                description == null || !description.CanWrite || description.PropertyType != typeof(string) ||
                tags == null || !tags.CanWrite || tags.PropertyType != typeof(List<string>))
                throw Refused("required private-world metadata properties unavailable");
            release.SetValue(data, "private", null);
            worldName.SetValue(data, objectName, null);
            // SDK 3.10.5's new-world UI defaults (builder lines 1529-30).
            // VRCApi.CreateNewWorld forwards capacities without clamping.
            capacity.SetValue(data, 32, null);
            recommended.SetValue(data, 16, null);
            description.SetValue(data, string.Empty, null);
            tags.SetValue(data, aiUsage != null ? aiUsage.Tags : new List<string>(), null);
            if (aiUsage != null) SetRequiredContentProperty(data, "AiDisclosure", aiUsage.Details ?? string.Empty);
            if ((HandlerUtil.GetFieldOrProp(data, "ReleaseStatus") as string) != "private")
                throw Refused("private metadata could not be established");
            object maxValue = HandlerUtil.GetFieldOrProp(data, "Capacity");
            object recommendedValue = HandlerUtil.GetFieldOrProp(data, "RecommendedCapacity");
            if (!(maxValue is int) || !(recommendedValue is int) ||
                (int)maxValue <= 0 || (int)recommendedValue <= 0 ||
                (int)recommendedValue > (int)maxValue)
                throw Refused("new-world capacities could not be established");
            return data;
        }

        private static void EnsureUploadCredentials()
        {
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public |
                                       BindingFlags.NonPublic;
            Type credentialsType = HandlerUtil.FindType("VRC.Core.ApiCredentials");
            if (credentialsType == null)
            {
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "vrc.upload: SDK ApiCredentials type not found");
            }

            MethodInfo getAuth = credentialsType.GetMethod("GetAuthToken", flags);
            MethodInfo getTfa = credentialsType.GetMethod("GetTwoFactorAuthToken", flags);
            string authToken = getAuth != null ? getAuth.Invoke(null, null) as string : null;
            if (!string.IsNullOrEmpty(authToken)) return;

            Type cookieJarType = HandlerUtil.FindType("BestHTTP.Cookies.CookieJar");
            MethodInfo getAll = cookieJarType != null
                ? cookieJarType.GetMethod("GetAll", flags, null, Type.EmptyTypes, null)
                : null;
            IEnumerable cookies = getAll != null ? getAll.Invoke(null, null) as IEnumerable : null;
            string tfaToken = getTfa != null ? getTfa.Invoke(null, null) as string : null;
            if (cookies != null)
            {
                foreach (object cookie in cookies)
                {
                    if (cookie == null) continue;
                    string name = HandlerUtil.GetFieldOrProp(cookie, "Name") as string;
                    string value = HandlerUtil.GetFieldOrProp(cookie, "Value") as string;
                    string domain = HandlerUtil.GetFieldOrProp(cookie, "Domain") as string;
                    if (string.IsNullOrEmpty(value) || !IsVrchatApiCookieDomain(domain)) continue;
                    if (name == "auth") authToken = value;
                    else if (name == "twoFactorAuth" && string.IsNullOrEmpty(tfaToken)) tfaToken = value;
                }
            }

            if (string.IsNullOrEmpty(authToken))
            {
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "vrc.upload: SDK login is visible but no usable VRChat auth cookie is available; " +
                    "sign in again in the SDK Account panel first");
            }

            Type apiUserType = HandlerUtil.FindType("VRC.Core.APIUser");
            PropertyInfo currentUserProperty = apiUserType != null
                ? apiUserType.GetProperty("CurrentUser", flags)
                : null;
            object currentUser = currentUserProperty != null
                ? currentUserProperty.GetValue(null, null)
                : null;
            string username = currentUser != null
                ? HandlerUtil.GetFieldOrProp(currentUser, "username") as string
                : null;
            string humanName = currentUser != null
                ? HandlerUtil.GetFieldOrProp(currentUser, "displayName") as string
                : null;
            if (string.IsNullOrEmpty(username)) username = "vrchat-user";
            if (string.IsNullOrEmpty(humanName)) humanName = username;

            Type[] signature = { typeof(string), typeof(string), typeof(string), typeof(string), typeof(string) };
            MethodInfo set = credentialsType.GetMethod("Set", flags, null, signature, null);
            if (set == null)
            {
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "vrc.upload: SDK ApiCredentials.Set signature not found");
            }
            set.Invoke(null, new object[]
            {
                humanName, username, "vrchat", authToken, tfaToken ?? string.Empty
            });

            string synchronized = getAuth != null ? getAuth.Invoke(null, null) as string : null;
            if (string.IsNullOrEmpty(synchronized))
            {
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "vrc.upload: SDK API credential synchronization failed");
            }
        }

        private static bool IsVrchatApiCookieDomain(string domain)
        {
            if (string.IsNullOrEmpty(domain)) return false;
            return string.Equals(domain.TrimStart('.'), "api.vrchat.cloud",
                StringComparison.OrdinalIgnoreCase);
        }

        private static void SetRequiredContentProperty(object data, string propertyName, object value)
        {
            if (!HandlerUtil.TrySetProp(data, propertyName, value) ||
                HandlerUtil.GetFieldOrProp(data, propertyName) == null)
            {
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "vrc.upload: SDK content data is missing writable property '" +
                    propertyName + "'");
            }
        }

        private static void ValidateRequiredContentMetadata(object data)
        {
            string[] required = { "Name", "Description", "Tags", "ReleaseStatus" };
            for (int i = 0; i < required.Length; i++)
            {
                if (HandlerUtil.GetFieldOrProp(data, required[i]) == null)
                {
                    throw new McpHandlerException(ErrorCodes.HandlerException,
                        "vrc.upload: SDK content metadata '" + required[i] +
                        "' is null; refusing an unsafe upload");
                }
            }
        }

        private static async Task<object> LoadExistingContentData(Type dataType, string target,
            string blueprintId, CancellationToken token)
        {
            Type apiType = HandlerUtil.FindType("VRC.SDKBase.Editor.Api.VRCApi");
            if (apiType == null)
            {
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "vrc.upload: VRCApi type not found while loading existing metadata");
            }

            string getterName = target == "avatar" ? "GetAvatar" : "GetWorld";
            MethodInfo getter = null;
            MethodInfo[] methods = apiType.GetMethods(BindingFlags.Static | BindingFlags.Public);
            for (int i = 0; i < methods.Length; i++)
            {
                Type returnType = methods[i].ReturnType;
                if (methods[i].Name == getterName && returnType.IsGenericType &&
                    returnType.GetGenericTypeDefinition() == typeof(Task<>) &&
                    returnType.GetGenericArguments()[0] == dataType)
                {
                    getter = methods[i];
                    break;
                }
            }
            if (getter == null)
            {
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "vrc.upload: VRCApi." + getterName + " method not found");
            }

            ParameterInfo[] prms = getter.GetParameters();
            object[] args = new object[prms.Length];
            for (int i = 0; i < prms.Length; i++)
            {
                Type pt = prms[i].ParameterType;
                if (pt == typeof(string)) args[i] = blueprintId;
                else if (pt == typeof(bool)) args[i] = true;
                else if (pt == typeof(CancellationToken)) args[i] = token;
                else if (prms[i].HasDefaultValue) args[i] = prms[i].DefaultValue;
                else
                {
                    throw new McpHandlerException(ErrorCodes.HandlerException,
                        "vrc.upload: unsupported parameter on VRCApi." + getterName +
                        ": " + prms[i].Name);
                }
            }

            object taskObject;
            try
            {
                taskObject = getter.Invoke(null, args);
            }
            catch (TargetInvocationException tie)
            {
                Exception inner = tie.InnerException ?? tie;
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "vrc.upload: could not load existing metadata: " + inner.Message);
            }
            Task task = taskObject as Task;
            if (task == null)
            {
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "vrc.upload: VRCApi." + getterName + " did not return a Task");
            }
            await task;

            PropertyInfo resultProperty = task.GetType().GetProperty("Result",
                BindingFlags.Instance | BindingFlags.Public);
            object result = resultProperty != null ? resultProperty.GetValue(task, null) : null;
            if (result == null)
            {
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "vrc.upload: VRCApi." + getterName + " returned no metadata");
            }
            return result;
        }

        private static async Task<object> PollForBuilder(Type panelType, Type iface, JobContext ctx)
        {
            MethodInfo generic = null;
            MethodInfo[] methods = panelType.GetMethods(BindingFlags.Static | BindingFlags.Public);
            for (int i = 0; i < methods.Length; i++)
            {
                if (methods[i].Name == "TryGetBuilder" && methods[i].IsGenericMethodDefinition &&
                    methods[i].GetParameters().Length == 1)
                {
                    generic = methods[i];
                    break;
                }
            }
            if (generic == null) return null;
            MethodInfo tryGet = generic.MakeGenericMethod(iface);

            for (int attempt = 0; attempt < 20; attempt++)
            {
                object[] args = new object[] { null };
                bool ok = false;
                try { ok = (bool)tryGet.Invoke(null, args); }
                catch { }
                if (ok && args[0] != null) return args[0];
                ctx.Report(null, "waiting for SDK builder (" + (attempt + 1) + "/20)", "panel");
                await Task.Delay(500, ctx.Token);
            }
            return null;
        }

        /// <summary>
        /// The plain overload: content data plus thumbnailPath, nothing extra.
        /// The SDK also has overloads with a build signature (worlds) or
        /// platform overrides (avatars); which one reflection lists first is not
        /// guaranteed, and a thumbnail path must never land in another string
        /// parameter. Null (refused before the permission is used) when no overload fits.
        /// </summary>
        internal static MethodInfo PickBuildAndUpload(Type iface, Type dataType)
        {
            MethodInfo best = null;
            foreach (MethodInfo method in iface.GetMethods())
            {
                if (method.Name != "BuildAndUpload") continue;
                ParameterInfo[] prms = method.GetParameters();
                if (!Array.Exists(prms, p => p.ParameterType == dataType)) continue;
                if (!Array.Exists(prms, IsThumbnailPath)) continue;
                if (best == null || prms.Length < best.GetParameters().Length) best = method;
            }
            return best;
        }

        private static bool IsThumbnailPath(ParameterInfo p)
            => p.ParameterType == typeof(string) && p.Name == "thumbnailPath";

        private static object[] BuildArgs(MethodInfo method, GameObject content, object data,
            Type dataType, string thumbnailPath, JobContext ctx)
        {
            ParameterInfo[] prms = method.GetParameters();
            object[] args = new object[prms.Length];
            for (int i = 0; i < prms.Length; i++)
            {
                Type pt = prms[i].ParameterType;
                if (pt == typeof(GameObject)) args[i] = content;
                else if (pt == dataType) args[i] = data;
                else if (IsThumbnailPath(prms[i])) args[i] = thumbnailPath;
                else if (pt == typeof(System.Threading.CancellationToken)) args[i] = ctx.Token;
                else if (prms[i].HasDefaultValue) args[i] = prms[i].DefaultValue;
                else args[i] = pt.IsValueType ? Activator.CreateInstance(pt) : null;
            }
            return args;
        }

        private static void TryHookEvent(object builder, Type iface, string eventName, Action callback)
        {
            try
            {
                EventInfo ev = builder.GetType().GetEvent(eventName);
                if (ev == null && iface != null) ev = iface.GetEvent(eventName);
                if (ev == null || ev.EventHandlerType == null) return;
                MethodInfo invoke = ev.EventHandlerType.GetMethod("Invoke");
                if (invoke == null || invoke.ReturnType != typeof(void)) return;
                ParameterInfo[] prms = invoke.GetParameters();
                ParameterExpression[] pes = new ParameterExpression[prms.Length];
                for (int i = 0; i < prms.Length; i++)
                {
                    pes[i] = Expression.Parameter(prms[i].ParameterType, "p" + i);
                }
                Expression body = Expression.Invoke(Expression.Constant(callback));
                LambdaExpression lambda = Expression.Lambda(ev.EventHandlerType, body, pes);
                ev.AddEventHandler(builder, lambda.Compile());
            }
            catch { }
        }

        // ---- shared lookups -------------------------------------------------

        /// <summary>
        /// The avatar with exactly that path, or the only one in the open scenes.
        /// Never a guess: the upload replaces what VRChat has.
        /// </summary>
        internal static GameObject ResolveAvatarContent(string objectName)
        {
            List<GameObject> avatars = HandlerUtil.SceneAvatars();
            bool named = !string.IsNullOrEmpty(objectName);
            GameObject avatar = named ? HandlerUtil.FindSceneObjectByPath(objectName)
                : avatars.Count == 1 ? avatars[0] : null;
            if (avatar != null && avatars.Contains(avatar)) return avatar;
            throw new McpHandlerException(ErrorCodes.InvalidParams, "vrc.upload: " +
                (named ? "no avatar (an object with a VRCAvatarDescriptor) has the path '" + objectName + "'"
                    : avatars.Count == 0 ? "no avatar found"
                    : "say with object_name which avatar to upload") +
                "; avatars in the open scenes: " + HandlerUtil.Paths(avatars));
        }

        private static Component FindSceneComponent(string shortName)
        {
            List<GameObject> roots = HandlerUtil.GetAllSceneRoots();
            for (int i = 0; i < roots.Count; i++)
            {
                List<Component> found = HandlerUtil.ComponentsByTypeName(roots[i], shortName);
                if (found.Count > 0) return found[0];
            }
            return null;
        }

        private static bool ReadBool(JObject p, string name, bool fallback)
        {
            JToken t = p != null ? p[name] : null;
            if (t == null || t.Type == JTokenType.Null) return fallback;
            try { return t.Value<bool>(); }
            catch { return fallback; }
        }
    }
}
#endif // MCP_VRCSDK3_AVATARS || MCP_VRCSDK3_WORLDS
