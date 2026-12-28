// What was uploaded to VRChat from this PC through vrc.upload, by whose permission: a
// file next to the arm with one line of JSON per upload, for all projects of this user
// of the PC. It stays on the PC, and the user may delete it at any time.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using Newtonsoft.Json.Linq;

namespace TunaSync.UnityMCP.Editor
{
    internal static class UploadHistory
    {
        internal const int Kept = 200;
        /// <summary>The state of an upload that broke off when VRChat may have it already.</summary>
        internal const string Unknown = "unknown";

        internal static string FileFor(string armFile) => armFile + ".history";

        /// <summary>
        /// Adds an upload, or adds to the line of the same job. Null, or why the file could
        /// not be written.
        /// </summary>
        internal static string Put(string armFile, JObject entry)
        {
            string file = FileFor(armFile);
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    // Shared with nobody meanwhile: all editors on this PC write here.
                    using (FileStream stream = new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                    {
                        List<JObject> all = Parse(new StreamReader(stream).ReadToEnd());
                        JObject known = all.Find(e => (string)e["job"] == (string)entry["job"]);
                        if (known != null) known.Merge(entry);
                        else all.Add(entry);
                        if (all.Count > Kept) all.RemoveRange(0, all.Count - Kept);
                        StringBuilder text = new StringBuilder();
                        foreach (JObject line in all) text.Append(Protocol.Serialize(line)).Append('\n');
                        byte[] bytes = Encoding.UTF8.GetBytes(text.ToString());
                        stream.SetLength(0);
                        stream.Position = 0;
                        stream.Write(bytes, 0, bytes.Length);
                    }
                    return null;
                }
                catch (IOException) when (attempt < 20)
                {
                    Thread.Sleep(50); // another editor has it open
                }
                catch (Exception ex)
                {
                    return ex.GetType().Name + ": " + ex.Message;
                }
            }
        }

        /// <summary>The oldest upload first. Empty when there is no file or it cannot be read.</summary>
        internal static List<JObject> Read(string armFile)
        {
            try
            {
                string file = FileFor(armFile);
                if (!File.Exists(file)) return new List<JObject>();
                using (FileStream stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    List<JObject> all = Parse(new StreamReader(stream).ReadToEnd());
                    foreach (JObject entry in all)
                    {
                        // A Unity that is gone could not write any more how it ended.
                        if ((string)entry["state"] == "started" && !StillRuns(entry["pid"])) entry["state"] = Unknown;
                    }
                    return all;
                }
            }
            catch (Exception) { return new List<JObject>(); }
        }

        private static bool StillRuns(JToken pid)
        {
            try
            {
                using (Process own = Process.GetCurrentProcess())
                {
                    if ((int)pid == own.Id) return true;
                    using (Process other = Process.GetProcessById((int)pid)) return other.ProcessName == own.ProcessName;
                }
            }
            catch (Exception) { return false; } // no such process
        }

        /// <summary>
        /// The last upload of this content that VRChat has, or may have, as far as this PC
        /// knows. Null when there is none. Without a platform: for any.
        /// </summary>
        internal static JObject Last(string armFile, string contentId, string platform = null)
        {
            if (string.IsNullOrEmpty(contentId)) return null;
            return Read(armFile).FindLast(e =>
                (string)e["id"] == contentId && (platform == null || (string)e["platform"] == platform) &&
                ((string)e["state"] == "uploaded" || (string)e["state"] == Unknown));
        }

        /// <summary>
        /// The upload that gave VRChat the present state of this content, as far as this PC
        /// knows, when it came from another project folder or scene; else null.
        /// </summary>
        internal static string FromElsewhere(string armFile, string contentId, string project, string scene)
        {
            JObject last = Last(armFile, contentId);
            if (last == null) return null;
            string from = (string)last["project"];
            string fromScene = (string)last["scene"];
            if (from == project && fromScene == scene) return null;
            return "this PC " + ((string)last["state"] == Unknown ? "may have uploaded " : "uploaded ") + contentId +
                " last from another place: " + from + ", scene " + fromScene +
                " (" + last["at"] + "). An upload from here replaces that state: make sure the user means this one";
        }

        private static List<JObject> Parse(string text)
        {
            List<JObject> all = new List<JObject>();
            foreach (string line in text.Split('\n'))
            {
                try
                {
                    JObject entry = Protocol.Deserialize<JObject>(line);
                    if (entry != null) all.Add(entry);
                }
                catch (Exception) { } // a damaged line is left out
            }
            return all;
        }
    }
}
