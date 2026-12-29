// Editor menu: one-line status log and the UnityMCP.disabled kill-switch toggle.
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor
{
    internal static class McpMenu
    {
        private const string SessionStopKey = "TunaSync.UnityMCP.SessionStop";
        internal static bool SessionStop => SessionState.GetBool(SessionStopKey, false);

        [MenuItem("Tools/TunaSync Unity MCP/Status")]
        private static void ShowStatus()
        {
            TcpHost host = TcpHost.Current;
            if (host == null)
            {
                Debug.Log("[UnityMCP] not running (disabled marker present: " +
                          McpEditorInfo.DisabledMarkerExists + ")");
                return;
            }
            Debug.Log("[UnityMCP] port=" + host.Port +
                      " clients=" + host.ClientCount +
                      " compiling=" + EditorApplication.isCompiling +
                      " reloads=" + McpEditorInfo.DomainReloadCount +
                      " lease=" + (LeaseManager.CurrentHolder() ?? "none"));
        }

        [MenuItem("Tools/TunaSync Unity MCP/Enable For This Project")]
        internal static void EnableForThisProject()
        {
            ConsentStore.Write(true);
            SessionState.EraseBool(SessionStopKey);
            if (Bootstrap.IsStarted)
            {
                Debug.Log("[UnityMCP] already running; consent re-recorded as enabled.");
                return;
            }
            Bootstrap.StartServices(); // no-op with warning if the disabled marker is present
        }

        [MenuItem("Tools/TunaSync Unity MCP/Toggle Disabled Marker")]
        internal static void ToggleDisabledMarker()
        {
            ToggleMarker(McpEditorInfo.DisabledMarkerPath, SessionStop, () => SetDisabled(true), EnableForThisProject);
        }

        // A failed write leaves no file. The next click tries to write it again.
        internal static void ToggleMarker(string path, bool sessionStop, Action stop, Action enable)
        {
            if (!File.Exists(path))
            {
                stop();
                return;
            }
            File.Delete(path);
            if (!sessionStop) enable();
        }

        internal static int SetDisabled(bool disabled)
        {
            string path = McpEditorInfo.DisabledMarkerPath;
            if (!disabled)
            {
                if (File.Exists(path)) File.Delete(path);
                EnableForThisProject();
                return 0;
            }

            bool saved = StopAndMark(path, () => Bootstrap.StopServices("shutdown", true), out int cancelled);
            if (!saved)
            {
                SessionState.SetBool(SessionStopKey, true);
                Debug.LogWarning("[UnityMCP] " + McpLoc.Tr("status.sessionStop"));
                return cancelled;
            }
            Debug.Log("[UnityMCP] disabled immediately; listener and registry stopped" +
                      (cancelled > 0 ? ", jobs signalled=" + cancelled : "") + ".");
            return cancelled;
        }

        internal static bool StopAndMark(string path, Func<int> stop, out int cancelled)
        {
            cancelled = stop();
            try
            {
                if (File.Exists(path)) return true;
                File.WriteAllText(path,
                    "Presence of this file disables TunaSync Unity MCP" +
                    " (no listener, no registry). To restart, click Enable in Tools > TunaSync Unity MCP > Creator Console.\n");
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                       ex is System.Security.SecurityException)
            {
                return false;
            }
        }
    }
}
