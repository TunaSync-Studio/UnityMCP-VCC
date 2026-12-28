// What a snippet calls in the place of some of Unity's own methods: Redirect() puts it
// there before the snippet is compiled.
// - Saving the open scenes. Unity leaves out a scene that does not count as changed, and
//   it knows nothing yet of what the snippet has changed plainly (see SceneChanges). For
//   a scene without a file it opens a dialog, and everything waits behind that.
// - Object.DestroyImmediate. Ctrl+Z cannot bring back what it destroys; and when an older
//   step has moved something in or out of the same parent, Ctrl+Z can crash Unity.
// - GameObject.AddComponent. Ctrl+Z cannot take away what it adds; and when an older step has
//   added or destroyed another component, Ctrl+Z takes both away, and Ctrl+Y brings back one.
// - The methods of Undo, and what uses Undo inside: menu commands and PrefabUtility. Most of
//   them take down what is around an object. When Undo learns only later what the code had put
//   there plainly, Ctrl+Z loses objects or crashes Unity.
// Transform.SetParent and Transform.parent stay what they are, but SceneChanges hears of them.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TunaSync.UnityMCP.Editor
{
    /// <summary>MAIN THREAD ONLY. Public because snippets call it; other code uses Unity's own.</summary>
    public static class SnippetCalls
    {
        private static readonly Regex CallRx = new Regex(
            @"(?<![\w.])(?:(?:global\s*::\s*)?UnityE(?:ditor|ngine)\s*\.\s*)?(?:" +
            @"(?:SceneManagement\s*\.\s*)?EditorSceneManager\s*\.\s*(?<method>SaveOpenScenes|SaveScenes)" +
            @"|(?:Object|GameObject|Component)\s*\.\s*(?<method>DestroyImmediate)" +
            @"|EditorApplication\s*\.\s*(?<method>ExecuteMenuItem)" +
            @"|PrefabUtility\s*\.\s*(?<method>(?<instance>SaveAsPrefabAssetAndConnect|UnpackPrefabInstance|RevertPrefabInstance))(?=\s*\()" +
            @"|(?<=[,:]\s*(?:UnityEditor\s*\.\s*)?)InteractionMode\s*\.\s*(?<method>(?<action>UserAction|AutomatedAction))(?=\s*[,)])" +
            @"|Undo\s*\.\s*(?<method>AddComponent|ClearAll|ClearUndo|CollapseUndoOperations|DestroyObjectImmediate" +
            @"|FlushUndoRecordObjects|GetCurrentGroup|IncrementCurrentGroup|MoveGameObjectToScene|PerformRedo|PerformUndo" +
            @"|RecordObjects?|RegisterChildrenOrderUndo|RegisterCompleteObjectUndo|RegisterCreatedObjectUndo" +
            @"|RegisterFullObjectHierarchyUndo|RevertAllDownToGroup|RevertAllInCurrentGroup|SetCurrentGroupName|SetSiblingIndex" +
            @"|SetTransformParent)" +
            @")\b", RegexOptions.CultureInvariant);

        /// <summary>
        /// GameObject.AddComponent, which has a type and no argument, or one argument. What it is called
        /// on can be anything, so it cannot become a static method: it gets the name of an extension method.
        /// </summary>
        private static readonly Regex AddRx = new Regex(
            @"(?<=\.\s*)AddComponent(?=\s*(?:<[^;(){}]*?>\s*\(\s*\)|(?<open>\()))", RegexOptions.CultureInvariant);

        /// <summary>
        /// Where the code names a new parent. That goes through Moving(), whatever it is: a class of the
        /// project can have a parent as well.
        /// </summary>
        private static readonly Regex MoveRx = new Regex(
            @"(?<=\.\s*)(?:SetParent\s*\((?:\s*\w+\s*:(?!:))?|parent\s*=(?![=>]))", RegexOptions.CultureInvariant);

        /// <param name="careful">
        /// Leaves out what is not certain: a class of the project can have an AddComponent as well.
        /// </param>
        internal static string Redirect(string code, bool careful = false)
        {
            if (!careful) code = RedirectMoves(RedirectAdd(code));
            bool[] unused;
            string only = EvalWrap.CodeOnly(code, out unused);
            StringBuilder to = new StringBuilder(code.Length + 64);
            int done = 0, inside = 0;
            foreach (Match call in CallRx.Matches(only))
            {
                int count;
                if (call.Groups["action"].Success && call.Index < inside) continue; // the method itself sees to that
                if (call.Groups["instance"].Success)
                {
                    if (careful) continue;
                    inside = EndOfCall(only, only.IndexOf('(', call.Index), out count);
                }
                to.Append(code, done, call.Index - done);
                // Without global:: in front: in the {hole} of a $"string" its colon would begin a format.
                to.Append("TunaSync.UnityMCP.Editor.SnippetCalls.").Append(call.Groups["method"].Value);
                to.Append('\n', call.Value.Split('\n').Length - 1); // the lines in the compiler's messages stay right
                done = call.Index + call.Length;
            }
            return to.Append(code, done, code.Length - done).ToString();
        }

        private static string RedirectAdd(string code)
        {
            bool[] unused;
            string only = EvalWrap.CodeOnly(code, out unused);
            if (Regex.IsMatch(only, @"\bdynamic\b")) return code; // extension methods are not found on one
            StringBuilder to = new StringBuilder(code.Length + 64);
            int done = 0;
            foreach (Match call in AddRx.Matches(only))
            {
                int count = 1;
                if (call.Groups["open"].Success) EndOfCall(only, call.Groups["open"].Index, out count);
                if (count != 1) continue;
                to.Append(code, done, call.Index - done).Append(EvalWrap.AddWithUndo);
                done = call.Index + call.Length;
            }
            return to.Append(code, done, code.Length - done).ToString();
        }

        private static string RedirectMoves(string code)
        {
            bool[] unused;
            string only = EvalWrap.CodeOnly(code, out unused);
            // What is put in, and where. One can be in another: a.parent = b.parent = c
            List<KeyValuePair<int, string>> pieces = new List<KeyValuePair<int, string>>();
            foreach (Match move in MoveRx.Matches(only))
            {
                int start = move.Index + move.Length, end = EndOfExpression(only, start);
                if (string.IsNullOrWhiteSpace(only.Substring(start, end - start))) continue;
                pieces.Add(new KeyValuePair<int, string>(start, "TunaSync.UnityMCP.Editor.SnippetCalls.Moving("));
                pieces.Add(new KeyValuePair<int, string>(end, ")"));
            }
            StringBuilder to = new StringBuilder(code.Length + 64);
            int done = 0;
            foreach (KeyValuePair<int, string> piece in pieces.OrderBy(p => p.Key))
            {
                to.Append(code, done, piece.Key - done).Append(piece.Value);
                done = piece.Key;
            }
            return to.Append(code, done, code.Length - done).ToString();
        }

        /// <returns>Where the comma, the semicolon or the bracket is that ends it.</returns>
        private static int EndOfExpression(string only, int start)
        {
            int depth = 0;
            for (int i = start; i < only.Length; i++)
            {
                char c = only[i];
                if (c == '(' || c == '[' || c == '{') depth++;
                else if (c == ')' || c == ']' || c == '}') depth--;
                if (depth < 0 || depth == 0 && (c == ',' || c == ';')) return i;
            }
            return only.Length;
        }

        /// <param name="open">Where the ( is.</param>
        /// <param name="arguments">How many there are, at least when none has a comma in &lt;&gt;. A string alone is none.</param>
        private static int EndOfCall(string only, int open, out int arguments)
        {
            arguments = 0;
            int depth = 0;
            for (int i = open; i < only.Length; i++)
            {
                char c = only[i];
                if (c == '(' || c == '[' || c == '{') depth++;
                else if (c == ')' || c == ']' || c == '}') depth--;
                if (depth == 0) return i + 1;
                if (i > open && arguments == 0 && !char.IsWhiteSpace(c)) arguments = 1;
                if (depth == 1 && c == ',') arguments++;
            }
            return only.Length;
        }

        /// <param name="to">What something is about to be put below.</param>
        /// <returns>The same.</returns>
        public static T Moving<T>(T to)
        {
            SceneChanges.Moving();
            return to;
        }

        /// <summary>For null, which has no type.</summary>
        public static Transform Moving(Transform to)
        {
            return Moving<Transform>(to);
        }

        public static bool SaveOpenScenes()
        {
            Prepare(OpenScenes());
            return EditorSceneManager.SaveOpenScenes();
        }

        public static bool SaveScenes(Scene[] scenes)
        {
            Prepare(scenes ?? new Scene[0]);
            return EditorSceneManager.SaveScenes(scenes);
        }

        public static bool ExecuteMenuItem(string menuItemPath)
        {
            // In prefab mode, this one saves the prefab.
            if (menuItemPath == "File/Save") Prepare(PrefabStageUtility.GetCurrentPrefabStage() == null ? OpenScenes() : new Scene[0]);
            else SceneChanges.TellFirst();
            return EditorApplication.ExecuteMenuItem(menuItemPath);
        }

        /// <summary>The last argument of a method of PrefabUtility, which is called right after this.</summary>
        public static InteractionMode UserAction
        {
            get
            {
                SceneChanges.TellFirst();
                return InteractionMode.UserAction;
            }
        }

        /// <summary>The same; see SceneChanges.OnInstance as well.</summary>
        public static InteractionMode AutomatedAction
        {
            get
            {
                SceneChanges.TellFirst();
                return InteractionMode.AutomatedAction;
            }
        }

        // The methods of PrefabUtility that are used most. The parameters have the names that Unity gives them.

        public static GameObject SaveAsPrefabAssetAndConnect(GameObject instanceRoot, string assetPath, InteractionMode action)
        {
            return SceneChanges.OnInstance(instanceRoot, action,
                () => PrefabUtility.SaveAsPrefabAssetAndConnect(instanceRoot, assetPath, action));
        }

        public static GameObject SaveAsPrefabAssetAndConnect(GameObject instanceRoot, string assetPath, InteractionMode action,
            out bool success)
        {
            bool saved = false;
            GameObject prefab = SceneChanges.OnInstance(instanceRoot, action,
                () => PrefabUtility.SaveAsPrefabAssetAndConnect(instanceRoot, assetPath, action, out saved));
            success = saved;
            return prefab;
        }

        public static void UnpackPrefabInstance(GameObject instanceRoot, PrefabUnpackMode unpackMode, InteractionMode action)
        {
            SceneChanges.OnInstance(instanceRoot, action, () =>
            {
                PrefabUtility.UnpackPrefabInstance(instanceRoot, unpackMode, action);
                return true;
            });
        }

        public static void RevertPrefabInstance(GameObject instanceRoot, InteractionMode action)
        {
            SceneChanges.OnInstance(instanceRoot, action, () =>
            {
                PrefabUtility.RevertPrefabInstance(instanceRoot, action);
                return true;
            });
        }

        public static void DestroyImmediate(Object obj)
        {
            DestroyImmediate(obj, false);
        }

        public static void DestroyImmediate(Object obj, bool allowDestroyingAssets)
        {
            if (!SceneChanges.Destroy(obj)) Object.DestroyImmediate(obj, allowDestroyingAssets);
        }

        // The methods of Undo. The parameters have the names that Unity gives them.

        public static T AddComponent<T>(GameObject gameObject) where T : Component
        {
            return SceneChanges.Added(gameObject, () => Undo.AddComponent<T>(gameObject));
        }

        public static Component AddComponent(GameObject gameObject, Type type)
        {
            if (type == null) throw new ArgumentNullException("type"); // Unity would crash
            return SceneChanges.Added(gameObject, () => Undo.AddComponent(gameObject, type));
        }

        public static void ClearAll()
        {
            SceneChanges.TakeBackMore(Undo.ClearAll);
        }

        public static void ClearUndo(Object identifier)
        {
            SceneChanges.WithUndo(null, () => Undo.ClearUndo(identifier));
        }

        public static void CollapseUndoOperations(int groupIndex)
        {
            SceneChanges.NextGroup(() => Undo.CollapseUndoOperations(groupIndex));
        }

        public static void DestroyObjectImmediate(Object objectToUndo)
        {
            SceneChanges.DestroyWithUndo(objectToUndo);
        }

        public static void FlushUndoRecordObjects()
        {
            SceneChanges.WithUndo(null, Undo.FlushUndoRecordObjects);
        }

        public static int GetCurrentGroup()
        {
            return SceneChanges.Group();
        }

        public static void IncrementCurrentGroup()
        {
            SceneChanges.NextGroup(Undo.IncrementCurrentGroup);
        }

        public static void MoveGameObjectToScene(GameObject go, Scene scene, string name)
        {
            SceneChanges.WithUndo(name, () => Undo.MoveGameObjectToScene(go, scene, name));
        }

        public static void PerformRedo()
        {
            SceneChanges.TakeBack(Undo.PerformRedo);
        }

        public static void PerformUndo()
        {
            SceneChanges.TakeBack(Undo.PerformUndo, group =>
            {
                Undo.CollapseUndoOperations(group);
                Undo.PerformUndo();
            });
        }

        public static void RecordObject(Object objectToUndo, string name)
        {
            Undo.RecordObject(objectToUndo, name);
            SceneChanges.Recorded(name, objectToUndo);
        }

        public static void RecordObjects(Object[] objectsToUndo, string name)
        {
            Undo.RecordObjects(objectsToUndo, name);
            SceneChanges.Recorded(name, objectsToUndo);
        }

        public static void RegisterChildrenOrderUndo(Object objectToUndo, string name)
        {
            SceneChanges.WithUndo(name, () => Undo.RegisterChildrenOrderUndo(objectToUndo, name));
        }

        public static void RegisterCompleteObjectUndo(Object objectToUndo, string name)
        {
            SceneChanges.WithUndo(name, objectToUndo, () => Undo.RegisterCompleteObjectUndo(objectToUndo, name));
        }

        public static void RegisterCompleteObjectUndo(Object[] objectsToUndo, string name)
        {
            SceneChanges.WithUndo(name, () => Undo.RegisterCompleteObjectUndo(objectsToUndo, name));
        }

        public static void RegisterCreatedObjectUndo(Object objectToUndo, string name)
        {
            SceneChanges.Created(objectToUndo, name);
        }

        public static void RegisterFullObjectHierarchyUndo(Object objectToUndo)
        {
            RegisterFullObjectHierarchyUndo(objectToUndo, "Full Object Hierarchy");
        }

        public static void RegisterFullObjectHierarchyUndo(Object objectToUndo, string name)
        {
            SceneChanges.WithUndo(name, objectToUndo, () => Undo.RegisterFullObjectHierarchyUndo(objectToUndo, name), true);
        }

        public static void RevertAllDownToGroup(int group)
        {
            SceneChanges.TakeBackMore(() => Undo.RevertAllDownToGroup(group));
        }

        public static void RevertAllInCurrentGroup()
        {
            SceneChanges.TakeBackMore(Undo.RevertAllInCurrentGroup, Undo.RevertAllDownToGroup);
        }

        public static void SetCurrentGroupName(string name)
        {
            SceneChanges.Name(name);
            Undo.SetCurrentGroupName(name);
        }

        public static void SetSiblingIndex(Transform transform, int siblingIndex, string name)
        {
            SceneChanges.WithUndo(name, () => Undo.SetSiblingIndex(transform, siblingIndex, name));
        }

        public static void SetTransformParent(Transform transform, Transform newParent, string name)
        {
            SetTransformParent(transform, newParent, true, name);
        }

        public static void SetTransformParent(Transform transform, Transform newParent, bool worldPositionStays, string name)
        {
            SceneChanges.Move(transform, newParent, name, () => Undo.SetTransformParent(transform, newParent, worldPositionStays, name));
        }

        private static void Prepare(Scene[] scenes)
        {
            SceneChanges.TellAll();
            foreach (Scene scene in scenes)
            {
                // Unity asks for one even when nothing has changed in the scene.
                if (!scene.isLoaded || scene.path.Length > 0 || HandlerUtil.IsHidden(scene)) continue;
                throw new InvalidOperationException(
                    "nothing was saved: an open scene has no file yet, and Unity would open a dialog to ask for one. " +
                    "Save it with EditorSceneManager.SaveScene(scene, \"Assets/Name.unity\")");
            }
        }

        private static Scene[] OpenScenes()
        {
            List<Scene> scenes = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++) scenes.Add(SceneManager.GetSceneAt(i));
            return scenes.ToArray();
        }
    }
}

namespace UnityMcpSnippet
{
    using TunaSync.UnityMCP.Editor;

    /// <summary>
    /// See SnippetCalls.Redirect(). In the namespace that EvalWrap puts a snippet into, so that it finds
    /// them without a directive, and nobody else sees them.
    /// </summary>
    public static class SnippetExtensions
    {
        public static T AddComponentWithUndo<T>(this GameObject gameObject) where T : Component
        {
            return SceneChanges.IsTakenDown(gameObject) ? SnippetCalls.AddComponent<T>(gameObject) : gameObject.AddComponent<T>();
        }

        public static Component AddComponentWithUndo(this GameObject gameObject, Type componentType)
        {
            return componentType != null && SceneChanges.IsTakenDown(gameObject)
                ? SnippetCalls.AddComponent(gameObject, componentType)
                : gameObject.AddComponent(componentType);
        }
    }
}
