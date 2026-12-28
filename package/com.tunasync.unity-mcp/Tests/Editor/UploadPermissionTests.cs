using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace TunaSync.UnityMCP.Editor.Tests
{
    // Who may start a real upload: a press in Unity, or - where a person has switched it on -
    // their words in the chat together with the ticket of a dry run. Everything here works on
    // a folder of its own, never on the files of whoever runs the tests.
    public sealed class UploadPermissionTests
    {
        private const string SdkSession = "VRCSdkControlPanel.CopyrightAgreement.ContentList";

        private string dir;
        private string arm;
        private string savedFile;
        private string savedTickets;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "UnityMCP-PermissionTests-" + Guid.NewGuid().ToString("N"));
            arm = Path.Combine(dir, "vrc-upload.arm");
            savedFile = Environment.GetEnvironmentVariable("UNITY_MCP_ARM_FILE");
            savedTickets = SessionState.GetString(UploadTickets.Key, null);
            Environment.SetEnvironmentVariable("UNITY_MCP_ARM_FILE", arm);
            SessionState.EraseString(UploadTickets.Key);
            Assert.AreEqual(arm, McpUiModel.UploadArmPath, "must not touch the real files");
        }

        [TearDown]
        public void TearDown()
        {
            Environment.SetEnvironmentVariable("UNITY_MCP_ARM_FILE", savedFile);
            if (savedTickets == null) SessionState.EraseString(UploadTickets.Key);
            else SessionState.SetString(UploadTickets.Key, savedTickets);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        private static JObject Subject(string id = "avtr_1", string scene = "Assets/A.unity")
            => new JObject { ["target"] = "avatar", ["scene"] = scene, ["id"] = id, ["thumbnail_path"] = null };

        private static string State(string armFile, string job)
            => (string)UploadHistory.Read(armFile).Find(e => (string)e["job"] == job)?["state"];

        private static JObject Upload(string id = "avtr_1")
            => new JObject { ["name"] = "Hat", ["id"] = id, ["scene"] = "Assets/A.unity", ["platform"] = "Android" };

        private static string Refused(TestDelegate call)
        {
            McpHandlerException refusal = Assert.Throws<McpHandlerException>(call);
            Assert.AreEqual("PERMISSION_REQUIRED", refusal.Error.Code);
            return refusal.Message;
        }

        [Test]
        public void NobodyIsPermittedByDefault()
        {
            string ticket = UploadTickets.Issue(Subject(), DateTime.UtcNow);
            StringAssert.Contains("Arm one upload", Refused(() => UploadPermission.Find(ticket, "upload it", Subject())));

            JObject needs = UploadPermission.Needs(Subject(), true, "avtr_1");
            Assert.AreEqual("press", (string)needs["by"]);
            Assert.IsNull(needs["ticket"]);
            StringAssert.Contains("press 'Arm one upload'", (string)needs["next"]);
            Assert.IsFalse(Directory.Exists(dir), "asking leaves nothing behind");
        }

        [Test]
        public void APressPermitsOneUpload()
        {
            McpUiModel.ArmUploadHumanOnly();
            StringAssert.Contains("has pressed the button", (string)UploadPermission.Needs(Subject(), true, "avtr_1")["next"]);

            UploadPermission permission = UploadPermission.Find(null, null, Subject());
            Assert.IsTrue(File.Exists(arm), "looking does not use it up");
            permission.Claim("job-1", Upload());
            Assert.IsFalse(File.Exists(arm));
            Refused(() => UploadPermission.Find(null, null, Subject()));

            permission.Ended("uploaded", new JObject { ["version"] = 3 });
            List<JObject> history = UploadHistory.Read(arm);
            Assert.AreEqual(1, history.Count);
            Assert.AreEqual("press uploaded 3 Hat", history[0]["by"] + " " + history[0]["state"] + " " +
                history[0]["version"] + " " + history[0]["name"]);
            Assert.AreEqual(McpEditorInfo.ProjectPath, (string)history[0]["project"]);
        }

        [Test]
        public void InTheChatWordsAndTicketPermitOneUpload()
        {
            UploadChat.SwitchOnHumanOnly(arm, null);
            JObject needs = UploadPermission.Needs(Subject(), true, "avtr_1");
            Assert.AreEqual("chat", (string)needs["by"]);
            string ticket = (string)needs["ticket"];

            StringAssert.Contains("approval is missing", Refused(() => UploadPermission.Find(ticket, " ", Subject())));
            StringAssert.Contains("ticket is missing", Refused(() => UploadPermission.Find(null, "upload it", Subject())));
            StringAssert.Contains("not good any more", Refused(() => UploadPermission.Find("abc", "upload it", Subject())));
            StringAssert.Contains("another upload (not the same: scene, id)",
                Refused(() => UploadPermission.Find(ticket, "upload it", Subject("avtr_2", "Assets/B.unity"))));

            string older = UploadTickets.Issue(Subject(), DateTime.UtcNow);
            string other = UploadTickets.Issue(Subject("avtr_2"), DateTime.UtcNow);
            UploadPermission permission = UploadPermission.Find(ticket, " upload it ", Subject());
            UploadPermission twin = UploadPermission.Find(ticket, "upload it", Subject());
            permission.Claim("job-1", Upload());
            StringAssert.Contains("not good any more", Refused(() => twin.Claim("job-2", Upload())));
            StringAssert.Contains("not good any more", Refused(() => UploadPermission.Find(ticket, "upload it", Subject())));
            StringAssert.Contains("not good any more", Refused(() => UploadPermission.Find(older, "upload it", Subject())));
            Assert.IsNull(UploadTickets.Refusal(other, Subject("avtr_2"), DateTime.UtcNow), "that of another avatar stays");

            List<JObject> history = UploadHistory.Read(arm);
            Assert.AreEqual(1, history.Count);
            Assert.AreEqual("chat started upload it", history[0]["by"] + " " + history[0]["state"] + " " + history[0]["words"]);
        }

        [Test]
        public void ADryRunWithErrorsGivesNoTicket()
        {
            UploadChat.SwitchOnHumanOnly(arm, null);
            JObject needs = UploadPermission.Needs(Subject(), false, "avtr_1");
            Assert.IsNull(needs["ticket"]);
            StringAssert.Contains("repair the errors", (string)needs["next"]);
        }

        [Test]
        public void ThePersonCanTakeItBackUntilTheUploadStarts()
        {
            UploadChat.SwitchOnHumanOnly(arm, null);
            string ticket = UploadTickets.Issue(Subject(), DateTime.UtcNow);
            UploadPermission permission = UploadPermission.Find(ticket, "upload it", Subject());
            UploadChat.SwitchOff(arm);
            StringAssert.Contains("switched off", Refused(() => permission.Claim("job-1", Upload())));
            permission.Ended("failed");
            Assert.AreEqual(0, UploadHistory.Read(arm).Count, "nothing had started");
        }

        [Test]
        public void APressCountsWithTheChatOnAsWell()
        {
            // A client with an older server sends neither words nor ticket.
            UploadChat.SwitchOnHumanOnly(arm, "text");
            McpUiModel.ArmUploadHumanOnly();
            UploadPermission permission = UploadPermission.Find(null, null, Subject());
            permission.Claim("job-1", Upload());
            Assert.AreEqual("press", (string)UploadHistory.Read(arm)[0]["by"]);
            Assert.IsNull(permission.Agreement, "the text was accepted for what is approved in the chat");

            // With the words and a ticket it is an upload by the chat, and no press is left over.
            McpUiModel.ArmUploadHumanOnly();
            permission = UploadPermission.Find(UploadTickets.Issue(Subject(), DateTime.UtcNow), "upload it", Subject());
            permission.Claim("job-2", Upload());
            Assert.AreEqual("chat", (string)UploadHistory.Read(arm)[1]["by"]);
            Assert.AreEqual("text", permission.Agreement);
            Assert.IsFalse(File.Exists(arm));
        }

        [Test]
        public void WhatWasSaidInTheChatCountsWhenThePressIsGone()
        {
            UploadChat.SwitchOnHumanOnly(arm, "text");
            McpUiModel.ArmUploadHumanOnly();
            string ticket = UploadTickets.Issue(Subject(), DateTime.UtcNow);
            UploadPermission permission = UploadPermission.Find(ticket, "upload it", Subject());
            UploadPermission silent = UploadPermission.Find(null, null, Subject());
            File.Delete(arm); // it ran out, or another upload has it
            StringAssert.Contains("approval is missing", Refused(() => silent.Claim("job-1", Upload())));
            permission.Claim("job-2", Upload());
            Assert.AreEqual("chat", (string)UploadHistory.Read(arm)[0]["by"]);
            Assert.AreEqual("text", permission.Agreement);

            // With the chat off, only the press counts.
            McpUiModel.ArmUploadHumanOnly();
            permission = UploadPermission.Find(UploadTickets.Issue(Subject(), DateTime.UtcNow), "upload it", Subject());
            File.Delete(arm);
            UploadChat.SwitchOff(arm);
            StringAssert.Contains("not found", Refused(() => permission.Claim("job-3", Upload())));
        }

        [Test]
        public void ADryRunNamesTheWordsOfTheLastUpload()
        {
            UploadChat.SwitchOnHumanOnly(arm, null);
            JObject android = Subject();
            android["platform"] = "Android";
            JObject needs = UploadPermission.Needs(android, true, "avtr_1");
            StringAssert.DoesNotContain("was ordered with", (string)needs["next"]);
            UploadPermission permission = UploadPermission.Find((string)needs["ticket"], "please upload the hat", android);
            permission.Claim("job-1", Upload());
            permission.Ended("failed");
            StringAssert.DoesNotContain("was ordered with", (string)UploadPermission.Needs(android, true, "avtr_1")["next"],
                "what did not arrive has not been done yet");
            permission.Ended("uploaded");
            StringAssert.Contains("was ordered with \"please upload the hat\"",
                (string)UploadPermission.Needs(android, true, "avtr_1")["next"]);
            android["platform"] = "StandaloneWindows64";
            StringAssert.DoesNotContain("was ordered with", (string)UploadPermission.Needs(android, true, "avtr_1")["next"]);
        }

        [Test]
        public void TicketsRunOut()
        {
            DateTime now = DateTime.UtcNow;
            string ticket = UploadTickets.Issue(Subject(), now);
            Assert.IsNull(UploadTickets.Refusal(ticket, Subject(), now.AddMinutes(UploadTickets.Minutes - 1)));
            Assert.IsNotNull(UploadTickets.Refusal(ticket, Subject(), now.AddMinutes(UploadTickets.Minutes + 1)));
            Assert.IsNotNull(UploadTickets.Refusal(ticket, Subject(), now.AddMinutes(-UploadTickets.Minutes - 1)));
            for (int i = 0; i < 99; i++) UploadTickets.Issue(Subject("avtr_" + i), now);
            Assert.IsNull(UploadTickets.Refusal(ticket, Subject(), now), "many avatars in one go");
            UploadTickets.Issue(Subject(), now);
            Assert.IsNotNull(UploadTickets.Refusal(ticket, Subject(), now), "only the last hundred are kept");
        }

        [TestCase("")]
        [TestCase("{")]
        [TestCase("{}")]
        [TestCase("[1]")]
        public void AnUnreadableSwitchIsOff(string text)
        {
            Assert.IsNull(UploadChat.Read(arm));
            Directory.CreateDirectory(dir);
            File.WriteAllText(UploadChat.FileFor(arm), text);
            Assert.IsNull(UploadChat.Read(arm));
        }

        [Test]
        public void WithoutAHistoryOnlyAPressStartsAnUpload()
        {
            Directory.CreateDirectory(UploadHistory.FileFor(arm)); // cannot be written now
            UploadChat.SwitchOnHumanOnly(arm, null);
            string ticket = UploadTickets.Issue(Subject(), DateTime.UtcNow);
            UploadPermission permission = UploadPermission.Find(ticket, "upload it", Subject());
            McpHandlerException refusal = Assert.Throws<McpHandlerException>(() => permission.Claim("job-1", Upload()));
            StringAssert.Contains("the history of uploads could not be written", refusal.Message);
            Assert.IsNull(UploadTickets.Refusal(ticket, Subject(), DateTime.UtcNow), "nothing was uploaded for it");

            McpUiModel.ArmUploadHumanOnly();
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("history of uploads could not be written"));
            UploadPermission.Find(null, null, Subject()).Claim("job-2", Upload());
        }

        [Test]
        public void TheHistoryKeepsTheLastUploadsAndLeavesOutDamagedLines()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(UploadHistory.FileFor(arm), "{\"job\":\"old\"}\nnot json\n\n");
            for (int i = 0; i < UploadHistory.Kept; i++)
                Assert.IsNull(UploadHistory.Put(arm, new JObject { ["job"] = "j" + i, ["at"] = "2026-12-25T03:04:05Z" }));
            Assert.IsNull(UploadHistory.Put(arm, new JObject { ["job"] = "j7", ["state"] = "failed" }));
            List<JObject> all = UploadHistory.Read(arm);
            Assert.AreEqual(UploadHistory.Kept, all.Count);
            Assert.AreEqual("j0", (string)all[0]["job"]);
            Assert.AreEqual("failed 2026-12-25T03:04:05Z", all[7]["state"] + " " + all[7]["at"]);
        }

        [Test]
        public void AnUploadThatNobodyCouldCloseHasNoKnownResult()
        {
            int here = System.Diagnostics.Process.GetCurrentProcess().Id;
            UploadHistory.Put(arm, new JObject { ["job"] = "runs", ["state"] = "started", ["pid"] = here });
            UploadHistory.Put(arm, new JObject { ["job"] = "gone", ["state"] = "started", ["pid"] = int.MaxValue });
            UploadHistory.Put(arm, new JObject { ["job"] = "done", ["state"] = "uploaded", ["pid"] = int.MaxValue });
            Assert.AreEqual("started unknown uploaded", State(arm, "runs") + " " + State(arm, "gone") + " " + State(arm, "done"));

            // Unity has loaded its scripts again under a running upload.
            UploadHistory.Put(arm, new JObject { ["job"] = "sent", ["state"] = "started", ["pid"] = here });
            UploadPermission.EndedByReload("runs", "build");
            UploadPermission.EndedByReload("sent", "upload");
            UploadPermission.EndedByReload("done", "upload");
            UploadPermission.EndedByReload("never started", "metadata");
            Assert.AreEqual("failed unknown uploaded", State(arm, "runs") + " " + State(arm, "sent") + " " + State(arm, "done"));
            Assert.AreEqual(4, UploadHistory.Read(arm).Count);
        }

        [Test]
        public void AnUploadFromAnotherCopyIsNamed()
        {
            JObject entry = new JObject
            {
                ["job"] = "1", ["id"] = "wrld_1", ["state"] = "uploaded", ["project"] = "C:/World-new",
                ["scene"] = "Assets/Room.unity", ["at"] = "2026-12-25T03:04:05Z",
            };
            UploadHistory.Put(arm, entry);
            UploadHistory.Put(arm, new JObject { ["job"] = "2", ["id"] = "wrld_1", ["state"] = "failed", ["project"] = "C:/X" });
            Assert.IsNull(UploadHistory.FromElsewhere(arm, "wrld_1", "C:/World-new", "Assets/Room.unity"));
            Assert.IsNull(UploadHistory.FromElsewhere(arm, "wrld_2", "C:/World-old", "Assets/Room.unity"));
            Assert.IsNull(UploadHistory.FromElsewhere(arm, null, "C:/World-old", "Assets/Room.unity"));
            StringAssert.Contains("C:/World-new, scene Assets/Room.unity (2026-12-25T03:04:05Z)",
                UploadHistory.FromElsewhere(arm, "wrld_1", "C:/World-old", "Assets/Room.unity"));
            Assert.IsNotNull(UploadHistory.FromElsewhere(arm, "wrld_1", "C:/World-new", "Assets/Test.unity"));
            UploadHistory.Put(arm, new JObject { ["job"] = "2", ["state"] = UploadHistory.Unknown });
            StringAssert.Contains("may have uploaded wrld_1 last from another place: C:/X",
                UploadHistory.FromElsewhere(arm, "wrld_1", "C:/World-new", "Assets/Room.unity"));
        }

        [Test]
        public void TheConsoleSpeaksBothLanguages()
        {
            McpLang saved = McpLoc.Preference;
            try
            {
                foreach (McpLang lang in new[] { McpLang.English, McpLang.Japanese })
                {
                    McpLoc.Preference = lang;
                    foreach (string key in new[]
                    {
                        "btn.chatOn", "btn.chatOff", "btn.chatAgreement", "btn.switchOn", "dialog.chatOn",
                        "upload.chatExplain", "upload.chatAsks", "upload.last", "toast.chatOn", "toast.chatOff",
                    }) Assert.AreNotEqual(key, McpLoc.Tr(key), lang.ToString());
                    foreach (string key in new[] { "dialog.chatAgreement", "upload.chat" })
                        StringAssert.Contains("X-1", string.Format(McpLoc.Tr(key), "X-1"), lang.ToString());
                    foreach (string state in new[] { "started", "uploaded", "failed", "cancelled", UploadHistory.Unknown })
                    {
                        foreach (string by in new[] { "press", "chat" })
                        {
                            string line = McpUiModel.UploadLine(new JObject
                            {
                                ["at"] = "2026-12-25T03:04:05Z", ["name"] = "Hat", ["platform"] = "StandaloneWindows64",
                                ["state"] = state, ["by"] = by, ["project"] = "C:/a/Hats",
                            });
                            StringAssert.StartsWith("2026-12-2", line);
                            StringAssert.Contains("Hat (PC)", line);
                            StringAssert.EndsWith("Hats", line);
                            StringAssert.DoesNotContain("upload.", line);
                        }
                    }
                }
                StringAssert.Contains(" v4  ·  \"one two\"", McpUiModel.UploadLine(
                    new JObject { ["state"] = "uploaded", ["version"] = 4, ["words"] = "one\ntwo", ["by"] = "chat" }));
            }
            finally
            {
                McpLoc.Preference = saved;
            }
        }

        [Test]
        public void VrchatsQuestionIsPassedOnOnlyWithItsOwnTextAndARecord()
        {
            string text = VrcCopyright.Text;
#if MCP_VRCSDK3_AVATARS || MCP_VRCSDK3_WORLDS
            StringAssert.Contains("rights", text);
            string saved = SessionState.GetString(SdkSession, null);
            try
            {
                SessionState.EraseString(SdkSession);
                Assert.IsTrue(VrcCopyright.WillAsk(null, text), "new content");
                Assert.IsTrue(VrcCopyright.WillAsk("wrld_1", null));
                Assert.IsFalse(VrcCopyright.WillAsk("wrld_1", text));

                Assert.IsTrue(VrcCopyright.AsksNow("wrld_1", true, null), "nobody has accepted the text here");
                Assert.IsTrue(VrcCopyright.AsksNow("wrld_1", true, "an older text"));
                Assert.IsTrue(VrcCopyright.AsksNow("wrld_1", false, text), "VRChat has no agreement");
                Assert.IsTrue(VrcCopyright.AsksNow(null, false, text), "new content");
                Assert.AreEqual("", SessionState.GetString(SdkSession, ""), "nothing was passed on");

                Assert.IsFalse(VrcCopyright.AsksNow("wrld_1", true, text));
                Assert.AreEqual("wrld_1", SessionState.GetString(SdkSession, ""));
                Assert.IsFalse(VrcCopyright.AsksNow("wrld_1", true, null), "answered since Unity was started");
                Assert.IsFalse(VrcCopyright.WillAsk("wrld_1", null));
                Assert.IsTrue(VrcCopyright.WillAsk("wrld_2", null));
            }
            finally
            {
                if (saved == null) SessionState.EraseString(SdkSession);
                else SessionState.SetString(SdkSession, saved);
            }
#else
            Assert.IsNull(text);
            Assert.IsFalse(VrcCopyright.WillAsk(null, null));
            Assert.IsFalse(VrcCopyright.AsksNow(null, false, null));
#endif
        }
    }
}
