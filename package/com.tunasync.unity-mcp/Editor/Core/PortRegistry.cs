// Discovery registry per PROTOCOL.md:
//   %LOCALAPPDATA%\UnityMCP\registry\<fnv1a32-hex8>.json
// Written atomically (temp file + File.Replace, Copy+Delete fallback),
// mtime-touched every 60 s (pump-driven), deleted on quit, NOT deleted on
// domain reload. Startup sweeps sibling entries whose pid is dead.
using System;
using System.IO;
using System.Text;
using System.Threading;
using Newtonsoft.Json.Linq;
using Debug = UnityEngine.Debug;
using Process = System.Diagnostics.Process;

namespace TunaSync.UnityMCP.Editor
{
    internal static class PortRegistry
    {
        private static readonly long TouchIntervalTicks = 60L * TimeSpan.TicksPerSecond;

        private static string _filePath;
        private static string _cachedJson;
        private static long _lastTouchUtcTicks;
        private static bool _tickerAdded;
        private static bool _active;
        private static bool _published;

        public static string RegistryDir
        {
            get
            {
                // F-4 (2.6.1): honor the same UNITY_MCP_REGISTRY_DIR override the
                // Node server has, so both sides can agree on one directory on
                // POSIX (where SpecialFolder.LocalApplicationData diverges from
                // the server's LOCALAPPDATA fallback).
                string overrideDir = Environment.GetEnvironmentVariable("UNITY_MCP_REGISTRY_DIR");
                if (!string.IsNullOrEmpty(overrideDir)) return overrideDir;
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "UnityMCP", "registry");
            }
        }

        public static string FilePath => _filePath;

        /// <summary>
        /// Main thread (Bootstrap, after TcpHost bound). Builds the entry from
        /// the cached editor info, then writes + sweeps on a background thread.
        /// </summary>
        public static void Start(int port, string token)
        {
            RegistryEntry entry = new RegistryEntry
            {
                Port = port,
                ProjectPath = McpEditorInfo.ProjectPath,
                ProjectName = McpEditorInfo.ProjectName,
                Pid = McpEditorInfo.Pid,
                UnityVersion = McpEditorInfo.UnityVersion,
                PluginVersion = McpEditorInfo.PluginVersion,
                StartedAt = McpEditorInfo.StartedAtIso,
                Token = token, // same-user auth: file is user-ACL'd
            };
            _cachedJson = Protocol.Serialize(entry);
            _filePath = Path.Combine(RegistryDir, Protocol.RegistryFileName(McpEditorInfo.ProjectPath));
            _lastTouchUtcTicks = DateTime.UtcNow.Ticks;
            _active = true;

            // The entry is small and must exist before a freshly-started
            // listener is advertised as ready.  Write it synchronously, then
            // sweep unrelated dead entries in the background.
            _published = false;
            try { Refresh(_filePath, _cachedJson, ref _published); }
            catch (Exception ex) { Debug.LogError("[UnityMCP] Could not register this editor. Retrying in 60 seconds. " + ex.Message); }

            Thread t = new Thread(() => SweepDeadSiblings(RegistryDir, _filePath))
            {
                IsBackground = true,
                Name = "UnityMCP-RegistrySweep",
            };
            t.Start();

            if (!_tickerAdded)
            {
                _tickerAdded = true;
                MainThreadPump.AddTicker(Tick);
            }
        }

