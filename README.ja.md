# TunaSync Unity MCP (v2)

[English README is here / 英語版 README](README.md)

![TunaSync Unity MCP](docs/banner.png)

Unity Editor を AI から操縦する MCP ブリッジ — VRChat のアバター・ワールド制作のために作られています。
2026-08 に全面書き直し (v2)。旧 426 ツール構成のフォーク系譜は開発リポジトリの
`legacy-v1` ブランチにあり、このリリースには含まれません。

> 非公式のコミュニティツールです。VRChat 社・Unity 社とは無関係です。

## クイックスタート

**1 — VCC または ALCOM**

先にバックアップを取り、Unity でプロジェクトを閉じます。使うアプリのリポジトリ一覧で
**TunaSync VPM** を有効にします。なければ次の URL を登録します。
VCC では [追加ボタン](https://tunasync-studio.github.io/UnityMCP-VCC/) も使えます。

```
https://tunasync-studio.github.io/UnityMCP-VCC/vpm/index.json
```

次に**プロジェクトごとに** **TunaSync Unity MCP** を追加します。保留中の変更を適用し、
導入済みの版を確認します。[アプリ別の手順](docs/INSTALL.ja.md)

**2 — AI アプリを 1 つ設定します**

コマンドプロンプトで `node --version` (20.19 以上) と `npx --version` を確認します。
見つからない場合や Node.js が古い場合は [AI 側の設定](docs/INSTALL.ja.md#2-mcp-サーバー-ai-クライアント側) を見ます。
Cursor、Claude Desktop、Codex のアプリや拡張の手順もそちらにあります。

コマンドを使う場合は、コマンドプロンプトで次の **1 つだけ** を 1 回実行します。
どのフォルダーで起動しても使えます。別の Unity プロジェクトも編集できます。

Claude Code

```text
claude mcp add --scope user unity-mcp -- npx -y tunasync-unity-mcp
```

OpenAI Codex CLI

```text
codex mcp add unity-mcp -- npx -y tunasync-unity-mcp
```

**3 —** Unity で開き、同意する場合は **有効にする** を押します。編集前に AI に
`unity_health_check` を頼み、目的のプロジェクトのパスか確認します。
[つながらない時](docs/INSTALL.ja.md#つながらない時)

<details><summary>Tools &gt; TunaSync Unity MCP がない時や更新を求められた時</summary>

Unity の読み込みを待ち、Console にスクリプトのエラーがあれば直します。
`PLUGIN_UPDATE_REQUIRED` は接続先のプラグインに必要な機能がないという意味です。
選んだプロジェクトでパッケージを確認します。

- **VCC または ALCOM** では、そのプロジェクトで TunaSync Unity MCP を追加または更新し、変更を適用します。
- **Git URL** なら Unity の Package Manager で更新するか、[同じ URL](docs/INSTALL.ja.md) を再度追加します。
- **手元の `file:`** なら参照先を確認します。新版や移動先を使う時は保存してプロジェクトを閉じます。
  [導入スクリプト](#インストール) の `-PackagePath` に新しいパッケージのフォルダーを指定して再実行します。

読み込み後、再度 `unity_health_check` で [版を確認します](docs/INSTALL.ja.md#更新のしかた)。

</details>

AI アプリを使わず手元で点検することもできます。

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
- `Tools > TunaSync Unity MCP > Creator Console` の **停止** で接続を切れます。
  プロジェクト直下に `UnityMCP.disabled` を置いても停止します。Unity が応答できる間は
  1 秒ごとに、また書き込みの直前にも確認します。実行中のコードは変更を続けることがあります。
  ファイルを自分で削除した場合も、再開には **有効にする** を押してください。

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
開く前に完了します。配信モードでは、一覧の読み取りも含めて両方のツールがロックされます。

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
(C# 付きが 367 本、説明や案内だけのものが 45 本)。`find_recipe` でどちらも検索できます。
英語や「ミラー」などの身近な日本語で探し、名前をそのまま渡すと全文を読めます。
`execute_editor_command {recipe, args}` で名前を指定して実行できるのは C# 付きだけです。
引数の間違いや不足は実行前に知らせます。コードを書き換えて
`execute_editor_command {code}` でも使えます。実行するとプロジェクトが変わることが
あるので、先に中身を確認してください。どのレシピも MCP リソース
(`recipe://<category>/<name>`) として読めます。
コード付きのレシピは、2.7.0 で全部、Unity 2022.3 と
6000.0 でコンパイルし、試験用のプロジェクトで動かしました。

## インストール前に — できること・状態・AI に何を許すことになるか

- **これは何か**: AI アシスタントに **Unity Editor 内で任意の C# を実行させる**
  MCP ブリッジです (それが `execute_editor_command` とレシピ群の本質です)。
  エディタスクリプトのコンソールを人に渡すのと同じと考えてください。
  エディタスクリプトにできること — アセットの変更・削除・ビルド実行 — は
  すべて到達可能です。変更されてもよいプロジェクトでのみ有効化し、必ず
  バージョン管理下に置き、AI が信頼できないコンテンツ (Web ページ・
  インポートしたファイル) から読んだ指示に影響され得ることを意識してください。
- **有効にする** と **停止** は Unity との接続を切り替えます。接続はこの PC 内だけで、
  自分のユーザーの認証用の鍵が必要です。接続前や停止中も AI はレシピの検索、
  VCC のプロジェクトの確認、`vrc-get` でのパッケージ変更、Unity の起動や終了ができます。
  **強制終了すると未保存の作業が失われることがあります。**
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
  実アップロードは 2026-12-30 に VRChat SDK 3.10.7 で検証しました。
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
- **配信前に**、今あるサーバーの設定に `UNITY_MCP_STREAM_MODE=1` を追加します。
  隠すプロジェクト名は正確に `UNITY_MCP_STREAM_MASK` に書き、`;` で区切ります。
  制限のない接続を無効にしてアプリを再起動し、接続ごとに `vcc_project` の `list` を
  頼みます。`STREAM_MODE_LOCKED` が出ることを確認してください。端末の `doctor` は
  その端末の環境変数を使います。画像、Unity の画面、AI の履歴に見せたくない情報が
  ないかも確認します。[配信の手順](docs/STREAMING.md)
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

通常の導入は [日本語の手順](docs/INSTALL.ja.md) / [English](docs/INSTALL.md) を見てください。
ソースから作る場合は `server` と `tools` があるフォルダーで始めます。
Windows PowerShell では 1 行ずつ実行し、エラーが出たら先に直します。

```powershell
npm.cmd --prefix server install
npm.cmd --prefix server run build
```

macOS や Linux では `npm.cmd` の代わりに `npm` を使います。
`node ./server/build/index.js doctor` で動作を確認します。AI には方式 `stdio`、
コマンド `node`、引数に `server\build\index.js` のフルパスを 1 つ登録します。
例は `C:\Unity Tools\server\build\index.js` です。自分の場所に置き換えてください。
JSON に書く時は `\` を `\\` と書きます。

Windows でテスト用プロジェクトを閉じます。引用符は残し、パスをその `Assets` と
`Packages` があるフォルダーに置き換え、先ほどと同じ場所で実行します。

```powershell
powershell -ExecutionPolicy Bypass -File tools/install-to-project.ps1 -ProjectPath "C:\path\to\YourProject"
```

UPM の `file:` でこのフォルダーを参照するため、移動や削除はしないでください。
参照を外すには、同じコマンドの末尾に `-Remove` を付けます。パッケージの
フォルダーがなくても外せます。変更前の控えは `Packages` の `manifest.json.bak-*` です。

VRC SDK / NDMF 連携は該当パッケージが
あるとき asmdef の versionDefines で自動的に有効化されます。素の Unity
プロジェクトでも動作します。

## 開発

- プロトコル契約: `docs/PROTOCOL.md` = `server/src/protocol.ts` =
  `package/.../Editor/Core/Protocol.cs` (3 つ全部変えるか、どれも変えないか)。
- テストは Windows で `npm.cmd --prefix server test`、ほかでは `npm --prefix server test`
  を使います (Vitest・模擬プラグイン・Unity 不要)。
- ライブゲート: `tools/smoke-p1.mjs` (トランスポート)、`tools/smoke-p2.mjs`
  (eval/ジョブ/リロード)、`tools/smoke-p3-mcp.mjs` (MCP フルチェーン)。
  手順書: `docs/SMOKE_TEST_PROTOCOL.md`。

## ライセンス

v2 のコード (server/, package/, recipes/, tools/, docs/): MIT, (c) TunaSync
(`LICENSE` 参照)。開発リポジトリの `legacy-v1` ブランチには上流フォークの系譜
([swax/UnityMCP-VRC](https://github.com/swax/UnityMCP-VRC), CC BY-NC 4.0) が
ありますが、v2 はそのコードを一切含まず、このリリースツリーにも当該ブランチは
含まれません。
