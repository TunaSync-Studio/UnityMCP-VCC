using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace TunaSync.UnityMCP.Editor.Tests
{
    public sealed class McpUiModelTests
    {
        private static string CopiedText(string text, string project = "", string home = "")
        {
            var diagnostic = new Diagnostic { Text = text };
            JObject copy = JObject.Parse(McpUiModel.DiagnosticsJson(new[] { diagnostic }, project, home));
            Assert.AreEqual(text, diagnostic.Text, "only the copy changes");
            return (string)copy["diagnostics"][0]["text"];
        }

        [TestCase(@"C:\A.dll and D:\Users\山田 太郎\B.dll", @"C:\A.dll and D:\Users\****\B.dll")]
        [TestCase(@"\\?\C:\Users\Example Name\Tools.dll and d:/Users/別の 人/A.cs",
                  @"\\?\C:\Users\****\Tools.dll and d:/Users/****/A.cs")]
        [TestCase(@"/Users/山田 太郎/A.cs and /home/Example Name\B.cs", @"/Users/****/A.cs and /home/****\B.cs")]
        [TestCase(@"//?/D:/users\山田 太郎/B.cs", @"//?/D:/users\****/B.cs")]
        [TestCase(@"'/home/Example Name'", @"'/home/****'")]
        [TestCase(@"C:\Users\O'Brien\Library", @"C:\Users\****\Library")]
        public void CopiedMessagesHideOnlyTheUserName(string paths, string expected)
        {
            Assert.AreEqual("error CS0006: " + expected + "\nnot found",
                CopiedText("error CS0006: " + paths + "\nnot found"));
        }

        [Test]
        public void TheProjectComesBeforeItsParentHomeFolder()
        {
            const string project = "C:/Users/Example/My Avatar (PC)";
            const string home = @"C:\Users\Example";
            const string message = @"c:\Users\Example/My Avatar (PC)\Assets\A.cs(1,2): error in C:/Users/Example/Lib
\\?\C:\Users\Example\My Avatar (PC)\Users\Scripts\D.cs
Also C:\Users\Example Name\B.cs and C:\Users\Example\My Avatar (PC)2\C.cs";
            Assert.AreEqual(@"[project]\Assets\A.cs(1,2): error in [home]/Lib
\\?\[project]\Users\Scripts\D.cs
Also C:\Users\****\B.cs and [home]\My Avatar (PC)2\C.cs", CopiedText(message, project, home));
        }

        [Test]
        public void OtherPathsOptionsAndErrorReasonsStayInCopiedMessages()
        {
            const string message = @"Assets/服 (PC)/A.cs(1,2): error CS0227: use /unsafe. See https://example.org/home/help
Metadata file '\\Example\support files\Tools.dll' or 'd:/Example/Tools.dll' could not be found";
            Assert.AreEqual(message, CopiedText(message));
            Assert.IsNull(CopiedText(null));
        }

        [Test]
        public void AFailedMarkerWriteIsRetriedWithoutEnabling()
        {
            string dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())).FullName;
            try
            {
                string marker = Path.Combine(dir, "UnityMCP.disabled");
                int calls = 0, enabled = 0;
                bool saved = false;
                int Stop() { calls++; return 3; }
                void Disable()
                {
                    saved = McpMenu.StopAndMark(marker, Stop, out int signalled);
                    Assert.AreEqual(3, signalled);
                }
                void Toggle(bool sessionStop) => McpMenu.ToggleMarker(marker, sessionStop, Disable, () => enabled++);

                // Writing over a directory fails even as administrator.
                Directory.CreateDirectory(marker);
                Toggle(false);
                Assert.IsFalse(saved);
                Assert.AreEqual(1, calls);
                Directory.Delete(marker);
                Toggle(true);
                Assert.IsTrue(saved);
                Assert.IsTrue(File.Exists(marker));
                Assert.AreEqual(2, calls);
                Toggle(true);
                Assert.IsFalse(File.Exists(marker));
                Assert.AreEqual(0, enabled, "removing the file cannot lift a session stop");
                Toggle(false);
                Toggle(false);
                Assert.AreEqual(1, enabled, "the ordinary toggle still works");
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void CodexPresetPastesOneCommandIntoTheTerminal()
        {
            string text = McpUiModel.ConfigText(McpClientPreset.Codex);
            Assert.AreEqual("codex mcp add unity-mcp -- npx -y tunasync-unity-mcp", text);
        }

        [Test]
        public void ClaudeSetupDistinguishesTheCommandFromDesktopJson()
        {
            Assert.AreEqual("Claude Code", McpUiModel.PresetLabel(McpClientPreset.Claude));
            Assert.AreEqual("claude mcp add --scope user unity-mcp -- npx -y tunasync-unity-mcp",
                McpUiModel.ConfigText(McpClientPreset.Claude));
            Assert.AreEqual("Claude Desktop", McpUiModel.PresetLabel(McpClientPreset.GenericJson));
            StringAssert.DoesNotContain("UNITY_MCP_PROJECT", McpUiModel.ConfigText(McpClientPreset.GenericJson));
        }

        [Test]
        public void EverySetupSaysWhereItGoes()
        {
            McpLang saved = McpLoc.Preference;
            try
            {
                foreach (McpLang lang in new[] { McpLang.English, McpLang.Japanese })
                {
                    McpLoc.Preference = lang;
                    string terminal = lang == McpLang.English ? "Command Prompt" : "コマンドプロンプト";
                    StringAssert.Contains(terminal, McpUiModel.ConfigHint(McpClientPreset.Codex));
                    StringAssert.Contains(terminal, McpUiModel.ConfigHint(McpClientPreset.Claude));
                    StringAssert.Contains(@".cursor\mcp.json", McpUiModel.ConfigHint(McpClientPreset.Cursor));
                    StringAssert.Contains("claude_desktop_config.json", McpUiModel.ConfigHint(McpClientPreset.GenericJson));
                }
            }
            finally
            {
                McpLoc.Preference = saved;
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        public void JsonPresetsContainStdioServer(int presetValue)
        {
            McpClientPreset preset = (McpClientPreset)presetValue;
            var config = JObject.Parse(McpUiModel.ConfigText(preset))["mcpServers"]["unity-mcp"];
            Assert.AreEqual("npx", (string)config["command"]);
            CollectionAssert.AreEqual(new[] { "-y", "tunasync-unity-mcp" }, config["args"].ToObject<string[]>());
            Assert.AreEqual(preset == McpClientPreset.Cursor ? "stdio" : null, (string)config["type"]);
        }

        [Test]
        public void UploadArmDefaultTtlIsThirtyMinutes()
        {
            // The default; UNITY_MCP_ARM_TTL_MIN can change the effective value.
            Assert.AreEqual(30d, McpUiModel.UploadArmTtl.TotalMinutes);
        }

        [Test]
        public void ConsoleArmStatusAndClaimUseTheSameFile()
        {
            // Point this editor's arm at a temp file (never the real one) and
            // run the human arm / status / disarm helpers against it.
            string dir = Path.Combine(Path.GetTempPath(), "UnityMCP-ArmUiTests-" + Guid.NewGuid().ToString("N"));
            string arm = Path.Combine(dir, "vrc-upload.arm");
            string savedFile = Environment.GetEnvironmentVariable("UNITY_MCP_ARM_FILE");
            string savedTtl = Environment.GetEnvironmentVariable("UNITY_MCP_ARM_TTL_MIN");
            try
            {
                Environment.SetEnvironmentVariable("UNITY_MCP_ARM_FILE", arm);
                Environment.SetEnvironmentVariable("UNITY_MCP_ARM_TTL_MIN", "5");
                Assert.AreEqual(arm, McpUiModel.UploadArmPath, "must not touch the real arm file");
                Assert.AreEqual(5d, McpUiModel.UploadArmTtlMinutes);

                McpUiModel.ArmUploadHumanOnly();
                UploadArmSnapshot armed = McpUiModel.ReadUploadArm();
                Assert.IsTrue(armed.Exists);
                Assert.IsFalse(armed.Expired);
                Assert.AreEqual(5d, armed.TtlMinutes);
                Assert.That(armed.Remaining.TotalMinutes, Is.InRange(4.0, 5.0));
                Assert.AreEqual(UploadArmClaim.Inspect(arm, 5).Usable, !armed.Expired);

                File.WriteAllText(UploadArmClaim.LockPathFor(arm), "");
                Assert.IsTrue(McpUiModel.ReadUploadArm().LockLeft);

                McpUiModel.DisarmUpload();
                UploadArmSnapshot disarmed = McpUiModel.ReadUploadArm();
                Assert.IsFalse(disarmed.Exists);
                Assert.IsFalse(disarmed.LockLeft);
            }
            finally
            {
                Environment.SetEnvironmentVariable("UNITY_MCP_ARM_FILE", savedFile);
                Environment.SetEnvironmentVariable("UNITY_MCP_ARM_TTL_MIN", savedTtl);
                try
                {
                    Directory.Delete(dir, true);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }

        [Test]
        public void ATextThatIsTooLongForOneDialogComesInParts()
        {
            Assert.AreEqual(new[] { "a\n\nb" }, McpUiModel.DialogParts(int.MaxValue, "a", "b"));
            Assert.AreEqual(new[] { "One. Two.", "Three. Four", "b" },
                McpUiModel.DialogParts(12, "One. Two. Three. Four", "b"));
            Assert.AreEqual(new[] { "あい。", "うえ。" }, McpUiModel.DialogParts(12, "あい。うえ。"));
            Assert.AreEqual(new[] { "aaaaaaaaaaaa", "aaaa" }, McpUiModel.DialogParts(12, new string('a', 16)));
        }

        [Test]
        public void UnitySixShowsTheWholeQuestionOfTheChat()
        {
            const int limit = 480;
            McpLang saved = McpLoc.Preference;
            try
            {
                foreach (McpLang lang in new[] { McpLang.English, McpLang.Japanese })
                {
                    McpLoc.Preference = lang;
                    string question = McpLoc.Tr("dialog.chatOn");
                    // As long as VRChat's own text.
                    string certify = string.Format(McpLoc.Tr("dialog.chatAgreement"), new string('x', 170));
                    List<string> parts = McpUiModel.DialogParts(limit, question, certify);
                    Assert.AreEqual(3, parts.Count, lang.ToString());
                    foreach (string part in parts)
                        Assert.LessOrEqual(Encoding.UTF8.GetByteCount(part), limit, part);
                    Assert.AreEqual(certify, parts[2], "what is agreed to, next to the button that agrees");
                    Assert.AreEqual(Letters(question), Letters(parts[0] + parts[1]));
                    // The first question of all has to fit into one dialog.
                    Assert.LessOrEqual(Encoding.UTF8.GetByteCount(McpLoc.Tr("dialog.consent")), limit);
                    Assert.AreNotEqual("btn.next", McpLoc.Tr("btn.next"));
                }
            }
            finally
            {
                McpLoc.Preference = saved;
            }
        }

        private static string Letters(string text)
        {
            return text.Replace("\n", "").Replace(" ", "");
        }

        [Test]
        public void ArmStringsTakeTheLifetimeInBothLanguages()
        {
            McpLang saved = McpLoc.Preference;
            try
            {
                foreach (McpLang lang in new[] { McpLang.English, McpLang.Japanese })
                {
                    McpLoc.Preference = lang;
                    foreach (string key in new[] { "btn.armUpload", "dialog.armUpload", "toast.uploadArmed" })
                    {
                        string text = string.Format(McpLoc.Tr(key), "45");
                        StringAssert.Contains("45", text, lang + " " + key);
                    }
                }
            }
            finally
            {
                McpLoc.Preference = saved;
            }
        }
    }
}
