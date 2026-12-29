// Tiny editor-UI localization (v2.4.0): English / Japanese for the status
// window and menus. Scope is deliberately UI-only - protocol errors, tool
// payloads and logs stay English (they are machine/AI-facing; csCode is the
// stable key for compiler output, per the F-9 ruling).
//
// Language preference: EditorPrefs (per user, all projects). "auto" follows
// the editor's OS language.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TunaSync.UnityMCP.Editor
{
    public enum McpLang
    {
        Auto = 0,
        English = 1,
        Japanese = 2,
    }

    public static class McpLoc
    {
        private const string PrefKey = "TunaSync.UnityMCP.Lang.v1";

        public static McpLang Preference
        {
            get => (McpLang)EditorPrefs.GetInt(PrefKey, (int)McpLang.Auto);
            set => EditorPrefs.SetInt(PrefKey, (int)value);
        }

        public static bool IsJapanese
        {
            get
            {
                McpLang p = Preference;
                if (p == McpLang.Japanese) return true;
                if (p == McpLang.English) return false;
                return Application.systemLanguage == SystemLanguage.Japanese;
            }
        }

        /// <summary>Cycle Auto -> EN -> JA -> Auto (single status-window button).</summary>
        public static void CyclePreference()
        {
            Preference = (McpLang)(((int)Preference + 1) % 3);
        }

        public static string PreferenceLabel
        {
            get
            {
                switch (Preference)
                {
                    case McpLang.English: return "EN";
                    case McpLang.Japanese: return "日本語";
                    default: return "Auto";
                }
            }
        }

        private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>
        {
            // key                     [ english, japanese ]
            ["status.connected"] = new[] { "Connected", "接続中" },
            ["status.listening"] = new[] { "Listening (no client yet)", "待機中 (クライアント未接続)" },
            ["status.notRunning"] = new[] { "Not running", "停止中" },
            ["status.disabled"] = new[] { "Stopped. Click Enable to restart.", "停止中。再開するには「有効にする」を押してください。" },
            ["status.sessionStop"] = new[]
            {
                "Stopped for this session after a file error. Click Enable to restart. To stay stopped, check that UnityMCP.disabled is in the project folder before restarting Unity.",
                "ファイルの書き込みに失敗したため、今回は停止しました。再開には「有効にする」を押してください。次回も停止するには、Unity の再起動前にプロジェクト直下に UnityMCP.disabled があることを確認してください。",
            },
            ["status.consent"] = new[] { "Not enabled (consent)", "未有効化 (同意待ち)" },
            ["header.subtitle"] = new[]
            {
                "Local operator console · loopback only · no cloud relay",
                "ローカル操作コンソール · loopback限定 · クラウド中継なし",
            },
            ["section.runtime"] = new[] { "Runtime", "動作状態" },
            ["section.clients"] = new[] { "Connected MCP sessions", "接続中のMCPセッション" },
            ["section.jobs"] = new[] { "Recent jobs", "最近のジョブ" },
            ["section.compile"] = new[] { "Compile & diagnostics", "コンパイル・診断" },
            ["section.controls"] = new[] { "Operator controls", "オペレーター操作" },
            ["section.setup"] = new[] { "Client setup", "クライアント設定" },
            ["section.upload"] = new[] { "VRC upload safety gate", "VRCアップロード安全ゲート" },
            ["label.project"] = new[] { "Project", "プロジェクト" },
            ["label.port"] = new[] { "Port", "ポート" },
            ["label.clients"] = new[] { "Clients", "クライアント" },
            ["label.engine"] = new[] { "Eval engine", "Evalエンジン" },
            ["label.transport"] = new[] { "Transport", "通信" },
            ["label.editor"] = new[] { "Editor", "エディタ" },
            ["label.lease"] = new[] { "Write lease", "書き込みリース" },
            ["label.leaseFree"] = new[] { "(free)", "(空き)" },
            ["label.lastCommand"] = new[] { "Last command", "最終コマンド" },
            ["label.compileState"] = new[] { "Pipeline", "パイプライン" },
            ["label.diagnostics"] = new[] { "Last result", "前回結果" },
            ["label.compileTotals"] = new[] { "{0} errors  ·  {1} warnings", "エラー {0} 件  ·  警告 {1} 件" },
            ["label.compileSample"] = new[]
            {
                "Only {0} messages were kept. See the Unity Console for the rest.",
                "保存したメッセージは {0} 件です。残りは Unity のコンソールで確認してください。",
            },
            ["label.none"] = new[] { "(none yet)", "(まだ無し)" },
            ["clients.none"] = new[]
            {
                "No MCP client is connected. Unity is ready; start Codex, Claude or Cursor.",
                "MCPクライアント未接続です。Unityは待機中 — Codex / Claude / Cursorを起動してください。",
            },
            ["jobs.none"] = new[] { "No jobs in this editor session.", "このEditorセッションにはジョブがありません。" },
            ["btn.enableProject"] = new[] { "Enable MCP for this project", "このプロジェクトでMCPを有効化" },
            ["btn.enableMarker"] = new[] { "Enable (remove marker)", "有効化 (マーカー削除)" },
            ["btn.disableMarker"] = new[] { "Disable (add marker)", "無効化 (マーカー設置)" },
            ["btn.enableNow"] = new[] { "Enable", "有効にする" },
            ["btn.disableNow"] = new[] { "Stop", "停止" },
            ["btn.cancel"] = new[] { "Cancel", "中止" },
            ["btn.keep"] = new[] { "Keep running", "続行" },
            ["btn.copyHealth"] = new[] { "Copy health URL", "ヘルスURLをコピー" },
            ["btn.copyMcpConfig"] = new[] { "Copy MCP config", "MCP設定をコピー" },
            ["btn.copyDiagnostics"] = new[] { "Copy diagnostics JSON — review before sharing", "診断 JSON をコピー（共有前に内容を確認してください）" },
            ["btn.openRegistry"] = new[] { "Open discovery registry", "discovery registryを開く" },
            ["btn.openDocs"] = new[] { "Open documentation", "ドキュメントを開く" },
            ["btn.copySetup"] = new[] { "Copy setup", "設定をコピー" },
            ["setup.command"] = new[]
            {
                "Paste this into Command Prompt and run it once. Then restart the AI app.",
                "コマンドプロンプトに貼り付けて 1 回だけ実行し、AI アプリを起動し直してください。",
            },
            // {0} = the settings file, {1} = the app.
            ["setup.file"] = new[]
            {
                "This goes into {0}. If the file has other settings, keep them and add only \"unity-mcp\" to its mcpServers. Then restart {1}.",
                "{0} に入れます。ほかの設定がある時はそのまま残し、mcpServers の中に \"unity-mcp\" だけを足してください。保存したら {1} を起動し直します。",
            },
            // {0} = the arm lifetime in minutes (UNITY_MCP_ARM_TTL_MIN, default 30).
            ["btn.armUpload"] = new[] { "Arm one upload ({0} min)", "アップロード1回を許可 ({0}分)" },
            ["btn.disarmUpload"] = new[] { "Disarm", "許可を解除" },
            ["btn.chatOn"] = new[] { "Approve uploads in the chat from now on…", "これからはチャットの許可で上げる…" },
            ["btn.chatOff"] = new[] { "Back to a button for every upload", "毎回ボタンを押す方法に戻す" },
            ["btn.chatAgreement"] = new[] { "Read VRChat's text…", "VRChatの文を読む…" },
            ["btn.switchOn"] = new[] { "Switch on", "オンにする" },
            ["btn.consent"] = new[] { "Enable", "有効にする" },
            ["btn.notNow"] = new[] { "Not now", "今はしない" },
            ["btn.next"] = new[] { "Next", "次へ" },
            ["dialog.consent"] = new[]
            {
                "Enable the MCP bridge for this project?\n\n" +
                "AI tools on this PC (MCP clients) can then control this Unity Editor, including " +
                "running any C# code in it. Use it in projects you have a backup of.\n\n" +
                "Only programs on this PC can connect (127.0.0.1). You can change this anytime " +
                "in Tools > TunaSync Unity MCP.",
                "このプロジェクトで MCP ブリッジを有効にしますか?\n\n" +
                "有効にすると、この PC の AI ツール (MCP クライアント) がこの Unity エディタを操作" +
                "できます。任意の C# コードの実行も含みます。バックアップのあるプロジェクトで" +
                "使ってください。\n\n" +
                "接続できるのは、この PC のプログラムだけです (127.0.0.1)。" +
                "Tools > TunaSync Unity MCP でいつでも変えられます。",
            },
            ["jobs.evalCancelled"] = new[]
            {
                JobManager.EvalCancelled,
                "コードの実行中に中止しました。待ち時間のあるコードはその後も動き、プロジェクトを変更することがあります。もう一度実行する前にプロジェクトを確認してください。",
            },
            ["dialog.cancelJob"] = new[]
            {
                "Signal cancellation for this job? Some Unity/SDK phases can only stop at their next safe checkpoint.",
                "このジョブへ中止を通知しますか？Unity/SDK処理は次の安全な区切りまで停止できない場合があります。",
            },
            ["dialog.disable"] = new[]
            {
                "Stop the listener now, disconnect all clients, release the write lease and cancel active jobs? The disabled marker remains until you enable it here again.",
                "listenerを即時停止し、全クライアント切断・write lease解放・実行中jobの中止通知を行いますか？ここで再有効化するまでdisabled markerが残ります。",
            },
            ["dialog.armUpload"] = new[]
            {
                "HUMAN OPERATOR ACTION ONLY. Arm exactly one VRChat upload for up to {0} minutes? The Unity plugin consumes the arm file once the SDK builder is ready, right before the upload is built. Review the active avatar/world and SDK state first.",
                "人間オペレーター専用操作です。VRChatアップロード1回を最長{0}分だけ許可しますか？SDKの準備ができてアップロードを組み立てる直前に、Unity側のpluginが許可ファイルを消費します。対象avatar/worldとSDK状態を先に確認してください。",
            },
            ["dialog.chatOn"] = new[]
            {
                "HUMAN OPERATOR ACTION ONLY. From now on, may an AI upload to VRChat when you approve it in the chat?\n\n" +
                "This is for all projects of your user on this PC, until you switch it back. Instead of a button " +
                "for every upload, the AI hands over your own words and the number of a dry run without errors. " +
                "It may upload only what you told it to, and that once. Whether it keeps to your words is up to " +
                "the AI, so every upload is listed in this window together with them.\n\n" +
                "As before, only your own private content can be uploaded, and nothing is ever made public.",
                "人間オペレーター専用操作です。これからは、あなたがチャットで許可した時に、AIがVRChatへアップロードできるようにしますか？\n\n" +
                "このPCのあなたのユーザーの、すべてのプロジェクトで有効です。元に戻すまで続きます。毎回ボタンを押す" +
                "代わりに、AIが、あなたの言葉と、エラーの無かった点検 (dry run) の番号を渡します。上げてよいのは、あなたが言った物だけ、" +
                "1回だけです。言葉どおりにするかどうかはAIしだいなので、上げた物はすべて、あなたの言葉と一緒に、この画面の一覧に残ります。\n\n" +
                "上げられるのは、今までどおり、あなた自身の非公開の物だけです。公開はできません。",
            },
            // {0} = VRCCopyrightAgreement.AgreementText of the installed VRChat SDK.
            ["dialog.chatAgreement"] = new[]
            {
                "Before an upload, VRChat asks for this:\n\"{0}\"\n" +
                "By switching on, you certify it for everything you approve in the chat. VRChat then does not ask " +
                "again for content that it has your agreement for. For new content it still asks at this PC.",
                "VRChatは、上げる前に次の確認を求めます:\n「{0}」\n" +
                "オンにすると、チャットで許可する物すべてについて、これを保証したことになります。VRChatに同意の記録がある物は、" +
                "もう聞かれません。新しい物は、このPCの画面で聞かれます。",
            },
            ["upload.chat"] = new[] { "APPROVAL IN THE CHAT is on (since {0})", "チャットの許可で上げる: オン ({0}から)" },
            ["upload.chatExplain"] = new[]
            {
                "When you tell an AI in the chat to upload something, it needs no button here. It may upload only what you told it to, once; what it did is listed below. Only your own private content can be uploaded. This marks your intent; it is not a security wall: C# that an AI runs in this editor is outside this gate.",
                "チャットで「上げて」と言えば、ここでボタンを押さなくてもAIがアップロードできます。上げてよいのは、あなたが言った物だけ、1回だけです。実際に上げた物は、下の一覧に出ます。上げられるのは、あなた自身の非公開の物だけです。これは人の意図を示す印で、セキュリティの壁ではありません。AIがこのエディタで実行するC#は、このゲートの対象外です。",
            },
            ["upload.chatAsks"] = new[]
            {
                "VRChat's copyright text was not accepted here yet, or it has changed: until then VRChat asks at this PC, for each content once after every start of Unity.",
                "VRChatの著作権の確認の文が、まだここで承認されていないか、変わっています。承認するまでは、Unityを起動するたびに、物ごとに1回、このPCの画面で聞かれます。",
            },
            ["upload.last"] = new[] { "Uploads from this PC", "このPCからのアップロード" },
            ["upload.state.started"] = new[] { "started", "開始" },
            ["upload.state.uploaded"] = new[] { "done", "完了" },
            ["upload.state.failed"] = new[] { "failed", "失敗" },
            ["upload.state.cancelled"] = new[] { "cancelled", "中止" },
            ["upload.state.unknown"] = new[] { "broke off: check on VRChat whether it arrived", "途中で切れました (届いたかはVRChatで確認)" },
            ["upload.by.press"] = new[] { "button", "ボタン" },
            ["upload.by.chat"] = new[] { "chat", "チャット" },
            ["upload.disarmed"] = new[] { "DISARMED", "未許可" },
            ["upload.expired"] = new[] { "EXPIRED (not usable)", "期限切れ (使用不可)" },
            ["upload.armed"] = new[] { "ARMED for one upload  ·  {0} min", "アップロード1回を許可中  ·  あと{0}分" },
            ["upload.file"] = new[] { "Arm file", "許可ファイル" },
            ["upload.lockLeft"] = new[]
            {
                "A claim lock was left behind (an editor stopped while claiming the arm): every real upload is refused until it is cleared. Disarm or Arm clears it.",
                "取得用のロックが残っています (arm の取得中にエディタが止まった可能性)。消えるまで実アップロードはすべて拒否されます。「許可を解除」か「許可」で消えます。",
            },
            ["upload.explain"] = new[]
            {
                "No MCP method can arm an upload. The arm marks your intent; it is not a security wall: C# that an AI runs in this editor is outside this gate.",
                "MCPから許可する手段はありません。この許可は人の意図を示す印で、セキュリティの壁ではありません。AIがこのエディタで実行するC#は、このゲートの対象外です。",
            },
            ["hint.consent"] = new[]
            {
                "Enable once; afterwards the listener starts with the editor (per user x per project).",
                "一度有効化すれば、以後はエディタ起動と同時にリスナーが立ちます (ユーザー×プロジェクト単位)。",
            },
            ["hint.zeroTouch"] = new[]
            {
                "Zero-touch: this panel is informational only - the listener starts with the editor.",
                "操作は不要です — このパネルは表示専用で、リスナーはエディタと一緒に起動します。",
            },
            ["toast.mcpConfigCopied"] = new[]
            {
                "MCP client config copied to clipboard.",
                "MCPクライアント設定をクリップボードにコピーしました。",
            },
            ["toast.diagnosticsCopied"] = new[] { "Diagnostics copied. Look them over before sharing.", "診断をコピーしました。共有前に内容を確認してください。" },
            ["toast.healthCopied"] = new[] { "Health URL copied.", "ヘルスURLをコピーしました。" },
            ["toast.enabled"] = new[] { "Listener and registry started immediately.", "listenerとregistryを即時起動しました。" },
            ["toast.disabled"] = new[] { "Listener and registry stopped immediately.", "listenerとregistryを即時停止しました。" },
            ["toast.uploadArmed"] = new[] { "One upload armed for {0} minutes.", "アップロード1回を{0}分間許可しました。" },
            ["toast.uploadDisarmed"] = new[] { "Upload gate disarmed.", "アップロード許可を解除しました。" },
            ["toast.chatOn"] = new[] { "Uploads can be approved in the chat now.", "チャットの許可で上げられるようにしました。" },
            ["toast.chatOff"] = new[] { "Every upload needs the button again.", "毎回ボタンを押す方法に戻しました。" },
        };

        public static string Tr(string key)
        {
            string[] pair;
            if (!Table.TryGetValue(key, out pair)) return key;
            return pair[IsJapanese ? 1 : 0];
        }
    }
}
