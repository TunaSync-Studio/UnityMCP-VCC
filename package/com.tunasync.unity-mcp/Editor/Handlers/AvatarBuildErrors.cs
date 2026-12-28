// What keeps the VRChat SDK from building an avatar, as far as it can be seen before the
// build. The SDK itself looks at the finished copy, after NDMF and the like, and by then a
// real upload has used its permission.
// VRC SDK access is reflection/name-based (same doctrine as VrcHandlers).
#if MCP_VRCSDK3_AVATARS || MCP_VRCSDK3_WORLDS
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;

namespace TunaSync.UnityMCP.Editor
{
    internal static class AvatarBuildErrors
    {
        /// <summary>
        /// The errors that are certain. `doubts` gets those that a build tool on this avatar
        /// (Avatar Optimizer, VRCFury, a converter for Quest) may put right before the SDK looks.
        /// </summary>
        internal static List<string> Of(GameObject avatar, List<string> doubts = null)
        {
            List<string> errors = new List<string>();
            List<string> repairable = new List<string>();
            List<Type> tools = BuildTools(avatar);
            Component descriptor = avatar.GetComponent("VRCAvatarDescriptor");
            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            bool mobile = target == BuildTarget.Android || target == BuildTarget.iOS;
            // VRCFury adds an Animator and avatar masks, turns on Streaming Mip Maps and Load In Background, ...
            List<string> usual = tools.Exists(tool => IsFrom(tool, "VF.")) ? repairable : errors;
            // A converter for Quest makes other materials and takes components off.
            List<string> converted = mobile ? repairable : usual;
            List<string> taken = mobile ? repairable : errors;

            string format = VrcUploadExecutor.TextureFormatRefusal();
            if (format != null) errors.Add(format);
            CheckAnimator(avatar, descriptor, usual);
            CheckBones(avatar, errors, repairable);
            if (Is(descriptor, "lipSync", "VisemeBlendShape") && Asset(descriptor, "VisemeSkinnedMesh") == null)
                usual.Add("the avatar's lip sync is set to Viseme Blend Shape without a face mesh, and the SDK does not " +
                    "build it like that: set VisemeSkinnedMesh of the VRCAvatarDescriptor, or another lipSync");
            List<Component> old = HandlerUtil.ComponentsByTypeName(avatar, "DynamicBone");
            old.AddRange(HandlerUtil.ComponentsByTypeName(avatar, "DynamicBoneCollider"));
            old.RemoveAll(component => IsEditorOnly(component.transform));
            if (old.Count > 0)
                taken.Add("the SDK builds no avatar with DynamicBone components; VRChat has PhysBones instead: " +
                    HandlerUtil.Paths(old.ConvertAll(c => c.gameObject)));
            CheckComponents(avatar, taken, doubts);
            CheckParticles(avatar, taken);
            CheckLimits(avatar, mobile, repairable);
            CheckTextures(avatar, converted);
            CheckSounds(avatar, descriptor, converted);
            CheckMenu(descriptor, usual, repairable);
            CheckSyncedBits(avatar, descriptor, tools, errors, repairable, doubts);
            CheckModels(avatar, repairable);
            if (mobile) CheckForMobile(avatar, target, repairable);

            if (tools.Count == 0) errors.AddRange(repairable);
            else if (doubts != null && repairable.Count > 0)
            {
                string names = string.Join(", ", tools.GetRange(0, Math.Min(5, tools.Count)).ConvertAll(t => t.Name));
                foreach (string what in repairable)
                    doubts.Add(what + " (unless the build changes it: the avatar has " + names + ")");
            }
            return errors;
        }

        /// <summary>The kinds of components on the avatar that only take part in its build, without the SDK's own.</summary>
        internal static List<Type> BuildTools(GameObject avatar)
        {
            Type marker = HandlerUtil.FindType("VRC.SDKBase.IEditorOnly");
            List<Type> tools = new List<Type>();
            foreach (MonoBehaviour component in avatar.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (marker == null || !marker.IsInstanceOfType(component)) continue;
                Type type = component.GetType();
                if (!IsFrom(type, "VRC.") && !tools.Contains(type)) tools.Add(type);
            }
            return tools;
        }

