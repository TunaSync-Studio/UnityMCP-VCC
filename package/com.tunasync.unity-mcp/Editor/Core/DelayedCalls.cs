// Calls what a request has put off with EditorApplication.delayCall.
// Unity does that only while its window is in front (and in batch mode). With the AI
// client in front, what a snippet hands over there - or the menu item or the package
// that it uses - would wait until somebody clicks on Unity, although
// EditorApplication.update goes on all the time.
// What was waiting before the request is left to Unity: it is somebody else's, and a
// window that it opens would stop the work.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor
{
    /// <summary>MAIN THREAD ONLY.</summary>
    internal static class DelayedCalls
    {
        /// <summary>In seconds. Unity, when it does call them, needs a fraction of it.</summary>
        internal const double Patience = 0.5;

        private static int _atWork;
        private static List<Delegate> _others; // null: nothing is at work, and nothing of ours waits
        private static double? _waitingSince;

        /// <summary>A request or job that may change something runs from here to End().</summary>
        internal static void Begin()
        {
            _atWork++;
            if (_others == null) _others = Waiting();
        }

        internal static void End() => _atWork--;

        /// <summary>With every tick of the pump.</summary>
        internal static void Tick() => Tick(EditorApplication.timeSinceStartup);

        internal static void Tick(double now)
        {
            if (_others == null) return;
            List<Delegate> ours = Waiting();
            _others.RemoveAll(call => !ours.Remove(call)); // what came since Begin() stays in `ours`
            if (ours.Count == 0)
            {
                _waitingSince = null;
                if (_atWork == 0) _others = null;
                return;
            }
            if (_waitingSince == null) _waitingSince = now;
            if (now - _waitingSince < Patience) return;

            // As Unity does: off the list first. One of them may let the editor go on, and tick, before it returns.
            _waitingSince = null;
            foreach (EditorApplication.CallbackFunction call in ours) EditorApplication.delayCall -= call;
            foreach (EditorApplication.CallbackFunction call in ours)
            {
                try { call(); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
        }

        private static List<Delegate> Waiting()
        {
            EditorApplication.CallbackFunction all = EditorApplication.delayCall;
            return all == null ? new List<Delegate>() : new List<Delegate>(all.GetInvocationList());
        }
    }
}
