// What a snippet has put below another parent.
// Undo does not know of it when the code has used Transform.SetParent. An older step that
// has changed what is in one of the two parents then puts back its own list of that: the
// object is lost or is there twice, and Unity can crash. A step that has made the new
// parent destroys the object with it. So the object goes back to where it was, and is
// then moved once more, with Undo. When an object cannot go back, Undo has to forget the
// older steps. What a tool has moved with Undo itself is left alone where that can be seen
// (SceneChanges.IsMoving): told of it once more, Undo can lose it.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TunaSync.UnityMCP.Editor
{
    /// <summary>MAIN THREAD ONLY. Belongs to SceneChanges.</summary>
    internal sealed class SceneMoves
    {
        internal sealed class Move
        {
            public Transform Object;
            public Place Was;
            public Place Now;
            /// <summary>How many parents are above it now.</summary>
            public int Depth;
            public bool CanGoBack;
        }

        /// <summary>A parent, the position among its children, and the numbers relative to it.</summary>
        internal struct Place
        {
            public readonly Scene Scene;
            /// <summary>The object, because a RectTransform can come in the place of its Transform.</summary>
            public readonly GameObject Parent;
            public readonly Transform Above;
            public readonly int Index;
            private readonly bool _isRect;
            private readonly Vector3 _position;
            private readonly Quaternion _rotation;
            private readonly Vector3 _scale;
            private readonly Vector2 _anchorMin;
            private readonly Vector2 _anchorMax;
            private readonly Vector2 _size;
            private readonly Vector2 _pivot;

            public Place(Transform t, int index)
            {
                Scene = t.gameObject.scene;
                Above = t.parent;
                Parent = Above != null ? Above.gameObject : null;
                Index = index;
                _rotation = t.localRotation;
                _scale = t.localScale;
                RectTransform rect = t as RectTransform;
                _isRect = rect != null;
                _position = _isRect ? rect.anchoredPosition3D : t.localPosition;
                _anchorMin = _isRect ? rect.anchorMin : Vector2.zero;
                _anchorMax = _isRect ? rect.anchorMax : Vector2.zero;
                _size = _isRect ? rect.sizeDelta : Vector2.zero;
                _pivot = _isRect ? rect.pivot : Vector2.zero;
            }

            public bool IsBelow(Transform parent)
            {
                return ReferenceEquals(parent, Above) || parent != null && ReferenceEquals(parent.gameObject, Parent);
            }

            public Transform ParentNow()
            {
                return Parent != null ? Parent.transform : null;
            }

            public bool HasNumbersOf(Transform t)
            {
                Place now = new Place(t, Index);
                return now._position.Equals(_position) && now._rotation.Equals(_rotation) && now._scale.Equals(_scale) &&
                    now._anchorMin.Equals(_anchorMin) && now._anchorMax.Equals(_anchorMax) &&
                    now._size.Equals(_size) && now._pivot.Equals(_pivot);
            }

            public void PutNumbers(Transform t)
            {
                // Setting it changes the angles that the Inspector shows, also when it is the same.
                if (!t.localRotation.Equals(_rotation)) t.localRotation = _rotation;
                t.localScale = _scale;
                RectTransform rect = t as RectTransform;
                if (rect == null || !_isRect)
                {
                    t.localPosition = _position;
                    return;
                }
                rect.pivot = _pivot;
                rect.anchorMin = _anchorMin;
                rect.anchorMax = _anchorMax;
                rect.sizeDelta = _size;
                rect.anchoredPosition3D = _position;
            }
        }

        private readonly Dictionary<GameObject, Place> _places = new Dictionary<GameObject, Place>();
        /// <summary>How many of them are in each.</summary>
        private readonly Dictionary<GameObject, int> _children = new Dictionary<GameObject, int>();

        public void Remember(Transform t, int index)
        {
            Drop(t.gameObject);
            Place place = new Place(t, index);
            _places[t.gameObject] = place;
            if (place.Parent == null) return;
            int others;
            _children.TryGetValue(place.Parent, out others);
            _children[place.Parent] = others + 1;
        }

        /// <summary>For what has been destroyed with Undo, or is about to be.</summary>
        public void Drop(GameObject go)
        {
            Place was;
            if (!_places.TryGetValue(go, out was)) return;
            _places.Remove(go);
            if (!ReferenceEquals(was.Parent, null)) _children[was.Parent]--;
        }

        /// <summary>The same for everything that is gone.</summary>
        /// <returns>What it was in, as far as that is still there.</returns>
        public List<Transform> DropGone()
        {
            List<KeyValuePair<GameObject, Place>> gone = _places.Where(p => p.Key == null).ToList();
            gone.ForEach(p => Drop(p.Key));
            return gone.Select(p => p.Value.ParentNow()).Where(t => t != null).Distinct().ToList();
        }

        public void Clear()
        {
            _places.Clear();
            _children.Clear();
        }

        /// <summary>Whether it still has the parent that Remember() has seen, and the same children.</summary>
        /// <param name="but">A child that does not count.</param>
        public bool IsUntouched(GameObject go, GameObject but = null)
        {
            Place was;
            if (go == null || !_places.TryGetValue(go, out was) || !was.IsBelow(go.transform.parent)) return false;
            int children;
            _children.TryGetValue(go, out children);
            foreach (Transform child in go.transform)
            {
                bool isBelow = _places.TryGetValue(child.gameObject, out was) && was.IsBelow(go.transform);
                if (isBelow) children--;
                else if (child.gameObject != but) return false;
            }
            return children == 0;
        }

        /// <summary>Whether it has got another parent, and one of the two is in the instance of a prefab.</summary>
        public bool HasChangedInstance(GameObject go)
        {
            Place was;
            if (!_places.TryGetValue(go, out was) || was.IsBelow(go.transform.parent)) return false;
            return IsInInstance(go.transform.parent) || IsInInstance(was.ParentNow());
        }

        /// <summary>Whether it belongs to the instance of a prefab, also as something that has been added to that.</summary>
        public static bool IsInInstance(Transform t)
        {
            return t != null && Array.Exists(t.GetComponentsInParent<Transform>(true), PrefabUtility.IsPartOfPrefabInstance);
        }

        /// <summary>Whether everything in it is still where Remember() has seen it, or new.</summary>
        public bool HasOnlyNew(GameObject go)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            {
                int children;
                _children.TryGetValue(t.gameObject, out children);
                foreach (Transform child in t)
                {
                    Place was;
                    if (!_places.TryGetValue(child.gameObject, out was)) continue;
                    if (!was.IsBelow(t)) return false;
                    children--;
                }
                if (children != 0) return false;
            }
            return true;
        }

        /// <summary>Whether nothing in it has been there before, and its parent is untouched but for it.</summary>
        public bool IsNew(GameObject go)
        {
            if (Array.Exists(go.GetComponentsInChildren<Transform>(true), t => _places.ContainsKey(t.gameObject))) return false;
            Transform parent = go.transform.parent;
            return parent == null || IsUntouched(parent.gameObject, go);
        }

        /// <summary>Undo has moved it, or has been told.</summary>
        public void Remember(IEnumerable<Transform> moved)
        {
            foreach (Transform t in moved.ToArray())
            {
                if (t != null) Remember(t, t.GetSiblingIndex());
            }
        }

        /// <summary>Everything that has another parent than Remember() has seen, also none because that is gone.</summary>
        public IEnumerable<Transform> Moved()
        {
            foreach (KeyValuePair<GameObject, Place> known in _places)
            {
                if (known.Key == null) continue;
                Transform t = known.Key.transform;
                if (!known.Value.IsBelow(t.parent)) yield return t;
            }
        }

        /// <param name="was">What Remember() has seen.</param>
        public bool HasOtherNumbers(Transform t, out Place was)
        {
            return _places.TryGetValue(t.gameObject, out was) && !was.HasNumbersOf(t);
        }

        /// <param name="canGoBack">False when it can be somebody else who has moved something.</param>
        /// <param name="moved">What Moved() has found just now.</param>
        public List<Move> Since(bool canGoBack, List<Transform> moved = null)
        {
            List<Move> moves = new List<Move>();
            foreach (Transform t in moved ?? Moved())
            {
                int depth = 0;
                for (Transform above = t.parent; above != null; above = above.parent) depth++;
                Place was = _places[t.gameObject];
                moves.Add(new Move
                {
                    Object = t,
                    Was = was,
                    Now = new Place(t, t.GetSiblingIndex()),
                    Depth = depth,
                    CanGoBack = canGoBack && CanGoBack(t, was)
                });
            }
            return moves;
        }

        /// <summary>For what is about to be destroyed without Undo.</summary>
        public static void Forget(GameObject go)
        {
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) Undo.ClearUndo(t);
            if (go.transform.parent != null) Undo.ClearUndo(go.transform.parent);
        }

        /// <summary>For what cannot go back: takes away the steps that would lose it.</summary>
        public static void Forget(List<Move> moves)
        {
            HashSet<Transform> changed = new HashSet<Transform>();
            HashSet<Transform> above = new HashSet<Transform>();
            foreach (Move move in moves.Where(m => !m.CanGoBack))
            {
                changed.Add(move.Object);
                changed.Add(move.Was.ParentNow());
                changed.Add(move.Now.ParentNow());
                for (Transform t = move.Now.ParentNow(); t != null && above.Add(t); t = t.parent) { }
            }
            foreach (Transform t in changed.Where(t => t != null)) Undo.ClearUndo(t);
            foreach (Transform t in above.Where(t => !HasComeWithTheScene(t.gameObject))) Undo.ClearUndo(t.gameObject);
        }

        /// <summary>
        /// What Unity loads from a file has a positive ID; what is made has a negative one, also after
        /// it has been saved. The objects of a prefab's instance are made whenever the scene is opened,
        /// but the instance itself is loaded.
        /// </summary>
        private static bool HasComeWithTheScene(GameObject go)
        {
            Object instance = PrefabUtility.GetPrefabInstanceHandle(go);
            return (instance != null ? instance : go).GetInstanceID() > 0;
        }

        private static bool CanGoBack(Transform t, Place was)
        {
            Scene scene = t.gameObject.scene;
            if (was.Scene != scene) return false;
            if (!ReferenceEquals(was.Parent, null) && (was.Parent == null || was.Parent.scene != scene)) return false;
            // By now it can be in a prefab that the snippet has made of the new parent.
            return !PrefabUtility.IsPartOfPrefabInstance(t) ||
                PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject) == t.gameObject ||
                PrefabUtility.IsAddedGameObjectOverride(t.gameObject);
        }

        public void PutBack(List<Move> moves)
        {
            Move[] back = moves.Where(m => m.CanGoBack).OrderBy(m => m.Was.Index).ToArray();
            foreach (Move move in back) move.Object.SetParent(null, false); // none is in the way of another then
            foreach (Move move in back)
            {
                move.Object.SetParent(move.Was.ParentNow(), false);
                PutBefore(move.Object, move.Was);
                move.Was.PutNumbers(move.Object);
            }
        }

        /// <summary>In front of what came after it: by now, something new can be among them.</summary>
        private void PutBefore(Transform t, Place was)
        {
            Transform parent = t.parent;
            IEnumerable<Transform> all = parent != null ? parent.Cast<Transform>() : was.Scene.GetRootGameObjects().Select(go => go.transform);
            Place other = default(Place);
            Transform next = all.FirstOrDefault(o => o != t && _places.TryGetValue(o.gameObject, out other) &&
                other.IsBelow(parent) && other.Index > was.Index);
            if (next != null) t.SetSiblingIndex(next.GetSiblingIndex());
            else t.SetAsLastSibling();
        }

        public static void MakeAgain(List<Move> moves, string name)
        {
            Move[] again = moves.Where(m => m.CanGoBack).OrderBy(m => m.Depth).ThenBy(m => m.Now.Index).ToArray();
            if (again.Length == 0) return;
            // For Ctrl+Y, Unity 2022.3 keeps the numbers from right after the move. What comes then is
            // a change of its own; in the same group, Unity would mix the numbers up.
            Undo.IncrementCurrentGroup();
            foreach (Move move in again)
            {
                Transform t = move.Object, parent = move.Now.ParentNow();
                Undo.SetTransformParent(t, parent, false, name);
                if (!ReferenceEquals(t.parent, parent)) t.SetParent(parent, false);
            }
            // Until now, something that has left could still be among them.
            foreach (Move move in again.OrderBy(m => m.Now.Index))
            {
                if (move.Object.GetSiblingIndex() != move.Now.Index) Undo.SetSiblingIndex(move.Object, move.Now.Index, name);
            }
            Undo.IncrementCurrentGroup();
            Undo.RecordObjects(Array.ConvertAll(again, m => (Object)m.Object), name);
            foreach (Move move in again) move.Now.PutNumbers(move.Object);
            Undo.FlushUndoRecordObjects();
            foreach (Move move in again)
            {
                EditorUtility.SetDirty(move.Object);
                if (PrefabUtility.IsPartOfPrefabInstance(move.Object)) PrefabUtility.RecordPrefabInstancePropertyModifications(move.Object);
            }
        }
    }
}