        private static void CheckComponents(GameObject avatar, List<string> errors, List<string> doubts)
        {
            try
            {
                string refused = ComponentsNotAllowed(avatar);
                if (refused != null) errors.Add(refused);
            }
            catch (Exception ex)
            {
                if (doubts != null)
                    doubts.Add("could not run the SDK's check for components that are not allowed on avatars (" +
                        (ex.InnerException ?? ex).Message + "); the SDK repeats it when an upload starts");
            }
        }

        /// <summary>
        /// The components that the SDK does not build an avatar with, as a sentence, or null.
        /// Asks the SDK's own search. That lives in VRC.SDK3.Validation; older SDKs had it in
        /// VRC.SDKBase.Validation, the only place this looked up to 2.6.10 - and finding nothing
        /// there passed as "nothing illegal". Throws when neither has it.
        /// </summary>
        internal static string ComponentsNotAllowed(GameObject avatar)
        {
            MethodInfo find = null;
            foreach (string typeName in new[]
                { "VRC.SDK3.Validation.AvatarValidation", "VRC.SDKBase.Validation.AvatarValidation" })
            {
                Type validation = HandlerUtil.FindType(typeName);
                if (validation == null) continue;
                find = validation.GetMethod("FindIllegalComponents",
                    BindingFlags.Static | BindingFlags.Public, null, new[] { typeof(GameObject) }, null);
                if (find != null) break;
            }
            if (find == null) throw new MissingMethodException("AvatarValidation.FindIllegalComponents not found");

            Dictionary<string, string> firstOfType = new Dictionary<string, string>();
            foreach (Component component in (IEnumerable)find.Invoke(null, new object[] { avatar }))
            {
                if (component == null) continue; // a missing script
                string type = component.GetType().Name;
                // The SDK removes these two itself instead of refusing.
                if (type == "PipelineSaver" || type == "ParentChangeDetector") continue;
                // Named by the checks that also say what takes their place.
                if (type == "DynamicBone" || type == "DynamicBoneCollider" || component is IConstraint) continue;
                if (!firstOfType.ContainsKey(type))
                    firstOfType[type] = type + " (" + HandlerUtil.GetHierarchyPath(component.transform) + ")";
            }
            if (firstOfType.Count == 0) return null;
            return "the VRChat SDK does not allow these components on an avatar and will not build it: " +
                string.Join(", ", firstOfType.Values);
        }

        private static void CheckAnimator(GameObject avatar, Component descriptor, List<string> errors)
        {
            Animator animator;
            if (!avatar.TryGetComponent(out animator))
            {
                errors.Add("the avatar has no Animator, and the SDK does not build one without");
                return;
            }
            if (!animator.isHuman) return;
            if (!avatar.activeSelf)
                errors.Add("the avatar is inactive, and the SDK does not build it like that: activate it first");
            foreach (object layer in Items(descriptor, "baseAnimationLayers"))
            {
                AnimatorController controller = Asset(layer, "animatorController") as AnimatorController;
                if (controller == null || !Is(layer, "type", "Gesture") || Is(layer, "isDefault", "True")) continue;
                AnimatorControllerLayer[] layers = controller.layers;
                if (layers.Length > 0 && layers[0].avatarMask == null)
                    errors.Add("the first layer of the avatar's Gesture controller has no avatar mask, and the SDK " +
                        "does not build it like that: " + AssetDatabase.GetAssetPath(controller));
            }
        }

        private static readonly HumanBodyBones[] NeededBones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
        };

        /// <summary>What a humanoid rig has to have for the SDK, and Unity itself can do without.</summary>
        private static void CheckBones(GameObject avatar, List<string> errors, List<string> repairable)
        {
            Animator animator;
            if (!avatar.activeInHierarchy || !avatar.TryGetComponent(out animator) || !animator.isHuman) return;

            // The SDK's way: only Rebind looks for the root again, and this one leaves the pose alone.
            MethodInfo rebind = typeof(Animator).GetMethod("Rebind", BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(bool) }, null);
            if (rebind != null && !EditorApplication.isPlaying && SdkHas("TryCheckHumanoidAvatarRootHierarchy"))
            {
                rebind.Invoke(animator, new object[] { false });
                Transform root = animator.avatarRoot;
                if (root != null && root != avatar.transform && root.IsChildOf(avatar.transform))
                    errors.Add("the avatar's armature is not a direct child of the avatar, and the SDK does not build it like " +
                        "that: move the children of " + HandlerUtil.GetHierarchyPath(root) + " up to the avatar itself");
            }

