// What a snippet has changed without Unity comparing it.
// Before Undo records an object, it looks through all that it has recorded already: twice as
// many take four times as long, and a scene of 10,000 objects several seconds. So SceneChanges
// has only a part of a large scene recorded. What a GameObject and its Transform are like is
// remembered here and in SceneMoves instead, which is quick. One that has changed gets back
// what it had, and then once more what it has now, while Undo is looking.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace TunaSync.UnityMCP.Editor
{
    /// <summary>MAIN THREAD ONLY. Belongs to SceneChanges.</summary>
    internal sealed class SceneValues
    {
        private struct Values
        {
            private readonly string _name;
            private readonly string _tag;
            private readonly int _layer;
            private readonly bool _active;
            private readonly StaticEditorFlags _static;
            private readonly HideFlags _hide;
            private readonly Texture2D _icon;

            public Values(GameObject go)
            {
                _name = go.name;
                _tag = go.tag;
                _layer = go.layer;
                _active = go.activeSelf;
                _static = GameObjectUtility.GetStaticEditorFlags(go);
                _hide = go.hideFlags;
                _icon = EditorGUIUtility.GetIconForObject(go);
            }

            public bool AreThoseOf(GameObject go)
            {
                return go.name == _name && go.tag == _tag && go.layer == _layer && go.activeSelf == _active &&
                    GameObjectUtility.GetStaticEditorFlags(go) == _static && go.hideFlags == _hide &&
                    EditorGUIUtility.GetIconForObject(go) == _icon;
            }

            public void PutOn(GameObject go)
            {
                if (go.name != _name) go.name = _name;
                if (go.layer != _layer) go.layer = _layer;
                if (go.activeSelf != _active) go.SetActive(_active);
                if (GameObjectUtility.GetStaticEditorFlags(go) != _static) GameObjectUtility.SetStaticEditorFlags(go, _static);
                if (go.hideFlags != _hide) go.hideFlags = _hide;
                if (EditorGUIUtility.GetIconForObject(go) != _icon) EditorGUIUtility.SetIconForObject(go, _icon);
                if (go.tag != _tag) go.tag = _tag; // the last one: Unity refuses a tag that the project does not have
            }
        }

        private readonly Dictionary<GameObject, Values> _values = new Dictionary<GameObject, Values>();
        private readonly SceneMoves _moves;

        public SceneValues(SceneMoves moves)
        {
            _moves = moves;
        }

        public void Remember(GameObject go)
        {
            _values[go] = new Values(go);
        }

        public void Clear()
        {
            _values.Clear();
        }

        /// <summary>Whether it is a GameObject or a Transform, and like before.</summary>
        public bool AreThoseOf(Object o)
        {
            Values was;
            SceneMoves.Place place;
            GameObject go = o as GameObject;
            if (go != null) return _values.TryGetValue(go, out was) && was.AreThoseOf(go);
            Transform t = o as Transform;
            return t != null && !_moves.HasOtherNumbers(t, out place);
        }

        /// <summary>
        /// Records the GameObjects and Transforms among them with Undo as they were before. What is
        /// left to do is Undo.FlushUndoRecordObjects().
        /// </summary>
        /// <returns>False when nothing had to be recorded.</returns>
        public bool Record(IEnumerable<Object> changed, string name)
        {
            List<Object> told = new List<Object>();
            List<Action> again = new List<Action>();
            try
            {
                foreach (Object o in changed)
                {
                    try
                    {
                        if (PutBack(o as GameObject, again) || PutBack(o as Transform, again)) told.Add(o);
                    }
                    catch (Exception ex) { Debug.LogException(ex); }
                }
                if (told.Count > 0) Undo.RecordObjects(told.ToArray(), name);
            }
            finally
            {
                foreach (Action put in again)
                {
                    try { put(); }
                    catch (Exception ex) { Debug.LogException(ex); }
                }
            }
            return told.Count > 0;
        }

        /// <param name="again">Gets what brings back the present values.</param>
        /// <returns>False when they are those from before.</returns>
        private bool PutBack(GameObject go, List<Action> again)
        {
            Values was;
            if (go == null || !_values.TryGetValue(go, out was) || was.AreThoseOf(go)) return false;
            Values now = new Values(go);
            again.Add(() => now.PutOn(go));
            was.PutOn(go);
            return true;
        }

        private bool PutBack(Transform t, List<Action> again)
        {
            SceneMoves.Place was;
            if (t == null || !_moves.HasOtherNumbers(t, out was)) return false;
            SceneMoves.Place now = new SceneMoves.Place(t, was.Index);
            again.Add(() => now.PutNumbers(t));
            was.PutNumbers(t);
            return true;
        }
    }
}