        /// <summary>Editor quit: remove our entry. Main thread; fast.</summary>
        public static void DeleteNow()
        {
            _active = false;
            if (_filePath == null) return;
            try
            {
                if (File.Exists(_filePath)) File.Delete(_filePath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[UnityMCP] registry delete failed: " + ex.Message);
            }
        }

        // Pump tick (main thread): touch mtime every 60 s; re-create if swept.
        private static void Tick()
        {
            if (!_active || _filePath == null || _cachedJson == null) return;
            long now = DateTime.UtcNow.Ticks;
            if (now - _lastTouchUtcTicks < TouchIntervalTicks) return;
            _lastTouchUtcTicks = now;
            try
            {
                Refresh(_filePath, _cachedJson, ref _published);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[UnityMCP] registry touch failed: " + ex.Message);
            }
        }

        internal static void Refresh(string file, string json, ref bool published)
        {
            // Until this listener has published its port and token, an existing file
            // may still describe the last editor that had this project open.
            if (published && File.Exists(file)) File.SetLastWriteTimeUtc(file, DateTime.UtcNow);
            else
            {
                published = false;
                WriteAtomic(file, json);
                published = true;
            }
        }

        private static void WriteAtomic(string file, string json)
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(file));
            Directory.CreateDirectory(dir);
            // H-1: the entry embeds the connection token.
            SecretFiles.Harden(dir, isDirectory: true);
            SecretFiles.WarnIfRelocated(dir, "UNITY_MCP_REGISTRY_DIR");
            string tmp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(tmp, json, new UTF8Encoding(false));
                try
                {
                    if (File.Exists(file)) File.Replace(tmp, file, null);
                    else File.Move(tmp, file);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // Replace/Move raced or is unsupported on this volume.
                    File.Copy(tmp, file, true);
                }
            }
            finally { TryDelete(tmp); }
            SecretFiles.Harden(file);
        }

        internal static void SweepDeadSiblings(string directory, string ownPath)
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(directory, "????????.json");
            }
            catch
            {
                return;
            }

            string own = Path.GetFileName(ownPath);
            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                try
                {
                    string name = Path.GetFileName(file);
                    if (string.Equals(name, own, StringComparison.OrdinalIgnoreCase)) continue;
                    // The override may point at a directory shared with unrelated files.
                    int pid = ReadPid(file, out JObject entry);
                    if (pid <= 0 || entry["pid"].Type != JTokenType.Integer ||
                        entry["schemaVersion"]?.Type != JTokenType.Integer ||
                        (int)entry["schemaVersion"] != Protocol.RegistrySchemaVersion ||
                        entry["port"]?.Type != JTokenType.Integer || (int)entry["port"] < 1 || (int)entry["port"] > 65535 ||
                        entry["projectName"]?.Type != JTokenType.String ||
                        entry["projectPath"]?.Type != JTokenType.String) continue;
                    string project = (string)entry["projectPath"];
                    if (!Path.IsPathRooted(project) || name != Protocol.RegistryFileName(project)) continue;
                    if (!IsProcessAlive(pid)) File.Delete(file);
                }
                catch
                {
                    // Ignore per-file failures (racing editors sweeping concurrently).
                }
            }
        }

        // A sibling editor touching (SetLastWriteTimeUtc) or copy-writing its
        // entry holds the file open: reading it then fails with a sharing
        // violation. That used to map to -1 and delete a LIVE editor's entry
        // (undiscoverable until its next 60 s touch).
        internal const int PidUnreadable = int.MinValue;

        internal static int ReadPid(string file) => ReadPid(file, out _);

        private static int ReadPid(string file, out JObject entry)
        {
            entry = null;
            string json;
            try
            {
                json = File.ReadAllText(file);
            }
            catch (IOException)
            {
                return PidUnreadable;
            }
            catch (UnauthorizedAccessException)
            {
                return PidUnreadable;
            }
            try
            {
                entry = JObject.Parse(json);
                JToken pid = entry["pid"];
                return pid != null ? pid.Value<int>() : -1;
            }
            catch
            {
                return -1; // malformed: leave it alone
            }
        }

        private static bool IsProcessAlive(int pid)
        {
            try
            {
                using (Process p = Process.GetProcessById(pid))
                {
                    return !p.HasExited;
                }
            }
            catch (ArgumentException)
            {
                return false; // no such process
            }
            catch
            {
                return true; // access denied etc: assume alive, do not delete
            }
        }

        private static void TryDelete(string path)
        {
            try { File.Delete(path); } catch { }
        }
    }
}
