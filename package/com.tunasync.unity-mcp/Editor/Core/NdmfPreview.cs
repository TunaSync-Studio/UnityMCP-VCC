// Brings NDMF's preview up to date before a picture is taken.
// NDMF draws in the editor what the build will make of an avatar: Modular Avatar's switches,
// simplified meshes and so on. It goes on with that only while something is drawn, one step
// per drawing: the first one after a change begins a new preview and still shows the old one,
// a later one puts the new one in its place. A picture taken right after a change showed the
// avatar as it was before, and after two changes even the second picture did.
// NDMF keeps these parts to itself, so they are read by name. The names are the same in every
// version that has a preview (1.5.0 to 1.15.4 were looked at).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor
{
    /// <summary>MAIN THREAD ONLY.</summary>
    internal static class NdmfPreview
    {
        /// <summary>In seconds. A big mesh that has to be simplified again takes some.</summary>
        private const double Patience = 30;

        /// <summary>Two are enough for one change, three when another preview was on its way.</summary>
        private const int MaxDrawings = 12;

        private const BindingFlags Any =
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static int? _objects; // what the scenes consisted of when the preview was last up to date

        /// <summary>
        /// Answers in words what a picture shows of the preview, or null when everything is
        /// drawn as it is in the scene.
        /// </summary>
        internal static async Task<string> BringUpToDate(CancellationToken token)
        {
            try
            {
                return await Work(token);
            }
            catch (Exception ex) when (!(ex is OperationCanceledException))
            {
                return "NDMF's preview could not be brought up to date (" + ex.GetBaseException().Message +
                       "): the picture can be one change behind";
            }
        }

        private static async Task<string> Work(CancellationToken token)
        {
            Type previews = HandlerUtil.FindType("nadena.dev.ndmf.preview.NDMFPreview");
            Type sessions = HandlerUtil.FindType("nadena.dev.ndmf.preview.PreviewSession");
            Type news = HandlerUtil.FindType("nadena.dev.ndmf.preview.ComputeContext");
            // NDMF draws none in play mode, and none while a prefab is open on its own.
            if (previews == null || sessions == null || EditorApplication.isPlayingOrWillChangePlaymode ||
                PrefabStageUtility.GetCurrentPrefabStage() != null) return null;
            if (Static(sessions, "Current") == null) return WhyNone(previews);

            Stopwatch clock = Stopwatch.StartNew();
            await NextTick(); // Unity tells NDMF about changes at the end of the tick they are made in
            Task noticed = Notice();
            while (noticed != null && !noticed.IsCompleted && clock.Elapsed.TotalSeconds < Patience) await NextTick();
            await NextTick();

            GameObject holder = new GameObject("UnityMCP_PreviewCamera") { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture small = RenderTexture.GetTemporary(16, 16);
            try
            {
                Camera eye = holder.AddComponent<Camera>();
                eye.enabled = false;
                eye.cullingMask = 0; // it draws nothing; NDMF works on its preview all the same
                eye.targetTexture = small;
                for (int drawings = 0; ; )
                {
                    token.ThrowIfCancellationRequested();
                    Call(news, null, "FlushInvalidates"); // passes on what was noticed
                    object preview = HandlerUtil.GetFieldOrProp(Static(sessions, "Current"), "_proxySession");
                    object now = HandlerUtil.GetFieldOrProp(preview, "_active");
                    object next = HandlerUtil.GetFieldOrProp(preview, "_next");
                    if (Is(now, "IsReady") && !Is(now, "IsInvalidated"))
                    {
                        _objects = Objects();
                        return Shown(now);
                    }
                    if (Is(next, "IsFailed"))
                    {
                        Task build = HandlerUtil.GetFieldOrProp(next, "_buildTask") as Task;
                        return "NDMF could not make its preview (" +
                               (build != null && build.Exception != null
                                   ? build.Exception.GetBaseException().Message : "see the console") +
                               "): the picture shows " + Instead(now);
                    }
                    if (clock.Elapsed.TotalSeconds > Patience)
                    {
                        return "NDMF was still working on its preview after " + (int)Patience +
                               " s: the picture shows " + Instead(now);
                    }
                    if (next == null || Is(next, "IsReady"))
                    {
                        if (drawings++ == MaxDrawings)
                        {
                            return now == null && next == null
                                ? null // nothing came of it: it does not see this kind of camera (render pipelines)
                                : "something in the scene changes all the time, so NDMF's preview is never " +
                                  "finished: the picture can be one change behind";
                        }
                        eye.Render();
                    }
                    await NextTick();
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
                RenderTexture.ReleaseTemporary(small);
            }
        }

        private static string Shown(object preview)
        {
            IDictionary drawn = HandlerUtil.GetFieldOrProp(preview, "OriginalToProxyRenderer") as IDictionary;
            if (drawn == null) return null;
            const int max = 8;
            List<string> names = new List<string>();
            foreach (DictionaryEntry pair in drawn)
            {
                if (IsOn(pair.Key as Renderer) || IsOn(pair.Value as Renderer)) names.Add(((Renderer)pair.Key).name);
            }
            if (names.Count == 0) return null;
            names.Sort(StringComparer.Ordinal);
            return "drawn as NDMF previews the build, not as in the scene: " +
                   string.Join(", ", names.Take(max).ToArray()) +
                   (names.Count > max ? " and " + (names.Count - max) + " more" : "");
        }

        private static bool IsOn(Renderer r) => r != null && r.enabled && r.gameObject.activeInHierarchy;

        private static string Instead(object preview) =>
            preview == null ? "everything as it is in the scene" : "the avatar as it was before the last change";

        /// <summary>
        /// The preview starts with a delayed call, which Unity makes only while its window is in
        /// front. After a script reload in the background there is none until somebody clicks on Unity.
        /// </summary>
        private static string WhyNone(Type previews)
        {
            Type tag = HandlerUtil.FindType("nadena.dev.ndmf.INDMFEditorOnly");
            if (tag == null || !((Static(previews, "EnablePreviewsUI") as bool?) ?? false)) return null; // switched off
            if (Static(previews, "_globalPreviewSession") != null) return null; // a tool switched it off for a while
            if (!Roots().Any(root => root.GetComponentInChildren(tag) != null)) return null;
            return "NDMF has not started its preview since the last script reload, because Unity was in the " +
                   "background: the picture shows everything as it is in the scene, without what Modular Avatar " +
                   "and the like do in a build. unity_health_check {wake:true} brings Unity to the front";
        }

        /// <summary>
        /// Unity does not tell NDMF what code changed without Undo. NDMF looks for changed values itself, but only
        /// while Unity's window is in front, and never for new, moved or destroyed objects.
        /// </summary>
        private static Task Notice()
        {
            object watcher = Static(HandlerUtil.FindType("nadena.dev.ndmf.cs.ObjectWatcher"), "Instance");
            object hierarchy = HandlerUtil.GetFieldOrProp(watcher, "Hierarchy");
            object values = HandlerUtil.GetFieldOrProp(watcher, "PropertyMonitor");
            if (_objects != Objects()) Call(hierarchy?.GetType(), hierarchy, "InvalidateAll");
            return Call(values?.GetType(), values, "CheckAllObjects") as Task;
        }

        /// <summary>Which objects and components there are, where they hang, and which are switched on.</summary>
        private static int Objects()
        {
            unchecked
            {
                int all = 17;
                foreach (GameObject root in Roots())
                {
                    foreach (Component part in root.GetComponentsInChildren<Component>(true))
                    {
                        if (part == null) continue; // a missing script
                        all = all * 31 + part.GetHashCode();
                        Transform at = part as Transform;
                        if (at == null) continue;
                        all = all * 31 + (at.parent != null ? at.parent.GetHashCode() : 0);
                        all = all * 31 + (at.gameObject.activeSelf ? 1 : 0);
                    }
                }
                return all;
            }
        }

        /// <summary>The same as NDMF looks at: no objects that are not saved with the scene.</summary>
        private static IEnumerable<GameObject> Roots() =>
            HandlerUtil.GetAllSceneRoots().Where(root => root.hideFlags == HideFlags.None);

        private static Task NextTick()
        {
            TaskCompletionSource<bool> ticked = new TaskCompletionSource<bool>();
            EditorApplication.CallbackFunction once = null;
            once = () =>
            {
                EditorApplication.update -= once;
                ticked.TrySetResult(true);
            };
            EditorApplication.update += once;
            return ticked.Task;
        }

        private static bool Is(object of, string what) => (HandlerUtil.GetFieldOrProp(of, what) as bool?) ?? false;

        private static object Static(Type type, string name)
        {
            if (type == null) return null;
            FieldInfo field = type.GetField(name, Any);
            if (field != null) return field.GetValue(null);
            PropertyInfo property = type.GetProperty(name, Any);
            return property != null ? property.GetValue(null, null) : null;
        }

        private static object Call(Type type, object on, string name)
        {
            MethodInfo method = type == null ? null : type.GetMethod(name, Any, null, Type.EmptyTypes, null);
            return method == null ? null : method.Invoke(on, null);
        }
    }
}
