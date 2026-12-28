// Keeps what a snippet changes in the open scenes.
// Unity learns of a change when Undo is used for it, or when it is told (SetDirty,
// MarkSceneDirty). What code changes plainly is on the screen and nowhere else: the
// scene does not count as changed, SaveOpenScenes leaves it out, nobody is asked before
// Unity closes, and Ctrl+Z takes back whatever came before it. In the instance of a
// prefab - nearly every avatar - the new value of a script is lost even when the scene
// is saved; and a reference to another object of the scene even when the code has used
// Undo.RecordObject. So the open scenes are recorded with Undo before a snippet, and
// compared after it; and once more whenever the snippet calls one of the methods of Undo
// (see SnippetCalls), so that the steps are in the order of the code.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace TunaSync.UnityMCP.Editor
{
    /// <summary>
    /// MAIN THREAD ONLY. Watch() comes right before a snippet, Keep() after it. While one
    /// snippet waits for something, others can run: each has its own.
    /// </summary>
    internal sealed class SceneChanges
    {
        /// <summary>What Unity's Edit menu calls a step that the snippet has not named.</summary>
        private const string Unnamed = "AI edit";

        /// <summary>
        /// So many objects and components of a scene are recorded with Undo, which takes 40
        /// milliseconds; eight times as many would take four seconds (see SceneValues). Of a larger
        /// scene, the scripts are recorded, and then the rarest kinds, as long as they fit. Of the
        /// others, Unity counts the changes: they are kept as well, but they cannot be undone.
        /// </summary>
        internal static int MostObjects = 6000;

        /// <summary>
        /// For how long the scenes are compared and recorded again whenever the snippet calls a method
        /// of Undo. In code that calls hundreds of them, only new objects and new parents are looked
        /// for after that, which is quick: the values of components that change without Undo are kept
        /// then, but cannot be undone.
        /// </summary>
        internal static long MostMilliseconds = 1000;

        /// <summary>
        /// When it has taken so long to look for them, the snippet calls Unity's own methods, and has
        /// what it still changes kept like after an await.
        /// </summary>
        internal static long LastMilliseconds = 10000;

        /// <summary>
        /// For how long the scenes are looked at when a tool calls methods of Undo: some do so
        /// thousands of times. What is new after that is kept, but Undo is not told of it.
        /// </summary>
        internal static long ToolMilliseconds = 1000;

        private static readonly Regex TakesBackRx = new Regex(
            @"\bUndo\s*\.\s*Perform(Undo|Redo)\b", RegexOptions.CultureInvariant);

        // Of the lighting settings. Unity works it out by itself, some time after a scene is opened.
        private const string FromTheSky = "m_IndirectSpecularColor";
        private static readonly Regex FromTheSkyRx = new Regex(
            "\"" + FromTheSky + "\":\\{[^}]*\\}", RegexOptions.CultureInvariant);

        private static readonly List<SceneChanges> Live = new List<SceneChanges>();

        private static Object _mark;

        private sealed class Watched
        {
            public Scene Scene;
            public Objects Before;
            /// <summary>The objects, and for the active scene what the Lighting window sets: fog, sky, ambient light.</summary>
            public List<Object> All;
            /// <summary>Those that are recorded, see MostObjects.</summary>
            public HashSet<Type> Kinds;
            public int[] Counts;
            /// <summary>What was recorded, as text, from when Undo no longer compares it; null until then.</summary>
            public string[] Texts;

            public bool IsOpen
            {
                get { return Scene.IsValid() && Scene.isLoaded; }
            }

            public bool Records(Object o)
            {
                return o != null && Kinds.Contains(o.GetType());
            }
        }

        /// <summary>Every GameObject of a scene with its components, in the order of the hierarchy.</summary>
        private sealed class Objects
        {
            /// <summary>Null in the place of a component whose script is lost.</summary>
            public readonly List<Object> All = new List<Object>();
            public readonly List<Transform> Transforms = new List<Transform>();
            /// <summary>The position of each among the children of its parent.</summary>
            public readonly List<int> Indices = new List<int>();
            /// <summary>What is not saved with the scene: the helpers of an editor tool.</summary>
            public readonly List<Object> Others = new List<Object>();
            private readonly List<Transform> _parents = new List<Transform>();
            /// <summary>The instance of a prefab that each GameObject belongs to.</summary>
            private readonly List<int> _instances = new List<int>();
            // For each in All, and for each GameObject: whether an instance has it from the file of its prefab.
            private readonly List<bool> _fromFile = new List<bool>();
            private readonly List<bool> _inside = new List<bool>();

            /// <param name="known">
            /// What was there before, null when that is all. Some tools make a hidden root in every scene,
            /// some time after it has been opened: a new one is nothing that the snippet has done.
            /// </param>
            /// <param name="placesOnly">Only Transforms and Indices are needed.</param>
            public Objects(Scene scene, HashSet<Object> known, bool placesOnly = false)
            {
                List<Component> components = new List<Component>();
                Dictionary<Transform, int> counts = new Dictionary<Transform, int>();
                HashSet<Transform> others = new HashSet<Transform>();
                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    foreach (Transform t in roots[i].GetComponentsInChildren<Transform>(true))
                    {
                        GameObject go = t.gameObject;
                        Transform parent = t.parent;
                        int index = i;
                        if (parent != null)
                        {
                            counts.TryGetValue(parent, out index);
                            counts[parent] = index + 1;
                        }
                        HideFlags hide = go.hideFlags;
                        if ((hide & HideFlags.DontSaveInEditor) != 0 || (parent != null ? others.Contains(parent) :
                            (hide & HideFlags.HideInHierarchy) != 0 && known != null && !known.Contains(go)))
                        {
                            others.Add(t);
                            Others.Add(go);
                            Others.Add(t);
                            continue;
                        }
                        Transforms.Add(t);
                        Indices.Add(index);
                        if (placesOnly) continue;
                        Object instance = PrefabUtility.GetPrefabInstanceHandle(go);
                        bool inside = instance != null && IsFromFile(go) && PrefabUtility.GetOutermostPrefabInstanceRoot(go) != go;
                        _parents.Add(parent);
                        _instances.Add(instance != null ? instance.GetInstanceID() : 0);
                        _inside.Add(inside);
                        All.Add(go);
                        _fromFile.Add(inside);
                        go.GetComponents(components);
                        foreach (Component c in components)
                        {
                            All.Add(c != null ? c : null);
                            _fromFile.Add(c != null ? instance != null && IsFromFile(c) : inside);
                        }
                    }
                }
            }

            private static bool IsFromFile(Object o)
            {
                return PrefabUtility.GetCorrespondingObjectFromSource(o) != null;
            }

            /// <param name="ownOnly">Leaves out what the instances of prefabs have got from their files.</param>
            public bool SameAs(Objects other, bool ownOnly)
            {
                return Same(All, _fromFile, other.All, other._fromFile, ownOnly) &&
                    Same(_parents, _inside, other._parents, other._inside, ownOnly) &&
                    Same(_instances, _inside, other._instances, other._inside, ownOnly);
            }

            private static bool Same<T>(List<T> a, List<bool> leaveA, List<T> b, List<bool> leaveB, bool leave)
            {
                int i = 0, k = 0;
                while (true)
                {
                    while (leave && i < a.Count && leaveA[i]) i++;
                    while (leave && k < b.Count && leaveB[k]) k++;
                    if (i == a.Count || k == b.Count) return i == a.Count && k == b.Count;
                    if (!Equals(a[i++], b[k++])) return false;
                }
            }
        }

        private readonly List<Watched> _scenes = new List<Watched>();
        /// <summary>What Undo knows of: everything that was there, and what it has been told of since.</summary>
        private readonly HashSet<Object> _known = new HashSet<Object>();
        /// <summary>Of that, what the snippet has made.</summary>
        private readonly HashSet<Object> _made = new HashSet<Object>();
        /// <summary>
        /// What the last call has made known to Undo. For Ctrl+Y, Undo takes down what it is like, with
        /// everything in it, only at the next of its calls. So until then, all can be done to it plainly.
        /// </summary>
        private GameObject _open;
        /// <summary>That, and what was in it. Something older can be put into it.</summary>
        private readonly HashSet<GameObject> _allOpen = new HashSet<GameObject>();
        /// <summary>What the method that is being called is about to make known.</summary>
        private GameObject _new;
        /// <summary>
        /// Whether nothing has been put in or out of what the last call has worked on. That is what some
        /// methods take down at the next call as well. Null: who knows.
        /// </summary>
        private Predicate<SceneChanges> _last;
        /// <summary>Everything that has been recorded here once.</summary>
        private readonly HashSet<Object> _seen = new HashSet<Object>();
        private readonly SceneMoves _moves = new SceneMoves();
        private readonly SceneValues _values;
        /// <summary>
        /// Everything above an object that had moved when a tool called one of Undo's methods. That can
        /// have been Undo.SetTransformParent.
        /// </summary>
        private readonly HashSet<GameObject> _filled = new HashSet<GameObject>();
        /// <summary>A tool has called one of them when ToolMilliseconds were over, and nobody has looked for that.</summary>
        private bool _unwatched;
        /// <summary>A tool has called one of them: what is gone can be in its step.</summary>
        private bool _byTool;
        /// <summary>Those that had got another parent when Unity began to compare.</summary>
        private readonly HashSet<Object> _moved = new HashSet<Object>();
        /// <summary>What Unity has found changed, no matter who had recorded it.</summary>
        private readonly HashSet<Object> _found = new HashSet<Object>();
        /// <summary>Of what was recorded here, that which now refers to something else.</summary>
        private readonly HashSet<Object> _referring = new HashSet<Object>();
        /// <summary>What the code has recorded itself.</summary>
        private readonly HashSet<Object> _own = new HashSet<Object>();
        private readonly Stopwatch _spent = new Stopwatch();
        private readonly Stopwatch _spentOnTools = new Stopwatch();
        /// <summary>
        /// The code takes back the last step somewhere. When it has changed something before that, it can
        /// be a test of what Ctrl+Z does after a tool, and the step must be what it is without us. So Undo
        /// hears nothing from here until then; what the code changes is kept all the same.
        /// </summary>
        private bool _takesBack;
        /// <summary>It has done that after a change: the steps stay as Unity has left them.</summary>
        private bool _tookBack;
        /// <summary>Something has changed without Undo: since the last call of its methods, or since Begin().</summary>
        private bool _changed;
        /// <summary>The name that the code has given to its step.</summary>
        private string _name;
        /// <summary>Nothing is recorded any more: MostMilliseconds are over.</summary>
        private bool _late;
        private bool _waits;
        private int _step;
        /// <summary>The same for the code: where it has begun a group itself, or has taken something back.</summary>
        private int _group;
        private bool _settling;
        private bool _recorded;
        /// <summary>ExpectTools() has been called, and none has come yet.</summary>
        private bool _expects;
        private bool _ours;
        private bool _prefabsUpdated;

        private SceneChanges(string code)
        {
            bool[] unused;
            _takesBack = TakesBackRx.IsMatch(EvalWrap.CodeOnly(code, out unused));
            _values = new SceneValues(_moves);
        }

        /// <returns>Null in play mode: Unity puts everything back when that ends.</returns>
        internal static SceneChanges Watch(string code)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return null;
            if (Live.Count > 0)
            {
                TellAll(); // what a waiting one has changed is no part of the new step
                Undo.IncrementCurrentGroup();
            }
            SceneChanges watch = new SceneChanges(code);
            Guarded(watch.Begin);
            return watch;
        }

        /// <summary>
        /// The snippet waits for something. What it has changed up to now is its step of Undo. What
        /// comes later is kept as well; but meanwhile somebody may be working in Unity, and that
        /// must not be taken back together with it.
        /// </summary>
        internal void Wait()
        {
            if (!Live.Contains(this) || _waits) return;
            Tell();
            Guarded(CloseStep);
            _waits = true;
            _takesBack = _tookBack = false; // its step is closed: it is like any other that waits
            ObjectChangeEvents.changesPublished += OnPublished;
        }

        /// <summary>The snippet has ended.</summary>
        internal void Keep()
        {
            if (!Live.Contains(this)) return;
            bool editing = !EditorApplication.isPlaying;
            if (editing) SettleAll();
            End();
            if (editing && !_waits) Guarded(CloseStep);
            if (Live.Count == 0) return;
            foreach (SceneChanges waiting in Live.ToArray()) waiting.LookAgain(); // these changes are not its own
            Undo.IncrementCurrentGroup(); // and what it does later is no part of this step
        }

        private void End()
        {
            Live.Remove(this);
            ObjectChangeEvents.changesPublished -= OnPublished;
            Undo.undoRedoPerformed -= OnTakenBack;
            Undo.willFlushUndoRecord -= OnFlush;
            Undo.postprocessModifications -= WithoutForeign;
            PrefabUtility.prefabInstanceUpdated -= OnPrefabUpdated;
            PrefabStage.prefabStageOpened -= OnStageOpened;
            EditorSceneManager.sceneOpened -= OnOpened;
            EditorSceneManager.newSceneCreated -= OnCreated;
            EditorSceneManager.activeSceneChangedInEditMode -= OnActivated;
            EditorSceneManager.sceneSaving -= OnSaving;
            EditorSceneManager.sceneSaved -= OnSaved;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            AssemblyReloadEvents.beforeAssemblyReload -= SettleAll;
        }

        /// <summary>The open scenes are about to be saved: Unity has to know by then what the snippets have changed.</summary>
        internal static void TellAll()
        {
            foreach (SceneChanges live in Live.ToArray()) live.Tell();
        }

        /// <summary>What comes next can use Undo.</summary>
        internal static void TellFirst()
        {
            WithUndo(null, () => { });
        }

        /// <summary>
        /// Calls one of the methods of Undo for the snippet. Undo knows by then of everything that the
        /// code has changed before.
        /// </summary>
        internal static void WithUndo(string name, Action method)
        {
            WithUndo(name, method, null);
        }

        /// <summary>The same for a method that works on one object.</summary>
        internal static void WithUndo(string name, Object of, Action method, bool withAllInIt = false)
        {
            Object whole = of is Component ? (Object)GameObjectOf(of) ?? of : of; // the component can be gone by the next call
            WithUndo(name, method, live => live.IsUntouched(whole, withAllInIt && whole == of));
        }

        /// <param name="untouched">Whether nothing has been put in or out of what the method works on. Null: who knows.</param>
        private static void WithUndo(string name, Action method, Predicate<SceneChanges> untouched)
        {
            SceneChanges live = Calling;
            if (live == null) method();
            else if (live._takesBack) live.Settling(method);
            else live.Around(name, method, untouched);
        }

        /// <summary>For Undo.AddComponent.</summary>
        internal static T Added<T>(GameObject to, Func<T> method) where T : Component
        {
            SceneChanges live = Running;
            T added = null;
            WithUndo(null, to, () =>
            {
                added = method();
                if (live == null || added == null) return;
                // Some need others, which come with them.
                foreach (Component c in to.GetComponents<Component>())
                {
                    if (c != null && !live._known.Contains(c)) live.Knows(c, true);
                }
            });
            return added;
        }

        /// <summary>
        /// For GameObject.AddComponent: whether that has to be Undo.AddComponent. A component of an object
        /// that Undo does not know yet, or has not taken down yet, comes and goes with the object.
        /// </summary>
        internal static bool IsTakenDown(GameObject go)
        {
            SceneChanges live = Running;
            return live != null && go != null && live._known.Contains(go) && !live._allOpen.Contains(go) &&
                (go.hideFlags & HideFlags.DontSaveInEditor) == 0 && live.Watches(go);
        }

        /// <summary>
        /// For Undo.RegisterCreatedObjectUndo. An object of which Undo has been told twice can be lost
        /// with Ctrl+Y.
        /// </summary>
        internal static void Created(Object o, string name)
        {
            SceneChanges running = Running;
            GameObject go = o as GameObject;
            if (running != null) running._new = go;
            WithUndo(name, () =>
            {
                if (running != null)
                {
                    running._new = null;
                    if (running._made.Contains(o)) return;
                }
                Undo.RegisterCreatedObjectUndo(o, name);
                if (running == null) return;
                if (go != null && running.Watches(go)) running.Open(go);
                running.Knows(o, true);
            }, live => go != null && live.Watches(go) ? live._open == go || live._moves.IsNew(go) : live.IsUntouched(o));
        }

        /// <summary>
        /// The code is about to put something below another parent without Undo. When a tool then calls a
        /// method of Undo, Undo has to be told of that first, see TellOfMoves.
        /// </summary>
        internal static void Moving()
        {
            SceneChanges live = Running;
            if (live != null && !live._recorded && !live._expects) Guarded(live.ExpectTools);
        }

        /// <summary>For Undo.SetTransformParent.</summary>
        internal static void Move(Transform t, Transform to, string name, Action method)
        {
            SceneChanges running = Running;
            WithUndo(name, () =>
            {
                method();
                HaveMoved(new[] { t });
                // The numbers that the code gives it now are a change of their own, see SceneMoves.MakeAgain.
                if (running != null) Undo.IncrementCurrentGroup();
            }, live => t != null && live.IsUntouched(t) && live.IsUntouched(t.parent) && live.IsUntouched(to));
            if (running != null) Undo.RecordObject(t, running.StepName);
        }

        /// <summary>Undo has moved them, or has been told: that is nothing that one who waits has done.</summary>
        private static void HaveMoved(IEnumerable<Transform> moved)
        {
            foreach (SceneChanges live in Live) live._moves.Remember(moved.Where(live.Watches));
        }

        /// <summary>
        /// For the methods of PrefabUtility that make an instance, or change one. When they act for a
        /// program and not for the user, there is no step for Ctrl+Z, and the scene does not count as
        /// changed.
        /// </summary>
        internal static T OnInstance<T>(GameObject go, InteractionMode action, Func<T> method)
        {
            SceneChanges live = Running;
            T result = default(T);
            WithUndo(null, () =>
            {
                if (live != null && action == InteractionMode.AutomatedAction && live.Watches(go))
                {
                    GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
                    Undo.RegisterFullObjectHierarchyUndo(root != null ? root : go, live.StepName);
                }
                result = method();
            });
            return result;
        }

        /// <summary>
        /// For Undo.GetCurrentGroup. The code can be about to take back everything from there on: what it
        /// has changed before without Undo is no part of that.
        /// </summary>
        internal static int Group()
        {
            SceneChanges live = Running;
            if (live == null) return Undo.GetCurrentGroup();
            WithUndo(null, () =>
            {
                if (live._changed) live._group = Undo.GetCurrentGroup(); // nothing is in this one yet, see Around()
                live._last = Any;
            });
            return live._group;
        }

        /// <summary>For Undo.IncrementCurrentGroup and Undo.CollapseUndoOperations.</summary>
        internal static void NextGroup(Action method)
        {
            SceneChanges live = Running;
            WithUndo(null, () =>
            {
                method();
                if (live == null) return;
                live._group = Undo.GetCurrentGroup();
                live._last = Any;
            });
        }

        /// <summary>For Undo.PerformUndo and Undo.PerformRedo.</summary>
        /// <param name="ofGroup">See TakeBackMore. Not when it is the step before that they mean.</param>
        internal static void TakeBack(Action method, Action<int> ofGroup = null)
        {
            SceneChanges live = Calling;
            bool isFirst = live != null && live._takesBack && !live.HasChanged();
            if (isFirst) live._takesBack = live._tookBack = false; // from here on, it is a snippet like any other
            TakeBackMore(method, isFirst ? null : ofGroup);
        }

        /// <summary>For the methods of Undo that take something back, or forget all steps.</summary>
        /// <param name="ofGroup">
        /// In the place of the method when it means what the code has just done: that can be in more than
        /// one group by now. Gets the first of them.
        /// </param>
        internal static void TakeBackMore(Action method, Action<int> ofGroup = null)
        {
            SceneChanges live = Calling;
            if (live == null || live._takesBack)
            {
                if (live != null) live._tookBack = true;
                method();
                return;
            }
            live.SettleAll();
            try
            {
                live.Settling(() =>
                {
                    if (ofGroup != null) ofGroup(live._group);
                    else method();
                });
            }
            finally { Guarded(live.Restart); }
        }

        /// <summary>For tests: nobody looks at what the snippet does from now on.</summary>
        internal static void Stop()
        {
            Undo.FlushUndoRecordObjects();
            foreach (SceneChanges live in Live.ToArray()) live.End();
        }

        /// <summary>For Undo.RecordObject.</summary>
        internal static void Recorded(string name, params Object[] objects)
        {
            SceneChanges live = Running;
            if (live == null || objects == null) return;
            live.NameStep(name);
            live._own.UnionWith(objects);
        }

        /// <summary>For Object.DestroyImmediate: destroys an object of the scene so that Ctrl+Z brings it back.</summary>
        /// <returns>
        /// False when that is not for Undo, and nothing has happened: Unity refuses to destroy it, it is
        /// no part of the scene, or the snippet has just made it.
        /// </returns>
        internal static bool Destroy(Object o)
        {
            if (o == null || o is Transform || !(o is GameObject || o is Component)) return false;
            if ((o.hideFlags & HideFlags.DontSaveInEditor) != 0) return false;
            GameObject go = o as GameObject;
            SceneChanges live = Running;
            if (live == null && go != null && Live.Exists(l => l._waits && l.Watches(go))) SceneMoves.Forget(go);
            if (live == null || !live.Watches(o)) return false;
            if (!live._known.Contains(o) && !live.HasKnownBelow(go)) return false;
            DestroyWithUndo(o);
            return true;
        }

        /// <summary>For Undo.DestroyObjectImmediate.</summary>
        internal static void DestroyWithUndo(Object o)
        {
            GameObject go = o as GameObject;
            Transform[] inIt = go != null ? go.GetComponentsInChildren<Transform>(true) : new Transform[0];
            GameObject[] all = Array.ConvertAll(inIt, t => t.gameObject);
            WithUndo(null, o, () =>
            {
                Undo.DestroyObjectImmediate(o);
                GameObject[] gone = Array.FindAll(all, each => each == null);
                foreach (SceneChanges live in Live) Array.ForEach(gone, live._moves.Drop);
            }, true);
        }

        /// <summary>For Undo.SetCurrentGroupName.</summary>
        internal static void Name(string name)
        {
            SceneChanges live = Running;
            if (live != null) live._name = name;
        }

        /// <summary>The one whose code can be calling now.</summary>
        private static SceneChanges Calling
        {
            get { return Live.Find(l => !l._waits); }
        }

        /// <summary>The same; null when that takes back something itself.</summary>
        private static SceneChanges Running
        {
            get { return Live.Find(l => !l._waits && !l._takesBack); }
        }

        private bool Watches(Object o)
        {
            GameObject go = GameObjectOf(o);
            return go != null && _scenes.Exists(w => w.Scene == go.scene);
        }

        private static GameObject GameObjectOf(Object o)
        {
            return o is Component && o != null ? ((Component)o).gameObject : o as GameObject;
        }

        private static bool Any(SceneChanges live) => true;

        /// <summary>
        /// Whether nothing has been put in or out of the object without Undo. With everything in it, for
        /// a method that destroys or records that, and the parent. False in the instance of a prefab:
        /// Undo takes down all of that, and then it is quicker to look at the whole scene.
        /// </summary>
        private bool IsUntouched(Object o, bool withAllInIt = false)
        {
            if (!Watches(o)) return true; // no part of the scene
            GameObject go = GameObjectOf(o);
            if (SceneMoves.IsInInstance(go.transform)) return false;
            if (!withAllInIt || o is Component) return _moves.IsUntouched(go);
            Transform parent = go.transform.parent;
            return (parent == null || _moves.IsUntouched(parent.gameObject)) &&
                Array.TrueForAll(go.GetComponentsInChildren<Transform>(true), t => _moves.IsUntouched(t.gameObject));
        }

        /// <summary>The first name counts, unless the code names the whole step.</summary>
        private void NameStep(string name)
        {
            if (string.IsNullOrEmpty(_name)) _name = name;
        }

        private void Around(string name, Action method, Predicate<SceneChanges> untouched)
        {
            _spent.Start();
            NameStep(name);
            _changed = false;
            bool all = !_late;
            bool nothing = !all && _last != null && _last(this) && untouched != null && untouched(this) && IsOpenOneWhole();
            bool places = all || !nothing && (_moves.Moved().Any() || NewObjects().Count > 0);
            if (all) SettleAll();
            else if (places) Settling(SettlePlaces);
            Settling(() =>
            {
                Guarded(TakeDown);
                // Of an object that is in two steps of one group, Ctrl+Y can bring back the wrong one, and lose what
                // has been put in or out of it between them.
                Undo.IncrementCurrentGroup();
            });
            _last = untouched;
            _spent.Stop();
            try { Settling(method); }
            finally
            {
                _spent.Start();
                if (_spent.ElapsedMilliseconds >= MostMilliseconds) _late = true;
                if (!nothing) Guarded(() => _moves.DropGone());
                if (all) LookAgain();
                else if (!nothing) Guarded(() => _moves.Remember(_moves.Moved()));
                if (places) Guarded(RecordOwn);
                if (_late) Guarded(ExpectTools);
                _spent.Stop();
            }
            if (_spent.ElapsedMilliseconds < LastMilliseconds) return;
            Debug.LogWarning("[UnityMCP] The code calls so many methods of Undo in a large scene that it would take too long to " +
                "look for its other changes each time. What it changes from now on is kept, but Ctrl+Z may not take it back.");
            Wait();
        }

        /// <summary>Whether nothing older has been put in or out of what the last call has made known, nor into its parent.</summary>
        private bool IsOpenOneWhole()
        {
            if (_open == null) return true;
            Transform parent = _open.transform.parent;
            // When something has been done to that instance before, Ctrl+Y would leave the new object outside.
            return !_moves.HasChangedInstance(_open) && _moves.HasOnlyNew(_open) && Watches(_open) &&
                (parent == null || _known.Contains(parent.gameObject) && _moves.IsUntouched(parent.gameObject, _open));
        }

        /// <summary>Then Undo takes it down where it is now: it does not have to go back first.</summary>
        private void AcceptPlace()
        {
            if (_open != null && IsOpenOneWhole()) Knows(_open, true);
        }

        /// <param name="go">Undo has just been told of it.</param>
        private void Open(GameObject go)
        {
            _open = go;
            _allOpen.UnionWith(go.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject).Where(o => !_known.Contains(o)));
        }

        private void Close()
        {
            _open = null;
            _allOpen.Clear();
        }

        /// <summary>From here on, the place and the components of what the last call has made known are for Undo as well.</summary>
        private void TakeDown()
        {
            GameObject open = _open;
            Close();
            if (open == null) return;
            Knows(open, true);
            Undo.IncrementCurrentGroup();
        }

        /// <summary>
        /// The code can be about to change it only now. Undo has compared it by then, and an asset
        /// would not count as changed.
        /// </summary>
        private void RecordOwn()
        {
            Object[] own = _own.Where(o => o != null).ToArray();
            if (own.Length > 0) Undo.RecordObjects(own, StepName);
        }

        /// <summary>What goes wrong here must not take the place of the snippet's result.</summary>
        private static void Guarded(Action step)
        {
            try { step(); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        /// <summary>What Unity compares meanwhile is part of it.</summary>
        private void Settling(Action step)
        {
            bool was = _settling;
            _settling = true;
            try { step(); }
            finally { _settling = was; }
        }

        private void Begin()
        {
            Live.Add(this);
            _step = _group = Undo.GetCurrentGroup();
            Undo.undoRedoPerformed += OnTakenBack;
            Undo.willFlushUndoRecord += OnFlush;
            Undo.postprocessModifications += WithoutForeign;
            PrefabUtility.prefabInstanceUpdated += OnPrefabUpdated;
            PrefabStage.prefabStageOpened += OnStageOpened;
            EditorSceneManager.sceneOpened += OnOpened;
            EditorSceneManager.newSceneCreated += OnCreated;
            EditorSceneManager.activeSceneChangedInEditMode += OnActivated;
            EditorSceneManager.sceneSaving += OnSaving;
            EditorSceneManager.sceneSaved += OnSaved;
            EditorApplication.playModeStateChanged += OnPlayMode;
            AssemblyReloadEvents.beforeAssemblyReload += SettleAll; // ends a snippet that waits
            AddOpenScenes();
        }

        private void AddOpenScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++) Add(SceneManager.GetSceneAt(i));
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null) Add(stage.scene);
        }

        /// <summary>Steps have been taken back, or brought back: Undo knows of everything that is there now.</summary>
        private void Restart()
        {
            foreach (HashSet<Object> all in new[] { _known, _made, _seen, _moved, _found, _referring, _own }) all.Clear();
            _filled.Clear();
            _moves.Clear();
            _values.Clear();
            _scenes.Clear();
            _unwatched = _byTool = false;
            Close();
            _last = null;
            _group = Undo.GetCurrentGroup();
            AddOpenScenes();
        }

        private void OnTakenBack()
        {
            if (_settling) return;
            // A tool or a menu command has done it, or somebody while this snippet waits.
            if (_takesBack) _tookBack = true;
            else Guarded(Restart);
        }

        /// <summary>Somebody has moved or destroyed something with Undo while this snippet waits.</summary>
        private void OnPublished(ref ObjectChangeEventStream changes)
        {
            for (int i = 0; i < changes.length; i++)
            {
                if (changes.GetEventType(i) == ObjectChangeKind.DestroyGameObjectHierarchy) _moves.DropGone();
                if (changes.GetEventType(i) != ObjectChangeKind.ChangeGameObjectParent) continue;
                ChangeGameObjectParentEventArgs change;
                changes.GetChangeGameObjectParentEvent(i, out change);
                GameObject go = EditorUtility.InstanceIDToObject(change.instanceId) as GameObject;
                if (go != null && Watches(go)) _moves.Remember(new[] { go.transform });
            }
        }

        /// <summary>One call is one step, however many groups its code has made.</summary>
        private void CloseStep()
        {
            // After a take-back, a new step would be the end of what Ctrl+Y can bring back.
            if (_takesBack && _changed && !_tookBack) Undo.RegisterCompleteObjectUndo(Mark, StepName);
            Undo.CollapseUndoOperations(_step);
        }

        /// <summary>
        /// For everything that is recorded here. Unity takes the name of the step from what is in it:
        /// SetCurrentGroupName would make a step also of nothing.
        /// </summary>
        private string StepName
        {
            get { return string.IsNullOrEmpty(_name) ? Unnamed : _name; }
        }

        private void Tell()
        {
            SceneChanges calling = Calling;
            if (_waits && calling != null)
            {
                // Undo has been told of all of its own when that one began. What has moved or is gone now is that one's.
                calling.Settling(calling.SettlePlaces);
                Guarded(() => _moves.DropGone());
                Guarded(() => _moves.Remember(_moves.Moved()));
            }
            SettleAll();
            LookAgain();
            Guarded(RecordOwn);
        }

        private void LookAgain()
        {
            _prefabsUpdated = false;
            foreach (Watched watched in _scenes) Guarded(() => Look(watched, _known));
        }

        private void OnOpened(Scene scene, OpenSceneMode mode) => Add(scene);

        private void OnCreated(Scene scene, NewSceneSetup setup, NewSceneMode mode) => Add(scene);

        private void OnStageOpened(PrefabStage stage) => Add(stage.scene);

        /// <summary>The other scene has lighting settings of its own.</summary>
        private void OnActivated(Scene was, Scene now) => Tell();

        private void OnPrefabUpdated(GameObject instance) => _prefabsUpdated = true;

        private void OnSaving(Scene scene, string path) => Tell();

        private void OnSaved(Scene scene)
        {
            Watched watched = _scenes.Find(w => w.Scene == scene);
            if (watched == null) return;
            // Within one step, Unity does not count a value that changes for the second time.
            if (!_takesBack) Settling(Undo.IncrementCurrentGroup);
            Look(watched, _known);
            // What was recorded of the others has been compared as well by now.
            foreach (Watched other in _scenes)
            {
                if (other != watched && other.IsOpen) Record(other);
            }
            Guarded(RecordOwn);
        }

        private void OnPlayMode(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.ExitingEditMode) return;
            SettleAll();
            _scenes.Clear(); // when play mode ends, Unity makes all objects anew
        }

        /// <summary>
        /// Unity compares what is recorded, and then forgets it. Most methods of Undo begin with
        /// that, and so does the end of a frame. Unless that is a part of what is done here, what
        /// changes from now on has to be found in the texts.
        /// </summary>
        private void OnFlush()
        {
            _expects = false;
            // Undo.SetTransformParent only raises the event, after the move, and compares nothing.
            // A new place would be compared later, with the one below the old parent.
            if (_recorded && !_settling) Settling(Undo.FlushUndoRecordObjects); // comes back here
            _ours = _recorded;
            _recorded = false;
            _moved.Clear();
            if (_ours) _moved.UnionWith(_moves.Moved());
            if (_settling) return;
            _byTool = true;
            AcceptPlace(); // the tool can be about to call a method that takes it down as it is
            Close();
            foreach (Watched watched in _scenes)
            {
                if (watched.Texts == null && watched.IsOpen) watched.Texts = TextsOf(watched);
            }
            _unwatched = _spentOnTools.ElapsedMilliseconds >= ToolMilliseconds;
            if (_unwatched) return;
            _spentOnTools.Start();
            List<Transform> moved = _moves.Moved().ToList();
            foreach (Transform t in moved)
            {
                for (Transform above = t.parent; above != null && _filled.Add(above.gameObject); above = above.parent) { }
            }
            // Told of it once more, Undo can lose it when the tool has done something else after that.
            if (moved.Count == 1 && IsMoving()) HaveMoved(moved);
            else if (moved.Count > 0 && !_takesBack && !_waits) Settling(() => Guarded(() => TellOfMoves(moved)));
            _spentOnTools.Stop();
        }

        /// <summary>
        /// The tool is calling a method that takes down what is around an object. If Undo heard only
        /// after that of what the snippet has moved before, Ctrl+Z would lose it.
        /// </summary>
        private void TellOfMoves(List<Transform> moved)
        {
            // Of a new parent, the tool can be about to tell Undo itself: see TellOfNew.
            List<SceneMoves.Move> moves = _moves.Since(true, moved).FindAll(m => m.CanGoBack &&
                (ReferenceEquals(m.Now.Parent, null) || _known.Contains(m.Now.Parent)));
            if (moves.Count == 0) return;
            _changed = true;
            _moves.PutBack(moves);
            SceneMoves.MakeAgain(moves, StepName);
            HaveMoved(moves.ConvertAll(m => m.Object));
        }

        /// <summary>
        /// Whether what raises the event is Undo.SetTransformParent, or a menu command of Unity's own.
        /// Those do it right after the move.
        /// </summary>
        private static bool IsMoving()
        {
            StackFrame[] frames = new StackTrace(false).GetFrames() ?? new StackFrame[0];
            int raised = Array.FindIndex(frames, f => f.GetMethod() != null && f.GetMethod().DeclaringType == typeof(Undo));
            MethodBase by = raised >= 0 && raised + 1 < frames.Length ? frames[raised + 1].GetMethod() : null;
            return by != null && (by.DeclaringType == typeof(Undo) && by.Name.StartsWith("SetTransformParent", StringComparison.Ordinal) ||
                by.DeclaringType == typeof(EditorApplication) && by.Name.StartsWith("ExecuteMenuItemInternal", StringComparison.Ordinal));
        }

        private void Add(Scene scene)
        {
            if (!scene.isLoaded || HandlerUtil.IsHidden(scene)) return;
            Watched watched = new Watched { Scene = scene };
            Look(watched, null);
            _known.UnionWith(watched.Before.All);
            _known.UnionWith(watched.Before.Others);
            _scenes.RemoveAll(w => w.Scene == scene);
            _scenes.Add(watched);
        }

        /// <summary>Takes down what the scene is like now.</summary>
        private void Look(Watched watched, HashSet<Object> known)
        {
            if (!watched.IsOpen) return;
            Objects now = new Objects(watched.Scene, known);
            watched.Before = now;
            _seen.UnionWith(now.All);
            for (int i = 0; i < now.Transforms.Count; i++)
            {
                _moves.Remember(now.Transforms[i], now.Indices[i]);
                _values.Remember(now.Transforms[i].gameObject);
            }
            watched.All = new List<Object>(now.All);
            watched.All.AddRange(WithoutFile(now.All));
            if (watched.Scene == SceneManager.GetActiveScene()) AddLighting(watched.All);
            watched.Kinds = KindsToRecord(watched.All);
            watched.Counts = watched.All.ConvertAll(CountOf).ToArray();
            watched.Texts = _takesBack || _late ? TextsOf(watched) : null;
            Record(watched);
        }

        private static HashSet<Type> KindsToRecord(List<Object> all)
        {
            HashSet<Type> kinds = new HashSet<Type>();
            int left = MostObjects;
            // To record a mesh is to copy all of it.
            foreach (IGrouping<Type, Object> kind in all.Where(o => o != null && !(o is Mesh)).GroupBy(o => o.GetType())
                .OrderBy(k => Rank(k.Key)).ThenBy(k => k.Count()))
            {
                left -= kind.Count();
                if (left >= 0 || Rank(kind.Key) == 0) kinds.Add(kind.Key);
            }
            return kinds;
        }

        /// <summary>0 for the scripts, whose changes Unity does not count, and the lighting; 2 for what SceneValues knows.</summary>
        private static int Rank(Type kind)
        {
            if (kind == typeof(Material)) return 1;
            if (kind == typeof(GameObject) || typeof(Transform).IsAssignableFrom(kind)) return 2;
            return typeof(Component).IsAssignableFrom(kind) && !typeof(MonoBehaviour).IsAssignableFrom(kind) ? 1 : 0;
        }

        private void Record(Watched watched)
        {
            if (_takesBack) return;
            if (_late)
            {
                ExpectTools();
                return;
            }
            List<Object> record = watched.All.FindAll(watched.Records);
            if (record.Count > 0) Undo.RecordObjects(record.ToArray(), StepName);
            _recorded = true;
        }

        /// <summary>Most methods of Undo raise the event only when something is recorded.</summary>
        private void ExpectTools()
        {
            Undo.RecordObject(Mark, StepName);
            _expects = true;
        }

        /// <summary>The materials and meshes among them that have no file of their own: they are saved with the scene.</summary>
        private static IEnumerable<Object> WithoutFile(List<Object> all)
        {
            HashSet<Object> used = new HashSet<Object>();
            List<Material> materials = new List<Material>();
            foreach (Object o in all)
            {
                Renderer renderer = o as Renderer;
                if (!ReferenceEquals(renderer, null))
                {
                    renderer.GetSharedMaterials(materials);
                    used.UnionWith(materials);
                }
                used.Add(MeshOf(o));
            }
            return used.Where(o => o != null && !EditorUtility.IsPersistent(o) && (o.hideFlags & HideFlags.DontSaveInEditor) == 0);
        }

        private static Mesh MeshOf(Object o)
        {
            if (o is MeshFilter) return ((MeshFilter)o).sharedMesh;
            if (o is SkinnedMeshRenderer) return ((SkinnedMeshRenderer)o).sharedMesh;
            return o is MeshCollider ? ((MeshCollider)o).sharedMesh : null;
        }

        /// <summary>
        /// Whether anything differs since Look(), only while everything is compared as text. When Unity
        /// takes back something in the instance of a prefab, all other values are lost that it does not
        /// know of.
        /// </summary>
        private bool HasChanged()
        {
            bool changed = false;
            foreach (Watched watched in _scenes.FindAll(w => w.IsOpen))
            {
                List<Object> untold = Untold(watched);
                untold.ForEach(TellOfOverrides);
                changed |= untold.Count > 0 || !new Objects(watched.Scene, _known).SameAs(watched.Before, false);
            }
            return changed;
        }

        /// <summary>Sees to it that Unity knows of everything that differs since Look().</summary>
        private void SettleAll()
        {
            Settling(() =>
            {
                SettlePlaces();
                // The snippet can have closed some.
                foreach (Watched watched in _scenes.FindAll(w => w.IsOpen)) Guarded(() => SettleValues(watched));
            });
        }

        /// <summary>Undo learns what is new, and what is below another parent.</summary>
        private void SettlePlaces()
        {
            List<SceneMoves.Move> moves = new List<SceneMoves.Move>();
            Guarded(AcceptPlace);
            Guarded(() =>
            {
                if (!_tookBack) moves = _moves.Since(!_waits && !_takesBack);
                _changed |= moves.Count > 0;
                _moves.PutBack(moves);
            });
            Guarded(CompareRecorded);
            Guarded(TakeDown);
            Guarded(() => SceneMoves.Forget(moves));
            Guarded(ForgetWhereSomethingIsGone);
            // What the method makes known itself stays open after it. But when something has moved, Undo takes
            // down the parents now, and the new object can be in one of them.
            Guarded(() => TellOfNew(moves.Count == 0 ? _new : null));
            Guarded(() => SceneMoves.MakeAgain(moves, StepName));
            Guarded(() => _moves.Remember(moves.Select(m => m.Object)));
            Guarded(() => HaveMoved(moves.ConvertAll(m => m.Object)));
        }

        /// <summary>
        /// Compiled code can have destroyed something without Undo. An older step that has changed what is
        /// in the same parent would put back its own list of that.
        /// </summary>
        private void ForgetWhereSomethingIsGone()
        {
            List<Transform> parents = _moves.DropGone();
            // While the snippet waits, OnPublished() has seen what has been destroyed with Undo.
            if ((!_byTool || _waits) && !_tookBack && !_prefabsUpdated) parents.ForEach(Undo.ClearUndo);
            _byTool = false;
        }

        private void CompareRecorded()
        {
            Undo.FlushUndoRecordObjects();
            foreach (Object o in _found) TellOfOverrides(o);
            foreach (Object o in _referring.Where(o => o != null && PrefabUtility.IsPartOfPrefabInstance(o)))
            {
                // Of what Unity has compared in an instance, Ctrl+Y brings back all but the references.
                Undo.RegisterCompleteObjectUndo(o, StepName);
            }
            _found.Clear();
            _referring.Clear();
        }

        private void SettleValues(Watched watched)
        {
            Objects now = new Objects(watched.Scene, _known);
            bool changed = !now.SameAs(watched.Before, _prefabsUpdated);
            if (changed) now.All.FindAll(o => !_seen.Contains(o)).ForEach(TellOfOverrides);
            List<Object> untold = Untold(watched);
            if (!changed && untold.Count == 0) return;
            _changed = true;
            if (!_takesBack && !_waits)
            {
                Guarded(() =>
                {
                    if (!_values.Record(untold, StepName)) return;
                    _recorded = true;
                    Undo.FlushUndoRecordObjects();
                });
                // Something of it can be nothing for Undo. Without a step, Ctrl+Z would take back the one before.
                Undo.RegisterCompleteObjectUndo(Mark, StepName);
            }
            untold.ForEach(EditorUtility.SetDirty);
            untold.ForEach(TellOfOverrides);
            if (!watched.Scene.isDirty) EditorSceneManager.MarkSceneDirty(watched.Scene);
        }

        /// <summary>What has changed and is not compared by Undo.</summary>
        private List<Object> Untold(Watched watched)
        {
            List<Object> untold = new List<Object>();
            for (int i = 0; i < watched.All.Count; i++)
            {
                Object o = watched.All[i];
                if (o == null) continue;
                if (watched.Records(o))
                {
                    if (watched.Texts == null || TextOf(watched, o) == watched.Texts[i]) continue;
                }
                // Unity has also counted what has been put back.
                else if (CountOf(o) == watched.Counts[i] || _values.AreThoseOf(o)) continue;
                if (!_prefabsUpdated || !IsLikeInPrefab(o)) untold.Add(o);
            }
            return untold;
        }

        /// <summary>For a step that is nothing else for Undo. One for all: it never changes.</summary>
        private static Object Mark
        {
            get
            {
                if (_mark == null) _mark = new TextAsset("") { hideFlags = HideFlags.HideAndDontSave };
                return _mark;
            }
        }

        /// <summary>
        /// What was recorded here and differs, but is not for Undo. The place of an object that has
        /// got another parent, when Unity compares before it has been put back (see SceneMoves): the
        /// numbers are relative to the parent. What an instance has got from the file of its prefab.
        /// And what Unity has worked out itself.
        /// </summary>
        private UndoPropertyModification[] WithoutForeign(UndoPropertyModification[] found)
        {
            _found.UnionWith(found.Select(m => m.currentValue.target));
            if (!_ours) return found; // the snippet has recorded it itself
            try
            {
                found = Array.FindAll(found, m => !_moved.Contains(m.currentValue.target) &&
                    !(_prefabsUpdated && !_own.Contains(m.currentValue.target) && IsFromPrefab(m.currentValue)) &&
                    !m.currentValue.propertyPath.StartsWith(FromTheSky, StringComparison.Ordinal));
                _referring.UnionWith(found.Where(Refers).Select(m => m.currentValue.target));
                _changed |= Array.Exists(found, m => !_own.Contains(m.currentValue.target));
                return found;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                return found;
            }
        }

        /// <summary>Of a list that has grown, Unity names the new length, and not what is in it.</summary>
        private static bool Refers(UndoPropertyModification m)
        {
            return m.previousValue.objectReference != null || m.currentValue.objectReference != null ||
                m.currentValue.propertyPath.EndsWith(".Array.size", StringComparison.Ordinal);
        }

        private static bool IsFromPrefab(PropertyModification now)
        {
            Object inPrefab = now.target != null ? PrefabUtility.GetCorrespondingObjectFromSource(now.target) : null;
            if (inPrefab == null) return false;
            return IsLike(new SerializedObject(now.target).FindProperty(now.propertyPath),
                new SerializedObject(inPrefab).FindProperty(now.propertyPath));
        }

        /// <summary>Whether an instance has all of it from the file of its prefab.</summary>
        private static bool IsLikeInPrefab(Object o)
        {
            Object inPrefab = PrefabUtility.GetCorrespondingObjectFromSource(o);
            if (inPrefab == null) return false;
            SerializedObject there = new SerializedObject(inPrefab);
            SerializedProperty here = new SerializedObject(o).GetIterator();
            while (here.NextVisible(here.propertyType == SerializedPropertyType.Generic))
            {
                if (here.propertyType != SerializedPropertyType.Generic && !IsLike(here, there.FindProperty(here.propertyPath))) return false;
            }
            return true;
        }

        private static bool IsLike(SerializedProperty here, SerializedProperty there)
        {
            if (here == null || there == null || here.prefabOverride) return false;
            if (SerializedProperty.DataEquals(here, there)) return true;
            // What refers to another object of the prefab refers to that one's copy in the instance.
            return here.propertyType == SerializedPropertyType.ObjectReference &&
                here.objectReferenceValue != null && there.objectReferenceValue != null &&
                PrefabUtility.GetCorrespondingObjectFromSource(here.objectReferenceValue) == there.objectReferenceValue;
        }

        /// <summary>None for a CanvasRenderer: Unity counts a change of it whenever the UI is drawn.</summary>
        private static int CountOf(Object o)
        {
            return o != null && o.GetType().Name != "CanvasRenderer" ? EditorUtility.GetDirtyCount(o) : 0;
        }

        private static string[] TextsOf(Watched watched)
        {
            return watched.All.ConvertAll(o => TextOf(watched, o)).ToArray();
        }

        private static string TextOf(Watched watched, Object o)
        {
            if (!watched.Records(o)) return null;
            string text = EditorJsonUtility.ToJson(o);
            if (o is RenderSettings) text = FromTheSkyRx.Replace(text, "");
            return text + ReferencesOf(o);
        }

        /// <summary>In the text of EditorJsonUtility, every reference to an object of the scene is 0.</summary>
        private static string ReferencesOf(Object o)
        {
            if (o is MonoBehaviour) return JsonUtility.ToJson(o);
            Mesh mesh = o is Renderer ? null : MeshOf(o);
            if (mesh != null) return mesh.GetInstanceID().ToString();
            if (o is GameObject || o is Transform || o is MeshFilter || o is Collider) return ""; // have none, or are in Objects
            StringBuilder ids = new StringBuilder();
            using (SerializedObject so = new SerializedObject(o))
            {
                SerializedProperty p = so.GetIterator();
                while (p.Next(p.propertyType == SerializedPropertyType.Generic))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                    ids.Append(p.objectReferenceInstanceIDValue).Append(',');
                }
            }
            return ids.ToString();
        }

        private List<GameObject> NewObjects()
        {
            List<GameObject> all = new List<GameObject>();
            foreach (Watched watched in _scenes.Where(w => w.IsOpen))
            {
                all.AddRange(new Objects(watched.Scene, _known, true).Transforms.Select(t => t.gameObject)
                    .Where(go => !_known.Contains(go)));
            }
            return all;
        }

        private bool HasKnownBelow(GameObject go)
        {
            return go != null && Array.Exists(go.GetComponentsInChildren<Transform>(true), t => _known.Contains(t.gameObject));
        }

        /// <param name="own">Not this one.</param>
        private void TellOfNew(GameObject own)
        {
            if (_takesBack || _waits) return;
            List<GameObject> all = NewObjects();
            all.Reverse(); // when Undo hears of the first one first, Ctrl+Y puts it behind the others
            foreach (GameObject go in all)
            {
                // Only the uppermost of them, unless something older is still below it, which would be
                // destroyed with it. New components are not for this: when Unity takes back one that was
                // not made with Undo.AddComponent, it switches the object off.
                Transform parent = go.transform.parent;
                if (go == own || parent != null && !_known.Contains(parent.gameObject)) continue;
                if (HasKnownBelow(go)) continue;
                // Ctrl+Y goes through the steps in the order of the code. An object that a tool has put
                // into this one with Undo would be lost, because this one would be made after that.
                bool byTool = _unwatched || _filled.Contains(go);
                bool fromFile = PrefabUtility.IsPartOfPrefabInstance(go) && PrefabUtility.GetOutermostPrefabInstanceRoot(go) != go;
                if (!byTool && !fromFile) Undo.RegisterCreatedObjectUndo(go, StepName);
                _changed |= !byTool && !fromFile;
                Knows(go, !byTool);
            }
        }

        /// <param name="made">Undo has been told that the snippet has made it, with everything in it.</param>
        private void Knows(Object o, bool made)
        {
            if (!Watches(o)) return; // an asset, or in the contents of a prefab
            List<Object> all = new List<Object> { o };
            GameObject go = o as GameObject;
            if (go != null)
            {
                Transform[] inIt = go.GetComponentsInChildren<Transform>(true);
                all.AddRange(inIt.Select(t => t.gameObject));
                all.AddRange(go.GetComponentsInChildren<Component>(true));
                _moves.Remember(inIt);
            }
            _known.UnionWith(all);
            if (made) _made.UnionWith(all);
        }

        private static void TellOfOverrides(Object o)
        {
            if (o != null && PrefabUtility.IsPartOfPrefabInstance(o)) PrefabUtility.RecordPrefabInstancePropertyModifications(o);
        }

        private static void AddLighting(List<Object> all)
        {
            Object render = Hidden(typeof(RenderSettings), "GetRenderSettings");
            Object lightmap = Hidden(typeof(LightmapEditorSettings), "GetLightmapSettings");
            if (render != null) all.Add(render);
            if (lightmap != null) all.Add(lightmap);
        }

        private static Object Hidden(Type type, string method)
        {
            MethodInfo mi = type.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                null, Type.EmptyTypes, null);
            return mi != null ? mi.Invoke(null, null) as Object : null;
        }
    }
}
