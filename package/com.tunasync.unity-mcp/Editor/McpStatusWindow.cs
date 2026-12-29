// Dockable operator console for connection, jobs, compilation, client setup,
// diagnostics and the human-only VRC upload gate.  IMGUI is intentional:
// Unity 2022.3 compatibility and a single battle-tested implementation matter
// more here than a parallel UI Toolkit surface.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor
{
    public sealed class McpStatusWindow : EditorWindow
    {
        private Vector2 _scroll;
        private double _nextPoll;
        private double _toastUntil;
        private string _toast;
        private McpClientPreset _preset = McpClientPreset.Codex;
        private List<JObject> _uploads = new List<JObject>();
        private DateTime _uploadsWritten;
        private GUIStyle _wrapped;
        private GUIStyle _section;

        [MenuItem("Tools/TunaSync Unity MCP/Creator Console")]
        [MenuItem("Tools/TunaSync Unity MCP/Status Window")]
        public static void Open()
        {
            McpStatusWindow window = GetWindow<McpStatusWindow>(false, "Unity MCP", true);
            window.minSize = new Vector2(380f, 440f);
            window.Show();
        }

        private void OnEnable()
        {
            EditorApplication.update += Poll;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Poll;
        }

        private void Poll()
        {
            if (EditorApplication.timeSinceStartup < _nextPoll) return;
            _nextPoll = EditorApplication.timeSinceStartup + 1.0;
            ReadUploads();
            // One hertz keeps relative times, job progress, arm TTL and toast
            // expiry truthful without restoring the old always-repaint bug.
            Repaint();
        }

        private void ReadUploads()
        {
            string armFile = McpUiModel.UploadArmPath;
            DateTime written = File.GetLastWriteTimeUtc(UploadHistory.FileFor(armFile));
            if (written == _uploadsWritten) return;
            _uploadsWritten = written;
            _uploads = UploadHistory.Read(armFile);
            _uploads.Reverse();
            if (_uploads.Count > 5) _uploads.RemoveRange(5, _uploads.Count - 5);
        }

        private void EnsureStyles()
        {
            if (_wrapped != null) return;
            _wrapped = new GUIStyle(EditorStyles.wordWrappedLabel);
            _section = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12 };
        }

        private void OnGUI()
        {
            EnsureStyles();
            TcpHost host = TcpHost.Current;
            bool disabled = McpMenu.SessionStop || McpEditorInfo.Stopped;
            bool consentGated = !disabled && host == null &&
                ConsentStore.Read() != ConsentStore.ConsentState.Enabled;

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            DrawHeader(host, disabled, consentGated);
            DrawRuntime(host, disabled);
            if (McpMenu.SessionStop) EditorGUILayout.HelpBox(McpLoc.Tr("status.sessionStop"), MessageType.Warning);
            DrawClients(host);
            DrawJobs();
            DrawCompile();
            DrawControls(host);
            DrawSetup();
            DrawUploads();

            if (!string.IsNullOrEmpty(_toast) && EditorApplication.timeSinceStartup < _toastUntil)
            {
                EditorGUILayout.HelpBox(_toast, MessageType.Info);
            }
            EditorGUILayout.Space(8f);
            EditorGUILayout.EndScrollView();
        }

        private void DrawHeader(TcpHost host, bool disabled, bool consentGated)
        {
            Color dot = disabled || consentGated ? new Color(0.55f, 0.55f, 0.55f)
                : host != null && host.ClientCount > 0 ? new Color(0.2f, 0.85f, 0.3f)
                : host != null ? new Color(0.95f, 0.7f, 0.1f)
                : new Color(0.9f, 0.25f, 0.2f);
            string headline = McpMenu.SessionStop ? McpLoc.Tr("status.notRunning")
                : disabled ? McpLoc.Tr("status.disabled")
                : consentGated ? McpLoc.Tr("status.consent")
                : host != null && host.ClientCount > 0 ? McpLoc.Tr("status.connected")
                : host != null ? McpLoc.Tr("status.listening")
                : McpLoc.Tr("status.notRunning");

            EditorGUILayout.Space(8f);
            using (new EditorGUILayout.HorizontalScope())
            {
                Rect r = GUILayoutUtility.GetRect(18f, 18f, GUILayout.Width(22f));
                EditorGUI.DrawRect(new Rect(r.x + 3f, r.y + 2f, 13f, 13f), dot);
                GUIStyle head = new GUIStyle(EditorStyles.boldLabel) { fontSize = 14 };
                EditorGUILayout.LabelField(headline, head);
                GUILayout.FlexibleSpace();
                GUILayout.Label("v" + McpEditorInfo.PluginVersion, EditorStyles.miniLabel);
                if (GUILayout.Button(McpLoc.PreferenceLabel, EditorStyles.miniButton, GUILayout.Width(58f)))
                {
                    McpLoc.CyclePreference();
                }
            }
            EditorGUILayout.LabelField(McpLoc.Tr("header.subtitle"), _wrapped);
        }

        private void DrawRuntime(TcpHost host, bool disabled)
        {
            Section(McpLoc.Tr("section.runtime"));
            using (new EditorGUILayout.VerticalScope("HelpBox"))
            {
                Row(McpLoc.Tr("label.project"), McpEditorInfo.ProjectName);
                Row("Unity", McpEditorInfo.UnityVersion + "  ·  protocol v" + Protocol.Version);
                Row(McpLoc.Tr("label.transport"), host == null
                    ? (disabled && !McpMenu.SessionStop ? McpLoc.Tr("status.disabled") : McpLoc.Tr("status.notRunning"))
                    : "127.0.0.1:" + host.Port + "  ·  " + EvalService.EngineName);
                MainThreadPump.Snapshot snap = MainThreadPump.Current;
                string editor = CompileGate.State.ToString() + "  ·  " +
                    (snap != null && snap.PlayMode != "edit" ? "Play Mode" : "Edit Mode") +
                    "  ·  reload #" + McpEditorInfo.DomainReloadCount;
                Row(McpLoc.Tr("label.editor"), editor);
                string last = Dispatcher.LastRequestMethod;
                Row(McpLoc.Tr("label.lastCommand"), string.IsNullOrEmpty(last)
                    ? McpLoc.Tr("label.none")
                    : last + "  (" + AgoLabel(Dispatcher.LastRequestAtUtc) + ")");
            }
        }

        private void DrawClients(TcpHost host)
        {
            Section(McpLoc.Tr("section.clients"));
            using (new EditorGUILayout.VerticalScope("HelpBox"))
            {
                if (host == null || McpEditorInfo.Stopped)
                {
                    EditorGUILayout.LabelField(McpLoc.Tr("status.notRunning"), _wrapped);
                    return;
                }
                TcpHost.ClientInfo[] clients = host.Clients;
                if (clients.Length == 0)
                {
                    EditorGUILayout.LabelField(McpLoc.Tr("clients.none"), _wrapped);
                    return;
                }
                string holder = LeaseManager.CurrentHolder();
                for (int i = 0; i < clients.Length; i++)
                {
                    TcpHost.ClientInfo client = clients[i];
                    bool ownsLease = !string.IsNullOrEmpty(holder) && holder == client.SessionId;
                    string detail = "v" + (client.Version ?? "?") +
                        (client.Pid.HasValue ? "  ·  PID " + client.Pid.Value : "") +
                        "  ·  " + Shorten(client.SessionId) +
                        (ownsLease ? "  ·  WRITE LEASE" : "");
                    EditorGUILayout.LabelField((client.Name ?? "unknown") + " — " + detail, _wrapped);
                }
            }
        }

        private void DrawJobs()
        {
            Section(McpLoc.Tr("section.jobs"));
            using (new EditorGUILayout.VerticalScope("HelpBox"))
            {
                JobRecord[] jobs = JobManager.AllRecords();
                if (jobs.Length == 0)
                {
                    EditorGUILayout.LabelField(McpLoc.Tr("jobs.none"), _wrapped);
                    return;
                }
                int first = Math.Max(0, jobs.Length - 5);
                for (int i = jobs.Length - 1; i >= first; i--)
                {
                    JobRecord job = jobs[i];
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUILayout.LabelField(job.Method + "  ·  " + job.State, _wrapped);
                        using (new EditorGUI.DisabledScope(JobState.IsTerminal(job.State)))
                        {
                            if (GUILayout.Button(McpLoc.Tr("btn.cancel"), GUILayout.Width(64f)) &&
                                EditorUtility.DisplayDialog("Unity MCP", McpLoc.Tr("dialog.cancelJob"),
                                    McpLoc.Tr("btn.cancel"), McpLoc.Tr("btn.keep")))
                            {
                                JobManager.Cancel(job.JobId);
                            }
                        }
                    }
                    if (job.CancelledDuringEval)
                    {
                        EditorGUILayout.HelpBox(McpLoc.Tr("jobs.evalCancelled"), MessageType.Warning);
                    }
                    else if (job.Pct.HasValue)
                    {
                        Rect progress = GUILayoutUtility.GetRect(10f, 16f, GUILayout.ExpandWidth(true));
                        EditorGUI.ProgressBar(progress,
                            Mathf.Clamp01((float)(job.Pct.Value / 100.0)),
                            Math.Round(job.Pct.Value) + "%  " + (job.Phase ?? job.Message ?? ""));
                    }
                    else if (!string.IsNullOrEmpty(job.Message))
                    {
                        EditorGUILayout.LabelField(job.Message, EditorStyles.miniLabel);
                    }
                    if (i > first) EditorGUILayout.Space(3f);
                }
            }
        }

        private void DrawCompile()
        {
            Section(McpLoc.Tr("section.compile"));
            Diagnostic[] diagnostics = CompileGate.LastDiagnostics ?? new Diagnostic[0];
            using (new EditorGUILayout.VerticalScope("HelpBox"))
            {
                Row(McpLoc.Tr("label.compileState"), CompileGate.State.ToString());
                Row(McpLoc.Tr("label.diagnostics"),
                    string.Format(McpLoc.Tr("label.compileTotals"), CompileGate.Errors, CompileGate.Warnings) +
                    (string.IsNullOrEmpty(CompileGate.FinishedAtIso) ? "" :
                        "  ·  " + AgoIso(CompileGate.FinishedAtIso)));
                if (CompileGate.Truncated)
                    EditorGUILayout.LabelField(string.Format(McpLoc.Tr("label.compileSample"), diagnostics.Length), _wrapped);
                using (new EditorGUI.DisabledScope(diagnostics.Length == 0))
                {
                    if (GUILayout.Button(McpLoc.Tr("btn.copyDiagnostics")))
                    {
                        EditorGUIUtility.systemCopyBuffer = McpUiModel.DiagnosticsJson();
                        Toast(McpLoc.Tr("toast.diagnosticsCopied"));
                    }
                }
            }
        }

        private void DrawControls(TcpHost host)
        {
            Section(McpLoc.Tr("section.controls"));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(host == null ? McpLoc.Tr("btn.enableNow") : McpLoc.Tr("btn.disableNow"),
                    GUILayout.Height(25f)))
                {
                    if (host == null)
                    {
                        McpMenu.SetDisabled(false);
                        if (Bootstrap.IsStarted) Toast(McpLoc.Tr("toast.enabled"));
                    }
                    else if (EditorUtility.DisplayDialog("Unity MCP", McpLoc.Tr("dialog.disable"),
                        McpLoc.Tr("btn.disableNow"), McpLoc.Tr("btn.keep")))
                    {
                        int cancelled = McpMenu.SetDisabled(true);
                        Toast(McpMenu.SessionStop ? McpLoc.Tr("status.sessionStop") :
                            McpLoc.Tr("toast.disabled") + (cancelled > 0 ? " (jobs: " + cancelled + ")" : ""));
                    }
                }
                using (new EditorGUI.DisabledScope(host == null))
                {
                    if (GUILayout.Button(McpLoc.Tr("btn.copyHealth"), GUILayout.Height(25f)) && host != null)
                    {
                        EditorGUIUtility.systemCopyBuffer = "http://127.0.0.1:" + host.Port + "/";
                        Toast(McpLoc.Tr("toast.healthCopied"));
                    }
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(McpLoc.Tr("btn.openRegistry")))
                {
                    Directory.CreateDirectory(PortRegistry.RegistryDir);
                    EditorUtility.RevealInFinder(PortRegistry.RegistryDir);
                }
                if (GUILayout.Button(McpLoc.Tr("btn.openDocs")))
                {
                    Application.OpenURL("https://github.com/TunaSync-Studio/UnityMCP-VCC");
                }
            }
        }

        private void DrawSetup()
        {
            Section(McpLoc.Tr("section.setup"));
            using (new EditorGUILayout.VerticalScope("HelpBox"))
            {
                string[] labels = {
                    McpUiModel.PresetLabel(McpClientPreset.Codex),
                    McpUiModel.PresetLabel(McpClientPreset.Claude),
                    McpUiModel.PresetLabel(McpClientPreset.Cursor),
                    McpUiModel.PresetLabel(McpClientPreset.GenericJson)
                };
                _preset = (McpClientPreset)GUILayout.SelectionGrid((int)_preset, labels, 2);
                string config = McpUiModel.ConfigText(_preset);
                EditorGUILayout.SelectableLabel(config, EditorStyles.textArea,
                    GUILayout.MinHeight((config.Split('\n').Length + 1) * EditorGUIUtility.singleLineHeight));
                EditorGUILayout.LabelField(McpUiModel.ConfigHint(_preset), EditorStyles.wordWrappedMiniLabel);
                if (GUILayout.Button(McpLoc.Tr("btn.copySetup") + " — " + McpUiModel.PresetLabel(_preset)))
                {
                    EditorGUIUtility.systemCopyBuffer = config;
                    Toast(McpLoc.Tr("toast.mcpConfigCopied"));
                }
            }
        }

        private void DrawUploads()
        {
            Section(McpLoc.Tr("section.upload"));
            UploadArmSnapshot arm = McpUiModel.ReadUploadArm();
            UploadChat chat = UploadChat.Read(arm.Path);
            if (chat != null) DrawUploadChat(arm.Path, chat);
            // With the chat on, no press is needed, but one that was made still counts.
            if (chat == null || arm.Exists || arm.LockLeft) DrawUploadArm(arm);
            if (chat == null && GUILayout.Button(McpLoc.Tr("btn.chatOn"), GUILayout.Height(25f)))
            {
                SwitchChatOn(arm.Path);
            }
            if (_uploads.Count == 0) return;
            EditorGUILayout.LabelField(McpLoc.Tr("upload.last"), EditorStyles.miniBoldLabel);
            foreach (JObject upload in _uploads) EditorGUILayout.LabelField(McpUiModel.UploadLine(upload), _wrapped);
        }

        private void DrawUploadChat(string armFile, UploadChat chat)
        {
            // Null in a project without the SDK, where nothing can be uploaded anyway.
            string agreement = VrcCopyright.Text;
            bool asks = agreement != null && chat.Agreement != agreement;
            EditorGUILayout.HelpBox(
                string.Format(McpLoc.Tr("upload.chat"), McpUiModel.LocalTime(chat.Since, "yyyy-MM-dd")) + "\n" +
                McpLoc.Tr("upload.chatExplain") + (asks ? "\n" + McpLoc.Tr("upload.chatAsks") : ""), MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (asks && GUILayout.Button(McpLoc.Tr("btn.chatAgreement"), GUILayout.Height(25f)))
                {
                    SwitchChatOn(armFile);
                }
                if (GUILayout.Button(McpLoc.Tr("btn.chatOff"), GUILayout.Height(25f)))
                {
                    UploadChat.SwitchOff(armFile);
                    Toast(McpLoc.Tr("toast.chatOff"));
                }
            }
        }

        private void SwitchChatOn(string armFile)
        {
            string agreement = VrcCopyright.Text;
            string question = McpLoc.Tr("dialog.chatOn");
            List<string> parts = agreement == null
                ? McpUiModel.DialogParts(McpUiModel.DialogBytes, question)
                : McpUiModel.DialogParts(McpUiModel.DialogBytes, question,
                    string.Format(McpLoc.Tr("dialog.chatAgreement"), agreement));
            for (int i = 1; i <= parts.Count; i++)
            {
                string page = parts.Count == 1 ? "" : "\n\n(" + i + "/" + parts.Count + ")";
                if (!EditorUtility.DisplayDialog("VRC Upload Safety Gate", parts[i - 1] + page,
                    McpLoc.Tr(i == parts.Count ? "btn.switchOn" : "btn.next"), McpLoc.Tr("btn.notNow"))) return;
            }
            UploadChat.SwitchOnHumanOnly(armFile, agreement);
            Toast(McpLoc.Tr("toast.chatOn"));
        }

        private void DrawUploadArm(UploadArmSnapshot arm)
        {
            MessageType type = (arm.Exists && !arm.Expired) || arm.LockLeft ? MessageType.Warning : MessageType.Info;
            string state = !arm.Exists ? McpLoc.Tr("upload.disarmed")
                : arm.Expired ? McpLoc.Tr("upload.expired")
                : string.Format(McpLoc.Tr("upload.armed"),
                    Math.Max(1, (int)Math.Ceiling(arm.Remaining.TotalMinutes)));
            string text = state + "\n" + McpLoc.Tr("upload.file") + ": " + arm.DisplayPath + "\n" +
                McpLoc.Tr("upload.explain");
            if (arm.LockLeft) text += "\n" + McpLoc.Tr("upload.lockLeft");
            EditorGUILayout.HelpBox(text, type);
            // The lifetime the vrc.upload claim enforces (UNITY_MCP_ARM_TTL_MIN, default 30).
            string ttl = arm.TtlMinutes.ToString("0.##", CultureInfo.InvariantCulture);
            string armLabel = string.Format(McpLoc.Tr("btn.armUpload"), ttl);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(arm.Exists && !arm.Expired))
                {
                    if (GUILayout.Button(armLabel, GUILayout.Height(25f)) &&
                        EditorUtility.DisplayDialog("VRC Upload Safety Gate",
                            string.Format(McpLoc.Tr("dialog.armUpload"), ttl), armLabel, McpLoc.Tr("btn.keep")))
                    {
                        McpUiModel.ArmUploadHumanOnly();
                        Toast(string.Format(McpLoc.Tr("toast.uploadArmed"), ttl));
                    }
                }
                // Also enabled for a lone leftover claim lock, so it can be cleared.
                using (new EditorGUI.DisabledScope(!arm.Exists && !arm.LockLeft))
                {
                    if (GUILayout.Button(McpLoc.Tr("btn.disarmUpload"), GUILayout.Height(25f)))
                    {
                        McpUiModel.DisarmUpload();
                        Toast(McpLoc.Tr("toast.uploadDisarmed"));
                    }
                }
            }
        }

        private void Section(string text)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(text, _section);
        }

        private void Row(string label, string value)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(label, GUILayout.Width(112f));
                EditorGUILayout.LabelField(value ?? "—", _wrapped);
            }
        }

        private void Toast(string message)
        {
            _toast = message;
            _toastUntil = EditorApplication.timeSinceStartup + 4.0;
            Repaint();
        }

        private static string Shorten(string value)
        {
            if (string.IsNullOrEmpty(value)) return "?";
            return value.Length > 13 ? value.Substring(0, 13) + "…" : value;
        }

        private static string AgoLabel(DateTime utc)
        {
            if (utc == default(DateTime)) return McpLoc.Tr("label.none");
            TimeSpan ago = DateTime.UtcNow - utc;
            if (ago.TotalSeconds < 5) return "now";
            if (ago.TotalSeconds < 90) return (int)ago.TotalSeconds + "s ago";
            if (ago.TotalMinutes < 90) return (int)ago.TotalMinutes + "m ago";
            return (int)ago.TotalHours + "h ago";
        }

        private static string AgoIso(string iso)
        {
            DateTime value;
            return DateTime.TryParse(iso, out value) ? AgoLabel(value.ToUniversalTime()) : iso;
        }
    }
}
