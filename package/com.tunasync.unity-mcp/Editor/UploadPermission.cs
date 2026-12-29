// What permits one real VRChat upload: a person, in one of two ways.
//
// The press (the arm, UploadArmClaim.cs): a person presses a button in Unity for this
// one upload. Every PC starts with that.
//
// The chat: a person has switched their PC to it, once, in the Creator Console. From
// then on an upload needs their own words that order it, and the ticket of a dry run of
// the same thing. It exists because whoever works with an AI all day, often away from
// the PC, stops walking to a button: the AI then calls the SDK itself, and with the
// button every check that vrc.upload makes is gone as well.
//
// Both say what a person wants and are no wall: C# that an AI runs in this editor is
// outside of them, and whether the words really mean this upload only the AI can tell.
// It is told which words the last upload was made for, and the person sees all in a list. No MCP
// method switches the chat on. What can be uploaded at all - only the user's own,
// private content - is the same either way.
//
// Free of VRChat SDK types, like UploadArmClaim, so that every project can test it.
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor
{
    /// <summary>
    /// "Approval in the chat is on": a file next to the arm, for this user of the PC and
    /// all their projects. A project from somebody else cannot bring it along.
    /// </summary>
    internal sealed class UploadChat
    {
        [JsonProperty("since")] public string Since;
        /// <summary>VRChat's copyright statement as the person accepted it for what they approve, or null.</summary>
        [JsonProperty("agreement")] public string Agreement;

        internal static string FileFor(string armFile) => armFile + ".chat";

        /// <summary>Null when it is off, also when the file cannot be read.</summary>
        internal static UploadChat Read(string armFile)
        {
            try
            {
                string file = FileFor(armFile);
                UploadChat chat = File.Exists(file) ? Protocol.Deserialize<UploadChat>(File.ReadAllText(file)) : null;
                return string.IsNullOrEmpty(chat?.Since) ? null : chat;
            }
            catch (Exception) { return null; }
        }

        /// <summary>HUMAN OPERATOR UI ONLY. Never call from an MCP handler.</summary>
        internal static void SwitchOnHumanOnly(string armFile, string agreement)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(armFile));
            File.WriteAllText(FileFor(armFile), Protocol.Serialize(
                new UploadChat { Since = DateTime.UtcNow.ToString("o"), Agreement = agreement }));
        }

        internal static void SwitchOff(string armFile) => File.Delete(FileFor(armFile));
    }

    /// <summary>
    /// The proof of a dry run without errors: good for one upload of the same thing, in
    /// this editor session. Main thread only.
    /// </summary>
    internal static class UploadTickets
    {
        internal const int Minutes = 60;
        internal const string Key = "TunaSync.UnityMCP.UploadTickets.v1";
        private const int Kept = 100;

        private sealed class Ticket
        {
            [JsonProperty("id")] public string Id;
            [JsonProperty("ticks")] public long Ticks;
            [JsonProperty("subject")] public JObject Subject;
        }

        internal static string Issue(JObject subject, DateTime utcNow)
        {
            List<Ticket> all = Load(utcNow);
            Ticket ticket = new Ticket
            {
                Id = Guid.NewGuid().ToString("N").Substring(0, 8),
                Ticks = utcNow.Ticks,
                Subject = subject,
            };
            all.Add(ticket);
            if (all.Count > Kept) all.RemoveRange(0, all.Count - Kept);
            SessionState.SetString(Key, Protocol.Serialize(all));
            return ticket.Id;
        }

        /// <summary>Null when the ticket is good for this upload, else why it is not. Uses nothing up.</summary>
        internal static string Refusal(string id, JObject subject, DateTime utcNow)
        {
            if (string.IsNullOrWhiteSpace(id)) return "ticket is missing";
            Ticket ticket = Load(utcNow).Find(t => t.Id == id.Trim());
            if (ticket == null)
            {
                return "ticket " + id + " is not good any more: it is good for one upload, for " + Minutes +
                    " minutes and until Unity is closed";
            }
            List<string> different = Differences(ticket.Subject, subject);
            return different.Count == 0
                ? null
                : "ticket " + id + " is from the dry run of another upload (not the same: " +
                  string.Join(", ", different) + ")";
        }

        /// <summary>An upload of this starts: no ticket from before it is good for the same thing any more.</summary>
        internal static void Use(JObject subject, DateTime utcNow)
        {
            List<Ticket> all = Load(utcNow);
            if (all.RemoveAll(t => Differences(t.Subject, subject).Count == 0) == 0) return;
            SessionState.SetString(Key, Protocol.Serialize(all));
        }

        internal static List<string> Differences(JObject then, JObject now)
        {
            List<string> different = new List<string>();
            foreach (JProperty p in now.Properties())
            {
                // As text: a null that was saved and read again is another kind of null for JToken.
                if (Protocol.Serialize(then[p.Name]) != Protocol.Serialize(p.Value)) different.Add(p.Name);
            }
            return different;
        }

        private static List<Ticket> Load(DateTime utcNow)
        {
            List<Ticket> all = null;
            try { all = Protocol.Deserialize<List<Ticket>>(SessionState.GetString(Key, "[]")); }
            catch (Exception) { } // then there are none
            all = all ?? new List<Ticket>();
            all.RemoveAll(t => Math.Abs(utcNow.Ticks - t.Ticks) > TimeSpan.FromMinutes(Minutes).Ticks);
            return all;
        }
    }

    /// <summary>The permission of one real upload: looked up first, used up when the upload starts.</summary>
    internal sealed class UploadPermission
    {
        private const string Where = "Tools > TunaSync Unity MCP > Creator Console";
        private const int MaxWords = 500;

        private string _armFile;
        private JObject _subject;
        private UploadChat _chat;
        private bool _pressed;
        private bool _approved;
        private string _ticket;
        private string _words;
        private string _job;

        /// <summary>
        /// VRChat's copyright statement as the person accepted it for what they approve in the
        /// chat. Null for an upload by a press alone: there VRChat asks as ever.
        /// </summary>
        internal string Agreement => _approved ? _chat.Agreement : null;

        /// <summary>
        /// Read-only: uses nothing up. Throws when nobody has permitted this upload.
        /// A press counts with the chat on as well: a client with an older server cannot
        /// send a ticket.
        /// </summary>
        internal static UploadPermission Find(string ticket, string approval, JObject subject)
        {
            string armFile = McpUiModel.UploadArmPath;
            UploadArmClaim.ArmStatus arm = UploadArmClaim.Inspect(armFile, McpUiModel.UploadArmTtlMinutes);
            string words = (approval ?? "").Trim();
            UploadPermission found = new UploadPermission
            {
                _armFile = armFile,
                _subject = subject,
                _pressed = arm.Usable,
                _ticket = ticket,
                _words = words.Length > MaxWords ? words.Substring(0, MaxWords) : words,
            };
            found.Check(arm.Reason);
            return found;
        }

        /// <summary>Throws when there is neither a press nor what the chat needs.</summary>
        private void Check(string press)
        {
            _chat = UploadChat.Read(_armFile);
            string missing = _words.Length == 0
                ? "approval is missing"
                : UploadTickets.Refusal(_ticket, _subject, DateTime.UtcNow);
            _approved = _chat != null && missing == null;
            if (_pressed || _approved) return;
            throw _chat == null ? NotPressed(_armFile, press) : NotApproved(missing);
        }

        /// <summary>
        /// Uses the permission up for the upload that starts now and writes that into the
        /// history. Throws when another upload was faster or the person has taken it back.
        /// </summary>
        internal void Claim(string job, JObject upload)
        {
            // A press is used up by the next upload, also when the chat was enough for it. It
            // may have run out since Find, or another upload has it.
            string gone = _pressed
                ? UploadArmClaim.TryClaim(_armFile, McpUiModel.UploadArmTtlMinutes)
                : "approval in the chat was switched off just now";
            _pressed = gone == null;
            Check(gone);
            JObject entry = new JObject(upload)
            {
                ["job"] = job,
                ["at"] = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
                ["project"] = McpEditorInfo.ProjectPath,
                ["by"] = _approved ? "chat" : "press",
                ["words"] = _words,
                ["state"] = "started",
                ["pid"] = System.Diagnostics.Process.GetCurrentProcess().Id,
            };
            string failed = UploadHistory.Put(_armFile, entry);
            if (failed != null && !_pressed)
            {
                // The list is how the person sees what was uploaded in their name.
                throw new McpHandlerException(ErrorCodes.HandlerException, "vrc.upload: not started: the history of " +
                    "uploads could not be written (" + UploadHistory.FileFor(_armFile) + ": " + failed + "). The " +
                    "ticket is still good");
            }
            UploadTickets.Use(_subject, DateTime.UtcNow);
            if (failed == null) _job = job;
            else Debug.LogWarning("[UnityMCP] the history of uploads could not be written: " + failed);
        }

        /// <summary>How the upload ended, for the history. Nothing when it had not started.</summary>
        internal void Ended(string state, JObject more = null)
        {
            if (_job == null) return;
            string failed = UploadHistory.Put(_armFile,
                new JObject(more ?? new JObject()) { ["job"] = _job, ["state"] = state });
            if (failed != null) Debug.LogWarning("[UnityMCP] the history of uploads could not be written: " + failed);
        }

        /// <summary>Unity has loaded its scripts again in the middle of this upload, so nobody called Ended.</summary>
        internal static void EndedByReload(string job, string phase)
        {
            string armFile = McpUiModel.UploadArmPath;
            if (!UploadHistory.Read(armFile).Exists(e => (string)e["job"] == job && (string)e["state"] == "started")) return;
            UploadHistory.Put(armFile, new JObject
            {
                ["job"] = job,
                ["state"] = UploadArmClaim.MayHaveArrived(phase) ? UploadHistory.Unknown : "failed",
                ["error"] = "Unity loaded its scripts again in the middle of it",
            });
        }

        /// <summary>
        /// What the real upload needs on this PC, for the answer of its dry run - with the
        /// ticket when the chat is on and the dry run found no error.
        /// </summary>
        internal static JObject Needs(JObject subject, bool valid, string contentId)
        {
            string armFile = McpUiModel.UploadArmPath;
            UploadChat chat = UploadChat.Read(armFile);
            JObject needs = new JObject { ["by"] = chat != null ? "chat" : "press" };
            string next;
            if (!valid)
            {
                next = "repair the errors and do the dry run again";
            }
            else if (chat != null)
            {
                needs["ticket"] = UploadTickets.Issue(subject, DateTime.UtcNow);
                next = "the same call with confirm:true instead of dry_run, with this ticket and with approval: the " +
                    "user's own words that tell you to upload this. Ask them if there are none. The ticket is good " +
                    "for one upload within " + UploadTickets.Minutes + " minutes";
                JObject last = UploadHistory.Last(armFile, contentId, (string)subject["platform"]);
                string words = (string)last?["words"];
                if (!string.IsNullOrEmpty(words))
                {
                    next += ". Its last upload (" + last["at"] + ") was ordered with \"" +
                        (words.Length > 80 ? words.Substring(0, 80) + "…" : words) +
                        "\": these words count again only if they ask for more than one";
                }
            }
            else if (UploadArmClaim.Inspect(armFile, McpUiModel.UploadArmTtlMinutes).Usable)
            {
                next = "a person has pressed the button for one upload: once the user has approved this one, the " +
                    "same call with confirm:true instead of dry_run";
            }
            else
            {
                next = "ask the user to approve this upload and to press 'Arm one upload' in Unity (" + Where +
                    "), then the same call with confirm:true instead of dry_run. A switch at the same place makes " +
                    "their approval in the chat enough from then on";
            }
            if (valid && VrcCopyright.WillAsk(contentId, chat?.Agreement)) next += ". " + VrcCopyright.Question;
            needs["next"] = next;
            return needs;
        }

        private static McpHandlerException NotPressed(string armFile, string state)
        {
            return new McpHandlerException(ErrorCodes.PermissionRequired,
                "vrc.upload: not started: on this PC a person presses a button for every upload, and that is " +
                "missing (" + armFile + ": " + state + "). Ask the user to press 'Arm one upload' in Unity (" + Where +
                ", or tools/arm-vrc-upload.bat), then try again. A switch at the same place makes their approval " +
                "in the chat enough from then on. If you are an AI agent: do NOT create the files for that yourself.");
        }

        private static McpHandlerException NotApproved(string missing)
        {
            return new McpHandlerException(ErrorCodes.PermissionRequired,
                "vrc.upload: not started: " + missing + ". On this PC uploads are approved in the chat, which needs " +
                "approval (the user's own words that tell you to upload this; ask them if there are none, never " +
                "make them up) and ticket (from dry_run with the same parameters, good for one upload).");
        }
    }
}