            List<string> missing = new List<string>();
            foreach (HumanBodyBones bone in NeededBones)
            {
                if (animator.GetBoneTransform(bone) == null) missing.Add(bone.ToString());
            }
            if (missing.Count > 0)
            {
                errors.Add("the SDK builds no humanoid avatar without these bones: " + string.Join(", ", missing) +
                    "; assign them in the import settings of its model (Rig, Configure)");
                return;
            }

            Transform chest = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            List<GameObject> apart = new List<GameObject>();
            foreach (HumanBodyBones bone in new[]
                { HumanBodyBones.Neck, HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder })
            {
                Transform at = animator.GetBoneTransform(bone);
                if (at.parent != chest) apart.Add(at.gameObject);
            }
            if (apart.Count > 0)
                errors.Add("the SDK builds a humanoid avatar only when its neck and both shoulders are direct children of the " +
                    "chest (" + chest.name + "): " + HandlerUtil.Paths(apart));

            float height = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position.y - avatar.transform.position.y;
            if (height < 0.2f)
                repairable.Add("the avatar is too small for the SDK: its shoulders are " + Mathf.RoundToInt(height * 100f) +
                    " cm above its feet, and 20 is the least");
        }

        /// <summary>Particles and trails that remove their object, or push what players hold.</summary>
        private static void CheckParticles(GameObject avatar, List<string> errors)
        {
            if (!SdkHas("ScanAvatarForProblematicParticleSystems")) return;
            Type layers = HandlerUtil.FindType("VRC.Utility.LayerHelper");
            FieldInfo mask = layers != null
                ? layers.GetField("Mask_ParticleCollisionForceForbiddenLayerMask", BindingFlags.Static | BindingFlags.Public) : null;
            int held = mask != null && mask.GetValue(null) is LayerMask found ? found.value : 0;
            List<GameObject> ending = new List<GameObject>();
            List<GameObject> pushing = new List<GameObject>();
            foreach (ParticleSystem particles in Uploaded<ParticleSystem>(avatar))
            {
                ParticleSystemStopAction end = particles.main.stopAction;
                if (end == ParticleSystemStopAction.Destroy ||
                    (end == ParticleSystemStopAction.Disable && particles.gameObject == avatar)) ending.Add(particles.gameObject);
                ParticleSystem.CollisionModule collision = particles.collision;
                // "> 0" as in the SDK: the mask is negative in a project without VRChat's layers, and it refuses nothing there.
                if (collision.type == ParticleSystemCollisionType.World && collision.colliderForce != 0f &&
                    (collision.collidesWith.value & held) > 0) pushing.Add(particles.gameObject);
            }
            foreach (TrailRenderer trail in Uploaded<TrailRenderer>(avatar))
            {
                if (trail.autodestruct) ending.Add(trail.gameObject);
            }
            if (ending.Count > 0)
                errors.Add("the SDK builds no avatar with particles or trails that remove their object at their end; set Stop " +
                    "Action to None (ParticleSystem.main.stopAction), or Autodestruct to off (TrailRenderer.autodestruct), on " +
                    HandlerUtil.Paths(ending));
            if (pushing.Count > 0)
                errors.Add("the SDK builds no avatar with particles that push pickups or items; set Collider Force to 0 " +
                    "(ParticleSystem.collision.colliderForce) on " + HandlerUtil.Paths(pushing));
        }

        /// <summary>How many components of a kind an avatar may have. For most of them the SDK has its own words.</summary>
        private static void CheckLimits(GameObject avatar, bool mobile, List<string> repairable)
        {
            List<Component> chops = HandlerUtil.ComponentsByTypeName(avatar, "VRCHeadChop");
            chops.RemoveAll(component => IsEditorOnly(component.transform));
            int? most = Limit("VRC.SDK3.Avatars.Components.VRCHeadChop", "MaxComponentCount");
            if (chops.Count > most)
                repairable.Add("the avatar has " + chops.Count + " VRCHeadChop components, and the SDK builds none with more than " + most);

            List<Component> global = HandlerUtil.ComponentsByTypeName(avatar, "VRCPhysBoneCollider");
            global.RemoveAll(component => IsEditorOnly(component.transform) || Is(component, "globalCollision", "False"));
            most = Limit("VRC.SDKBase.Validation.AvatarValidation", "MAX_AVD_GLOBAL_COLLIDERS_PER_AVATAR");
            if (global.Count > most)
                repairable.Add("the avatar has " + global.Count + " PhysBone colliders with Global Collision, and the SDK builds " +
                    "none with more than " + most + "; set it to False on some of " +
                    HandlerUtil.Paths(global.ConvertAll(c => c.gameObject)));

            Type display = HandlerUtil.FindType("VRC.SDKBase.Validation.Performance.SDKPerformanceDisplay");
            MethodInfo text = display != null
                ? display.GetMethod("GetSDKPerformanceInfoText", BindingFlags.Static | BindingFlags.Public) : null;
            ParameterInfo[] takes = text != null ? text.GetParameters() : new ParameterInfo[0];
            int error = Array.FindIndex(takes, parameter => parameter.Name == "errorText");
            object stats = error >= 0 ? VrcHandlers.CalculatePerformanceStats(avatar, mobile) : null;
            if (stats == null || !takes[1].ParameterType.IsEnum) return;
            foreach (object category in Enum.GetValues(takes[1].ParameterType))
            {
                object[] args = new object[takes.Length];
                args[0] = stats;
                args[1] = category;
                try { text.Invoke(null, args); }
                catch (TargetInvocationException) { continue; } // the last value is only their number
                if (!string.IsNullOrEmpty(args[error] as string))
                    repairable.Add("the SDK does not build the avatar like this: " + args[error]);
            }
        }

        /// <summary>Whether this SDK makes the check of that name: older ones build what newer ones refuse.</summary>
        private static bool SdkHas(string check)
        {
            Type builder = HandlerUtil.FindType("VRC.SDK3A.Editor.VRCSdkControlPanelAvatarBuilder");
            return builder != null && Array.Exists(builder.GetMethods(BindingFlags.Instance | BindingFlags.Static |
                BindingFlags.Public | BindingFlags.NonPublic), method => method.Name == check);
        }

        /// <summary>One of the SDK's own limits. Null in an SDK that does not have it.</summary>
        private static int? Limit(string typeName, string name)
        {
            Type type = HandlerUtil.FindType(typeName);
            FieldInfo field = type != null ? type.GetField(name, BindingFlags.Static | BindingFlags.Public) : null;
            return field != null ? Convert.ToInt32(field.GetValue(null)) : (int?)null;
        }

        private static void CheckTextures(GameObject avatar, List<string> errors)
        {
            int? most = Limit("VRCSdkControlPanel", "MAX_SDK_TEXTURE_SIZE");
            SortedSet<string> large = new SortedSet<string>(StringComparer.Ordinal);
            SortedSet<string> textures = new SortedSet<string>(StringComparer.Ordinal);
            HashSet<UnityEngine.Object> seen = new HashSet<UnityEngine.Object>();
            foreach (Renderer renderer in Uploaded<Renderer>(avatar))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null || !seen.Add(material)) continue;
                    foreach (int id in material.GetTexturePropertyNameIDs())
                    {
                        Texture texture = material.GetTexture(id);
                        if (texture == null || !seen.Add(texture)) continue;
                        string path = AssetDatabase.GetAssetPath(texture);
                        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                        if (importer != null && importer.mipmapEnabled && !importer.streamingMipmaps) textures.Add(path);
                        if (importer != null && importer.maxTextureSize > most) large.Add(path);
                    }
                }
            }
            if (textures.Count > 0)
                errors.Add("the SDK builds no avatar with a texture that has mipmaps but not 'Streaming Mip Maps'; " +
                    "turn that on in the import settings (TextureImporter.streamingMipmaps) of " + Some(textures));
            if (large.Count > 0)
                errors.Add("the SDK builds no avatar with a texture whose Max Size is over " + most + "; lower it in the import " +
                    "settings (TextureImporter.maxTextureSize) of " + Some(large));
        }

        /// <summary>The sounds of its audio sources and of the VRCAnimatorPlayAudio in its animator layers.</summary>
        private static void CheckSounds(GameObject avatar, Component descriptor, List<string> errors)
        {
            List<AudioClip> clips = new List<AudioClip>();
            foreach (AudioSource source in Uploaded<AudioSource>(avatar)) clips.Add(source.clip);
            foreach (object layer in Items(descriptor, "baseAnimationLayers"))
            {
                AnimatorController controller = Asset(layer, "animatorController") as AnimatorController;
                if (controller == null) continue;
                foreach (StateMachineBehaviour behaviour in controller.GetBehaviours<StateMachineBehaviour>())
                {
                    foreach (object clip in Items(behaviour, "Clips")) clips.Add(clip as AudioClip);
                }
            }

            SortedSet<string> sounds = new SortedSet<string>(StringComparer.Ordinal);
            foreach (AudioClip clip in clips)
            {
                if (clip != null && clip.loadType == AudioClipLoadType.DecompressOnLoad && !clip.loadInBackground)
                    sounds.Add(AssetDatabase.GetAssetPath(clip));
            }
            if (sounds.Count > 0)
                errors.Add("the SDK builds no avatar with a sound that is loaded with 'Decompress On Load' but " +
                    "without 'Load In Background'; turn that on (AudioImporter.loadInBackground) for " + Some(sounds));
        }

        private static readonly PropertyInfo LegacyBlendShapeNormals = typeof(ModelImporter).GetProperty(
            "legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShapes",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        /// <summary>Both are what Unity sets for a new model. A tool that makes a mesh of its own out of it ends them.</summary>
        private static void CheckModels(GameObject avatar, List<string> repairable)
        {
            SortedSet<string> unreadable = new SortedSet<string>(StringComparer.Ordinal);
            SortedSet<string> calculated = new SortedSet<string>(StringComparer.Ordinal);
            HashSet<Mesh> meshes = new HashSet<Mesh>();
            foreach (SkinnedMeshRenderer skin in Uploaded<SkinnedMeshRenderer>(avatar)) meshes.Add(skin.sharedMesh);
            foreach (MeshFilter filter in Uploaded<MeshFilter>(avatar)) meshes.Add(filter.sharedMesh);
            foreach (ParticleSystemRenderer particles in Uploaded<ParticleSystemRenderer>(avatar))
            {
                Mesh[] own = new Mesh[particles.meshCount];
                particles.GetMeshes(own);
                meshes.UnionWith(own);
            }
            foreach (Mesh mesh in meshes)
            {
                string path = mesh != null ? AssetDatabase.GetAssetPath(mesh) : "";
                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) continue;
                if (!importer.isReadable) unreadable.Add(path);
                if (importer.importBlendShapeNormals == ModelImporterNormals.Calculate && LegacyBlendShapeNormals != null &&
                    Equals(LegacyBlendShapeNormals.GetValue(importer), false)) calculated.Add(path);
            }
            if (unreadable.Count > 0)
                repairable.Add("the SDK builds no avatar with a model that is imported without 'Read/Write'; turn that " +
                    "on in the import settings (ModelImporter.isReadable) of " + Some(unreadable));
            if (calculated.Count > 0)
                repairable.Add("the SDK builds no avatar with a model whose 'Blend Shape Normals' are set to Calculate; choose " +
                    "Import or None (ModelImporter.importBlendShapeNormals), or turn on 'Legacy Blend Shape Normals', for " +
                    Some(calculated));
        }

        private static void CheckMenu(Component descriptor, List<string> errors, List<string> repairable)
        {
            UnityEngine.Object root = Asset(descriptor, "expressionsMenu");
            UnityEngine.Object list = Asset(descriptor, "expressionParameters");
            Dictionary<string, string> declared = new Dictionary<string, string>();
            foreach (object parameter in Items(list, "parameters"))
            {
                string name = HandlerUtil.GetFieldOrProp(parameter, "name") as string;
                if (!string.IsNullOrEmpty(name) && !declared.ContainsKey(name))
                    declared[name] = Convert.ToString(HandlerUtil.GetFieldOrProp(parameter, "valueType"));
            }

            SortedSet<string> unknown = new SortedSet<string>(StringComparer.Ordinal);
            SortedSet<string> switches = new SortedSet<string>(StringComparer.Ordinal);
            SortedSet<string> icons = new SortedSet<string>(StringComparer.Ordinal);
            List<object> controls = new List<object>();
            AddControls(root, controls, new HashSet<UnityEngine.Object>());
            foreach (object control in controls)
            {
                foreach (string name in MenuControlParams.Names(control))
                {
                    if (!declared.ContainsKey(name)) unknown.Add(name);
                }
                if (Convert.ToString(HandlerUtil.GetFieldOrProp(control, "type")).EndsWith("Puppet", StringComparison.Ordinal))
                {
                    foreach (string name in MenuControlParams.SubNames(control))
                    {
                        string type;
                        if (declared.TryGetValue(name, out type) && type == "Bool")
                            switches.Add(name + " (" + HandlerUtil.GetFieldOrProp(control, "name") + ")");
                    }
                }
                AddIcon(control, icons);
                foreach (object label in Items(control, "labels")) AddIcon(label, icons);
            }
            if (list != null && switches.Count > 0)
                errors.Add("the SDK builds no avatar whose menu has a radial or axis control for a parameter of the type " +
                    "Bool; it has to be a Float: " + Some(switches));

            // Modular Avatar does this in every build: it makes what is missing, clears such names and makes small icons.
            if (HandlerUtil.FindType("nadena.dev.modular_avatar.core.ModularAvatarMenuItem") != null) return;
            if ((root == null) != (list == null))
                repairable.Add("the VRCAvatarDescriptor has " + (root == null
                    ? "expression parameters but no expressions menu" : "an expressions menu but no expression parameters") +
                    ", and the SDK wants both or neither");
            if (list != null && unknown.Count > 0)
                repairable.Add("the menu uses parameters that the avatar's expression parameters do not have, and the SDK " +
                    "does not build it like that: " + Some(unknown));
            if (icons.Count > 0)
                repairable.Add("the SDK builds no avatar with menu icons that are larger than 256 pixels or not compressed; " +
                    "change that in the import settings (TextureImporter.maxTextureSize, textureCompression) of " + Some(icons));
        }

        private static void AddControls(UnityEngine.Object menu, List<object> controls, HashSet<UnityEngine.Object> seen)
        {
            if (menu == null || !seen.Add(menu)) return;
            foreach (object control in Items(menu, "controls"))
            {
                controls.Add(control);
                if (Is(control, "type", "SubMenu")) AddControls(Asset(control, "subMenu"), controls, seen);
            }
        }

        private static void AddIcon(object of, SortedSet<string> into)
        {
            const int most = 256;
            Texture2D icon = Asset(of, "icon") as Texture2D;
            string path = icon != null ? AssetDatabase.GetAssetPath(icon) : "";
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            TextureImporterPlatformSettings settings = importer.GetDefaultPlatformTextureSettings();
            if (settings.textureCompression == TextureImporterCompression.Uncompressed ||
                (settings.maxTextureSize > most && (icon.width > most || icon.height > most))) into.Add(path);
        }

        /// <summary>These add to the parameter list in the build; none of them makes it shorter.</summary>
        private static readonly string[] OnlyAdd =
            { "nadena.dev.", "Anatawa12.", "jp.lilxyzw.", "KRT.", "Suzuryg." };

        private static void CheckSyncedBits(GameObject avatar, Component descriptor, List<Type> tools,
            List<string> errors, List<string> repairable, List<string> doubts)
        {
            int most;
            int? bits = SyncedBits(Asset(descriptor, "expressionParameters"), out most);
            bool own = bits > most;
            if (!own) bits = SyncedBitsInBuild(avatar);
            if (!(bits > most)) return;

            string what = (own ? "the avatar's expression parameters have "
                    : "with what Modular Avatar and the like add in the build, the avatar comes to ") +
                bits + " synced bits; VRChat allows " + most + ", and the SDK builds no avatar with more: take some out, " +
                "or switch off networkSynced for those that other players need not see";
            // VRCFury compresses the parameters of every avatar, also of those without a component of its own.
            bool fury = HandlerUtil.FindType("VF.Model.VRCFury") != null;
            bool stays = !fury && tools.TrueForAll(tool => Array.Exists(OnlyAdd, start => IsFrom(tool, start)));
            if (own && stays) errors.Add(what);
            else if (own && !fury) repairable.Add(what);
            else if (doubts != null)
                doubts.Add(what + (fury ? " (unless VRCFury, which this project has, compresses them in the build)" : ""));
        }

        /// <summary>What the avatar's own list costs, and the most that VRChat allows. Null without a list.</summary>
        internal static int? SyncedBits(object list, out int most)
        {
            most = 256;
            if (list == null || list.Equals(null)) return null;
            try
            {
                FieldInfo max = list.GetType().GetField("MAX_PARAMETER_COST", BindingFlags.Static | BindingFlags.Public);
                if (max != null) most = Convert.ToInt32(max.GetValue(null));
                MethodInfo cost = list.GetType().GetMethod("CalcTotalCost", Type.EmptyTypes);
                return cost != null ? Convert.ToInt32(cost.Invoke(list, null)) : (int?)null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// The same with what Modular Avatar and other NDMF tools will add, as NDMF counts it
        /// for its own windows. Null without NDMF.
        /// </summary>
        internal static int? SyncedBitsInBuild(GameObject avatar)
        {
            try
            {
                Type info = HandlerUtil.FindType("nadena.dev.ndmf.ParameterInfo");
                object forUi = info != null ? info.GetField("ForUI", BindingFlags.Static | BindingFlags.Public).GetValue(null) : null;
                if (forUi == null) return null;
                int sum = 0;
                foreach (object parameter in (IEnumerable)info.GetMethod("GetParametersForObject")
                    .Invoke(forUi, new object[] { avatar, null }))
                {
                    sum += (int)HandlerUtil.GetFieldOrProp(parameter, "BitUsage");
                }
                return sum;
            }
            catch (Exception) { return null; }
        }

        private static void CheckForMobile(GameObject avatar, BuildTarget target, List<string> repairable)
        {
            ICollection<string> shaders = ShadersNotForMobile(avatar);
            if (shaders.Count > 0)
                repairable.Add("for " + target + " the SDK builds only with the shaders in VRChat/Mobile; change the materials " +
                    "that use " + Some(shaders));
            List<GameObject> constrained = new List<GameObject>();
            foreach (IConstraint constraint in Uploaded<IConstraint>(avatar))
                constrained.Add(((Component)constraint).gameObject);
            if (constrained.Count > 0)
                repairable.Add("for " + target + " the SDK builds no avatar with Unity's constraints; use VRChat's own: " +
                    HandlerUtil.Paths(constrained));
        }

        /// <summary>Whitelist from the SDK when available, "VRChat/Mobile/" prefix rule otherwise.</summary>
        internal static ICollection<string> ShadersNotForMobile(GameObject avatar)
        {
            string[] allowed = null;
            try
            {
                Type validation = HandlerUtil.FindType("VRC.SDKBase.Validation.AvatarValidation");
                FieldInfo list = validation != null
                    ? validation.GetField("ShaderWhiteList", BindingFlags.Static | BindingFlags.Public) : null;
                allowed = list != null ? list.GetValue(null) as string[] : null;
            }
            catch (Exception) { }

            SortedSet<string> others = new SortedSet<string>(StringComparer.Ordinal);
            foreach (Renderer renderer in Uploaded<Renderer>(avatar))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null || material.shader == null) continue;
                    string name = material.shader.name;
                    bool ok = allowed != null
                        ? Array.IndexOf(allowed, name) >= 0
                        : name.StartsWith("VRChat/Mobile/", StringComparison.Ordinal);
                    if (!ok) others.Add(name);
                }
            }
            return others;
        }

        /// <summary>The avatar's components of a kind; the SDK takes objects with the tag EditorOnly out before it looks.</summary>
        private static List<T> Uploaded<T>(GameObject avatar)
        {
            List<T> found = new List<T>(avatar.GetComponentsInChildren<T>(true));
            found.RemoveAll(component => IsEditorOnly((component as Component).transform));
            return found;
        }

        private static bool IsEditorOnly(Transform at)
        {
            for (; at != null; at = at.parent)
            {
                if (at.CompareTag("EditorOnly")) return true;
            }
            return false;
        }

        private static bool IsFrom(Type type, string start) => type.FullName.StartsWith(start, StringComparison.Ordinal);

        private static bool Is(object of, string field, string value) =>
            Convert.ToString(HandlerUtil.GetFieldOrProp(of, field)) == value;

        private static UnityEngine.Object Asset(object of, string field) =>
            HandlerUtil.GetFieldOrProp(of, field) as UnityEngine.Object;

        private static IEnumerable Items(object of, string field) =>
            HandlerUtil.GetFieldOrProp(of, field) as IEnumerable ?? new object[0];

        private static string Some(ICollection<string> names)
        {
            const int max = 20;
            List<string> all = new List<string>(names);
            return string.Join(", ", all.GetRange(0, Math.Min(max, all.Count))) +
                (all.Count > max ? " and " + (all.Count - max) + " more" : "");
        }
    }
}
#endif
