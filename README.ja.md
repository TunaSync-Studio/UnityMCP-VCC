# TunaSync Unity MCP (v2)

[English README is here / 英語版 README](README.md)

![TunaSync Unity MCP](docs/banner.png)

Unity Editor を AI から操縦する MCP ブリッジ — VRChat のアバター・ワールド制作のために作られています。
2026-08 に全面書き直し (v2)。旧 426 ツール構成のフォーク系譜は開発リポジトリの
`legacy-v1` ブランチにあり、このリリースには含まれません。

> 非公式のコミュニティツールです。VRChat 社・Unity 社とは無関係です。

## クイックスタート

**1 — Unity 側 (VCC):** このリポジトリを追加して ([ワンクリック追加ページ](https://tunasync-studio.github.io/UnityMCP-VCC/))、**TunaSync Unity MCP** をプロジェクトに導入:

```
https://tunasync-studio.github.io/UnityMCP-VCC/vpm/index.json
```

**2 — AI 側 (MCP クライアント・Node 20.19+):**

```bash
# Claude Code
claude mcp add unity-mcp -- npx -y tunasync-unity-mcp

# OpenAI Codex CLI
codex mcp add unity-mcp -- npx -y tunasync-unity-mcp
```

**3 —** プロジェクトを開いて初回の同意ダイアログを承認 (`Tools > TunaSync Unity MCP > Creator Console`)、AI に `unity_health_check` を頼んで接続を確認。つながらない時も、何が足りないかを教えてくれます ([つながらない時](docs/INSTALL.ja.md#つながらない時))。

MCPセッション不要のローカル診断:

```bash
npx -y tunasync-unity-mcp doctor
```

詳細 (UPM 経路・手動 MCP 設定・実アップロードの許可): `docs/INSTALL.ja.md`。

## アーキテクチャ

```
MCP クライアント (Claude, Codex, Cursor など任意の MCP ホスト - N セッション)
   │  stdio
   ▼
server/  tunasync-unity-mcp (Node 20.19+, MCP SDK 1.x, esbuild 単一バンドル)
   │  TCP 127.0.0.1:<port>, uint32-BE 長さ接頭辞付き JSON エンベロープ
   │  相関ID, tombstone, 再接続ステートマシン, 進捗ブリッジ
   ▼
package/com.tunasync.unity-mcp  (Editor 専用 VPM/UPM パッケージ)
   プロジェクトごとに TcpListener: port = 47700 + fnv1a32(projectPath) % 64
   ディスカバリレジストリ: %LOCALAPPDATA%\UnityMCP\registry\<hash8>.json
   MainThreadPump / CompileGate / JobManager / LeaseManager / LogCapture
   eval = Unity 同梱の Roslyn (DotNetSdkRoslyn csc.dll, プロセス外実行,
   実効 C#10 - 同梱 DLL ゼロ)
```

- **プラグイン側がリスナー** → MCP クライアントは 16 本まで同時接続可能。
  ポートの取り合いもゴーストソケットもありません。(2026-08-07 実測:
  1 プラグインに 3 クライアント同時・2 エディタ並行操縦・リースの相互奪取・
  片方を 140 秒フリーズさせても他方は無傷)
- コンパイルとスクリプトの再読み込みは、終わるまで待ちます。まだ始まっていない
  呼び出しは、その後に動きます。動いている途中だったものは `DOMAIN_RELOAD` で
  終わり、二重には動かしません。リスナーは同じポートへ戻り、コンパイル診断は
  SessionState 経由で残ります (`sys.compile.status`)。
- 長時間処理 (NDMF ベイク・VRC アップロード・ビルド) はジョブとして実行され、
  進捗ストリームとリロード耐性を持ちます。
- 複数セッションの書き込みは自動取得リースで直列化 (TTL 120 秒・takeover 可・
  切断ホルダーは奪取可能)。
- キルスイッチ: プロジェクト直下に `UnityMCP.disabled` を置く
  (メニュー: Tools > TunaSync Unity MCP > Toggle Disabled Marker)。

## ツール面 (19)

`execute_editor_command` (C# eval・長い処理は `run_as_job`)、
`get_editor_state` (セクション指定+`max_bytes` ガード)、`scene_query` (`bounds` で
物の位置と大きさも)、`get_logs`、`camera_capture` (ビュー・カメラ・シーンの好きな
場所から。撮った絵は AI がそのまま見られます)、`unity_health_check` (+wake・
コンパイルできないスクリプトの名前も)、`session_lease`、
`job_status`、`job_cancel`、`find_recipe`、`ndmf_bake_run`、`vrc_upload`
(avatar/world・`dry_run`=アップロード前検査)、`vrc_avatar_audit`。

さらに **Unity Editor の起動が不要な VCC/VPM ペア**:
`vcc_project` (VCC が知っているプロジェクトの一覧 / 1 プロジェクトの
ロック済み VPM パッケージ読み取り — 純粋なファイル読みのみ) と
`vpm_manage` (add / remove / resolve / **upgrade** / outdated / repo 一覧、
そして **`create`** — VCC テンプレートから新規プロジェクトを丸ごと構築し、
resolve と追加パッケージ導入まで Unity 起動前に済ませる — を
オープンソースの [vrc-get](https://github.com/vrc-get/vrc-get) CLI 経由で実行。
vrc-get が PATH に無い場合はインストール案内を返し、`vcc_project` はそのまま
動き続けます)。「MA 入りの新しいアバタープロジェクト作って」が Unity を
開く前に完了します。変更系は配信モードでは他の破壊系ツールと同様ロックされます。

エディタライフサイクル3本: `unity_editor` (launch / quit / status —
Unity.exe は VCC 設定か Hub から解決・`-projectPath` 起動のみ。開いているかの
判定は `Temp/UnityLockfile`+discovery レジストリの2段構え、quit は pid が本当に
Unity か検証してから・Safe Mode のエディタも OS スキャンで見つけます。
起動や終了を止めているダイアログは launch と quit が名指しします)、`asset_import`
(`.unitypackage` の一級インポート・常に非対話・取込アセット一覧を返す)、
`vrc_menu` (メニューの `tree` / `audit` — puppet 含む全パラメータを判定し、
アニメーターに無い、動かす相手がもう無い、といった「何もしないメニュー」を見つけます。
どちらもシーンオブジェクトに加えベイク済みプレハブの資産パスを直接受けます)。

Unity が忙しいだけの時 (インポートや長い処理) は、呼び出しが待ちます。ダイアログ
で止まっている時は、`BUSY_MODAL` エラーと `unity_health_check` が
**塞いでいるネイティブダイアログを名指し**します (タイトル・ボタン・
「勝手に消える進捗」か「人間が答えるべき確認」かの種別まで) — plugin の
transport thread 上の user32 プローブなので、main thread が固まっている
まさにその時に動きます。ボタンが 1 つだけのエラー通知なら、`native_dialog`
がその `OK` を押して閉じられます (ユーザーが承認した `confirm:true` が必須)。
本人の判断にあたるダイアログ — ボタンが 2 つ以上あるもの、著作権の宣誓、規約・
同意・アカウントの確認 — は `human-only` と表示され、このツールは決して押しません。

旧 426 ツールの知識は、412 本の **レシピ** (`recipes/`) として入っています
(C# のコード付きが 367 本、説明と案内だけのものが 45 本)。`find_recipe` に、
したい事を短い言葉で渡すと (英語。「ミラー」のようなよく使う日本語でも
見つかります)、合うレシピと、それぞれに渡せる引数が返ります。
`execute_editor_command {recipe, args}` は、レシピを名前で実行します。引数の
間違いや不足は、動かす前に知らせます。`find_recipe` に名前をそのまま渡すと、
コードが返ります。先に中身を確かめたい時や、書き換えて
`execute_editor_command {code}` で使いたい時は、こちらを使います。レシピは MCP
リソース (`recipe://<category>/<name>`) としても読めます。レシピは、実行した
プロジェクトを書き換えます。コード付きのレシピは、2.7.0 で全部、Unity 2022.3 と
6000.0 でコンパイルし、試験用のプロジェクトで動かしました。

## インストール前に — できること・状態・AI に何を許すことになるか

- **これは何か**: AI アシスタントに **Unity Editor 内で任意の C# を実行させる**
  MCP ブリッジです (それが `execute_editor_command` とレシピ群の本質です)。
  エディタスクリプトのコンソールを人に渡すのと同じと考えてください。
  エディタスクリプトにできること — アセットの変更・削除・ビルド実行 — は
  すべて到達可能です。変更されてもよいプロジェクトでのみ有効化し、必ず
  バージョン管理下に置き、AI が信頼できないコンテンツ (Web ページ・
  インポートしたファイル) から読んだ指示に影響され得ることを意識してください。
- **同意+認証**: そのプロジェクトで有効化するまで何もリッスンしません
  (初回のみのダイアログ)。ソケットはループバック専用で、クライアントは
  あなたの OS ユーザーしか読めないトークンの提示が必要です。
- **プラットフォーム**: 開発・検証は **Windows**。Windows 固定だった箇所は
  POSIX にも対応しました (eval の拡張子なし `dotnet` の検出・両側でそろえた
  レジストリの既定フォルダー (`$XDG_DATA_HOME` か `~/.local/share`)・
  トークンファイルの chmod)。サーバーの自動テストは macOS (Apple シリコン) と
  Linux でも通りますが、Unity とプラグインはまだ実機で試していません —
  ベストエフォート扱いで。
- **Unity**: **2022.3.22f1** (VRChat の安定版 SDK が使うバージョン) で検証済み。
  エディタのツールとレシピは、VRChat SDK を入れない Unity 6000.0.46f1 の
  プロジェクトでも動かしました。
  VRChat の Unity 6 対応 SDK (3.11.0) は 2026 年 12 月時点でオープンベータ中で、
  本ツールではまだ試験していません。Unity 6 からの実アップロード
  (`vrc_upload`) は止めています。一度 Unity 6 から上げたものは、Unity 2022
  から更新できなくなるためです。
- **`vrc_upload`** は、非公開のアバターとワールドを上げます (新規と更新)。
  実アップロードは 2026-12-29 に VRChat SDK 3.10.7 で検証しました。
  - 実アップロードは二重ゲートです。`confirm:true` (呼び出し側の意思) **と**、
    人の許可が要ります。最初は、アップロードのたびに Creator Console でボタンを
    押す方法です。いつもチャットで許可しているなら、同じ画面で、PC ごとに 1 回
    だけ切り替えられます (2.7.0)。その後は、AI が、あなたの言葉と、そのアップ
    ロードの点検 (`dry_run`) が出した 1 回きりの番号を渡します。
  - 許可は**エディタプラグイン自身**が確認し、アップロード開始の直前に使い切り
    ます。そのため、このサーバを迂回するクライアントでも、許可なしに
    `vrc.upload` で上げることはできません。最近のアップロードは Creator Console
    の一覧に出ます。
  - 許可は人の意図を示す印で、セキュリティの壁ではありません。エディタ内で
    実行する C# (たとえば `execute_editor_command`) は対象外です。
  - 更新できるのは、自分の、非公開のものだけです。新規は非公開で作られます。
    このツールが何かを公開にすることはありません。
  - VRChat 側に新しいファイルが載ったのを確かめてから、成功と報告します。
  - ワールド: VRChat は、生成 AI を使ったかどうかの申告を作者に求めています。
    新規のワールドには本人の答え (`ai_usage`) が必要です。更新では、ワールドに
    保存済みの内容がそのまま使われます。
  - サーバと Unity パッケージは同じリリースにそろえてください。古いプラグイン
    には、サーバが実アップロードを送らず `PLUGIN_UPDATE_REQUIRED` を返します
    (`dry_run` は影響を受けません)。

  許可のくわしい説明: `docs/INSTALL.ja.md` の「実 VRChat アップロードの許可」。
- **配信モード**: `UNITY_MCP_STREAM_MODE=1` で破壊系・公開系ツールをロックし、
  全出力のユーザーパスをマスクします (画面共有セッション用) —
  `docs/STREAMING.md`。
- **NDMF ベイク** はアバターの複製をベイクします。プレハブと、そのために
  作られた素材は `Assets/UnityMCP_Bakes/` に入り、元のアバターは変わりません。
  ベイクのたびにファイルが増えるので、要らなくなったものは消してください。

## 既知の問題

- `vrc_avatar_audit` の `textureMegabytes` はレンダラーから到達できる
  テクスチャのみ (下限値)。補完として `textureMegabytesAnimOnly` が
  アニメーションの ObjectReference カーブ経由のみで届くテクスチャ
  (Modular Avatar のマテリアル差し替え等) を合算します。この補完値は
  **未ベイクのアバターでは常に 0** です (MA の差し替えは NDMF ビルド時に
  初めてカーブになる) — `ndmf_bake_run` を実行し、返ってきた
  `outputPrefabPath` をそのまま監査してください (audit は資産パスを直接
  受け付けます)。

## インストール

最短: MCP コマンドに `npx -y tunasync-unity-mcp`、Unity 側に VCC/UPM
パッケージ — 詳細は `docs/INSTALL.ja.md` (日本語) / `docs/INSTALL.md` (英語)。
ソースから (パスはすべてリポジトリルート基準):

```bash
npm --prefix server install && npm --prefix server run build
```

MCP クライアントへの登録 (stdio): `node <repo>/server/build/index.js`。

Unity プロジェクトへのプラグイン導入 — 1 行・フォルダコピー無し:

```bash
powershell -ExecutionPolicy Bypass -File tools/install-to-project.ps1 -ProjectPath "C:\path\to\YourProject"
```

(UPM の `file:` 参照を 1 行追加するだけです)。VRC SDK / NDMF 連携は該当パッケージが
あるとき asmdef の versionDefines で自動的に有効化されます。素の Unity
プロジェクトでも動作します。

## 開発

- プロトコル契約: `docs/PROTOCOL.md` = `server/src/protocol.ts` =
  `package/.../Editor/Core/Protocol.cs` (3 つ全部変えるか、どれも変えないか)。
- テスト: `cd server && npm test` (vitest・モックプラグイン・Unity 不要)。
- ライブゲート: `tools/smoke-p1.mjs` (トランスポート)、`tools/smoke-p2.mjs`
  (eval/ジョブ/リロード)、`tools/smoke-p3-mcp.mjs` (MCP フルチェーン)。
  手順書: `docs/SMOKE_TEST_PROTOCOL.md`。

## ライセンス

v2 のコード (server/, package/, recipes/, tools/, docs/): MIT, (c) TunaSync
(`LICENSE` 参照)。開発リポジトリの `legacy-v1` ブランチには上流フォークの系譜
([swax/UnityMCP-VRC](https://github.com/swax/UnityMCP-VRC), CC BY-NC 4.0) が
ありますが、v2 はそのコードを一切含まず、このリリースツリーにも当該ブランチは
含まれません。
