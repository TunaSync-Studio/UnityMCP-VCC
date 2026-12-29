// Pure/read-mostly helpers for McpStatusWindow.  Nothing in this file is
// exposed as an MCP method.  The upload-arm write is called only from an
// explicit human click in the Unity editor UI.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace TunaSync.UnityMCP.Editor
{
    internal enum McpClientPreset
    {
        Codex = 0,
        Claude = 1,
        Cursor = 2,
        GenericJson = 3,
    }

    internal sealed class UploadArmSnapshot
    {
        public bool Exists;
        public bool Expired;
        public TimeSpan Remaining;
        public string Path;
        /// <summary>Path for display, the home folder shortened to "~".</summary>
        public string DisplayPath;
        public double TtlMinutes;
        /// <summary>A claim lock left behind by a crashed editor (refuses every claim).</summary>
        public bool LockLeft;
    }

    internal static class McpUiModel
    {
        /// <summary>Default arm lifetime; UNITY_MCP_ARM_TTL_MIN overrides it (UploadArmTtlMinutes).</summary>
        internal static readonly TimeSpan UploadArmTtl = TimeSpan.FromMinutes(30);

        /// <summary>
        /// How much text a dialog can hold, in bytes of UTF-8. Unity 6 cuts it after 512 and
        /// writes the rest only into its log.
        /// </summary>
#if UNITY_6000_0_OR_NEWER
        internal const int DialogBytes = 480;
#else
        internal const int DialogBytes = int.MaxValue;
#endif

        internal static string DefaultUploadArmPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "UnityMCP", "arm", "vrc-upload.arm");

        /// <summary>
        /// The arm file this editor uses - for the Creator Console AND for
        /// vrc.upload's claim, so arming, the status shown and the gate can
        /// never disagree. UNITY_MCP_ARM_FILE names another one. The switch for
        /// approval in the chat and the history of uploads lie next to it.
        /// </summary>
        internal static string UploadArmPath => UploadArmClaim.ResolveArmFile(
            Environment.GetEnvironmentVariable("UNITY_MCP_ARM_FILE"), DefaultUploadArmPath);

        /// <summary>The arm lifetime in minutes, honoring UNITY_MCP_ARM_TTL_MIN.</summary>
        internal static double UploadArmTtlMinutes => UploadArmClaim.ResolveTtlMinutes(
            Environment.GetEnvironmentVariable("UNITY_MCP_ARM_TTL_MIN"), UploadArmTtl.TotalMinutes);

        internal static string PresetLabel(McpClientPreset preset)
        {
            switch (preset)
            {
                case McpClientPreset.Codex: return "Codex";
                case McpClientPreset.Claude: return "Claude Code";
                case McpClientPreset.Cursor: return "Cursor";
                default: return "Claude Desktop";
            }
        }

        internal static string ConfigText(McpClientPreset preset)
        {
            switch (preset)
            {
                case McpClientPreset.Codex:
                    return "codex mcp add unity-mcp -- npx -y tunasync-unity-mcp";
                case McpClientPreset.Claude:
                    return "claude mcp add --scope user unity-mcp -- npx -y tunasync-unity-mcp";
                case McpClientPreset.Cursor:
                    return "{\n  \"mcpServers\": {\n    \"unity-mcp\": {\n" +
                           "      \"type\": \"stdio\",\n" +
                           "      \"command\": \"npx\",\n" +
                           "      \"args\": [\"-y\", \"tunasync-unity-mcp\"]\n" +
                           "    }\n  }\n}\n";
                default:
                    return "{\n  \"mcpServers\": {\n    \"unity-mcp\": {\n" +
                           "      \"command\": \"npx\",\n" +
                           "      \"args\": [\"-y\", \"tunasync-unity-mcp\"]\n" +
                           "    }\n  }\n}\n";
            }
        }

        /// <summary>Where the text of ConfigText goes.</summary>
        internal static string ConfigHint(McpClientPreset preset)
        {
            switch (preset)
            {
                case McpClientPreset.Codex:
                case McpClientPreset.Claude:
                    return McpLoc.Tr("setup.command");
                case McpClientPreset.Cursor:
                    return string.Format(McpLoc.Tr("setup.file"), @"%USERPROFILE%\.cursor\mcp.json", "Cursor");
                default:
                    return string.Format(McpLoc.Tr("setup.file"),
                        @"%APPDATA%\Claude\claude_desktop_config.json", "Claude Desktop");
            }
        }

        // Hide just the name. A message can contain several paths, options and the reason for the error.
        private static readonly Regex UserName = new Regex(
            @"([a-z]:[\\/]Users[\\/]|(?<![\w.\\/\]])[\\/](?:Users|home)[\\/])(?:[^\\/:\r\n""']|'(?=\w))+",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // Match a known folder with either separator, not the start of a longer folder name.
        private static Regex Folder(string path)
        {
            string folder = (path ?? "").Replace('\\', '/').TrimEnd('/');
            if (folder.Length == 0) return null;
            return new Regex(Regex.Escape(folder).Replace("/", @"[\\/]") + @"(?=[\\/""':\r\n]|$)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        internal static string DiagnosticsJson()
            => DiagnosticsJson(CompileGate.LastDiagnostics ?? new Diagnostic[0]);

        internal static string DiagnosticsJson(Diagnostic[] diagnostics, string project = null, string home = null)
        {
            Regex projectFolder = Folder(project ?? McpEditorInfo.ProjectPath);
            Regex homeFolder = Folder(home ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
            JArray rows = new JArray();
            for (int i = 0; i < diagnostics.Length; i++)
            {
                Diagnostic d = diagnostics[i];
                string text = d.Text;
                if (text != null)
                {
                    if (projectFolder != null) text = projectFolder.Replace(text, "[project]");
                    if (homeFolder != null) text = homeFolder.Replace(text, "[home]");
                    text = UserName.Replace(text, "$1****");
                }
                rows.Add(new JObject
                {
                    ["file"] = ProjectRelativePath(d.File),
                    ["line"] = d.Line,
                    ["col"] = d.Col,
                    ["severity"] = d.Severity,
                    ["csCode"] = d.CsCode,
                    ["text"] = text,
                });
            }
            return new JObject
            {
                ["project"] = McpEditorInfo.ProjectName,
                ["unityVersion"] = McpEditorInfo.UnityVersion,
                ["pluginVersion"] = McpEditorInfo.PluginVersion,
                ["finishedAt"] = CompileGate.FinishedAtIso,
                ["errors"] = CompileGate.Errors,
                ["warnings"] = CompileGate.Warnings,
                ["truncated"] = CompileGate.Truncated,
                ["diagnostics"] = rows,
            }.ToString(Newtonsoft.Json.Formatting.Indented);
        }

        internal static UploadArmSnapshot ReadUploadArm()
        {
            string path = UploadArmPath;
            double ttlMinutes = UploadArmTtlMinutes;
            UploadArmSnapshot snapshot = new UploadArmSnapshot
            {
                Path = path,
                DisplayPath = HomeShortened(path),
                TtlMinutes = ttlMinutes,
            };
            try
            {
                snapshot.LockLeft = File.Exists(UploadArmClaim.LockPathFor(path));
                snapshot.Exists = File.Exists(path);
            }
            catch
            {
                // File.Exists does not throw; keep the defaults if anything does.
            }
            if (!snapshot.Exists) return snapshot;
            // Same rules as the claim (TTL, future-dated, unreadable): what the
            // Console shows as usable is exactly what the gate accepts.
            UploadArmClaim.ArmStatus status = UploadArmClaim.Inspect(path, ttlMinutes);
            snapshot.Expired = !status.Usable;
            snapshot.Remaining = status.Usable ? TimeSpan.FromMinutes(status.RemainingMinutes) : TimeSpan.Zero;
            return snapshot;
        }

        private static string HomeShortened(string path)
        {
            try
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(home) && !string.IsNullOrEmpty(path) &&
                    path.StartsWith(home, StringComparison.OrdinalIgnoreCase))
                {
                    return "~" + path.Substring(home.Length);
                }
            }
            catch
            {
            }
            return path;
        }

        /// <summary>HUMAN OPERATOR UI ONLY. Never call from an MCP handler.</summary>
        internal static void ArmUploadHumanOnly()
        {
            string path = UploadArmPath;
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            UploadArmClaim.ClearLeftoverLock(path);
            File.WriteAllText(path,
                "Human operator armed one VRC upload at " + DateTime.UtcNow.ToString("o") + "\n");
        }

        internal static void DisarmUpload()
        {
            string path = UploadArmPath;
            if (File.Exists(path)) File.Delete(path);
            UploadArmClaim.ClearLeftoverLock(path);
        }

        /// <summary>
        /// The text for one dialog, or for several after each other when it is too long for one.
        /// Each section then starts a new one, and what is still too long is cut after a sentence.
        /// </summary>
        internal static List<string> DialogParts(int bytes, params string[] sections)
        {
            string whole = string.Join("\n\n", sections);
            if (Encoding.UTF8.GetByteCount(whole) <= bytes) return new List<string> { whole };
            List<string> parts = new List<string>();
            foreach (string section in sections)
            {
                string rest = section;
                while (Encoding.UTF8.GetByteCount(rest) > bytes)
                {
                    int end = rest.Length;
                    while (Encoding.UTF8.GetByteCount(rest.Substring(0, end)) > bytes) end--;
                    int sentence = Math.Max(rest.LastIndexOfAny(new[] { '\n', '。' }, end - 1),
                        rest.LastIndexOf(". ", end - 1, StringComparison.Ordinal)) + 1;
                    if (sentence > 0) end = sentence;
                    parts.Add(rest.Substring(0, end).Trim());
                    rest = rest.Substring(end).Trim();
                }
                parts.Add(rest);
            }
            return parts;
        }

        /// <summary>An entry of UploadHistory for the Creator Console, on one line.</summary>
        internal static string UploadLine(JObject upload)
        {
            string platform = (string)upload["platform"];
            string words = ((string)upload["words"] ?? "").Replace('\r', ' ').Replace('\n', ' ');
            if (words.Length > 60) words = words.Substring(0, 60) + "…";
            return LocalTime((string)upload["at"], "yyyy-MM-dd HH:mm") + "  ·  " + upload["name"] +
                " (" + (platform == "StandaloneWindows64" ? "PC" : platform) + ")  ·  " +
                McpLoc.Tr("upload.state." + upload["state"]) +
                (upload["version"] != null ? " v" + upload["version"] : "") + "  ·  " +
                (words.Length > 0 ? "\"" + words + "\"" : McpLoc.Tr("upload.by." + upload["by"])) + "  ·  " +
                Path.GetFileName((string)upload["project"] ?? "");
        }

        /// <summary>A UTC time as it was written, in the time of this PC.</summary>
        internal static string LocalTime(string utc, string format)
        {
            DateTime time;
            return DateTime.TryParse(utc, CultureInfo.InvariantCulture, DateTimeStyles.None, out time)
                ? time.ToLocalTime().ToString(format, CultureInfo.InvariantCulture)
                : utc;
        }

        private static string ProjectRelativePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            string normalized = path.Replace('\\', '/');
            string root = (McpEditorInfo.ProjectPath ?? "").TrimEnd('/') + "/";
            if (root.Length > 1 && normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            {
                return normalized.Substring(root.Length);
            }
            // Do not copy arbitrary absolute machine paths to support bundles.
            return Path.GetFileName(normalized);
        }
    }
}
