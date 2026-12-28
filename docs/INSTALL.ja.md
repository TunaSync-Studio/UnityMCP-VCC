# インストール — TunaSync Unity MCP

[English version](INSTALL.md)

2 つの部品で動きます: Unity **パッケージ** (プロジェクト側) と小さな
**MCP サーバー** (AI クライアント側)。それぞれ 1 コマンド / 1 リポジトリ登録
+ エディタでの初回同意クリック 1 回です。

> **要件 / 状態**: Windows・Unity **2022.3** (2022.3.22f1 で検証)・Node.js 20.19+。
> このツールは AI にエディタ内で任意の C# を実行させます — 必ずバージョン管理
> 下のプロジェクトで使ってください。実アップロード (`vrc_upload`) は二重ゲート
> (`confirm:true` **+** 人の許可) です。画面共有中は
> `UNITY_MCP_STREAM_MODE=1` で破壊系・公開系をロックできます
> (`docs/STREAMING.md`)。README の「インストール前に」も読んでください。

## 1. Unity パッケージ

### VCC / ALCOM (VRChat クリエイター — 推奨)

リポジトリを 1 回追加:

```
https://tunasync-studio.github.io/UnityMCP-VCC/vpm/index.json
```

VCC: Settings > Packages > Add Repository → URL を貼り付け。
その後、任意のプロジェクトの Manage Project で **TunaSync Unity MCP** を
インストール。

### 素の Unity (UPM git URL — VCC 不要)

Package Manager → `+` → *Add package from git URL*:

```
https://github.com/TunaSync-Studio/UnityMCP-VCC.git?path=/package/com.tunasync.unity-mcp
```

### 初回起動

パッケージが最初に読み込まれると、1 回だけダイアログが出ます:
「このプロジェクトで MCP ブリッジを有効にしますか?」→ **有効にする** (英語表示
では **Enable**) をクリック。そのプロジェクトではこれが唯一のクリックです
(同意はユーザー × プロジェクト単位)。以後はエディタと一緒に静かに起動します。

- 後から変更: `Tools > TunaSync Unity MCP > Creator Console` (即時有効/停止ボタン・
  日本語表示切替もここ) またはプロジェクト直下に `UnityMCP.disabled` を置く。
- CI / ヘッドレス: 環境変数 `UNITY_MCP_AUTOCONSENT=1`。

## 2. MCP サーバー (AI クライアント側)

Node.js 20.19 以上が必要です。

**Claude Code**

```bash
claude mcp add unity-mcp -- npx -y tunasync-unity-mcp
```

**OpenAI Codex CLI**

```bash
codex mcp add unity-mcp -- npx -y tunasync-unity-mcp
```

ChatGPT デスクトップアプリ・Codex CLI・Codex IDE 拡張は同じ MCP 設定を
共有します。デスクトップ / IDE では **Settings > MCP servers > Add server**
から **STDIO** を選び、command=`npx`、arguments=`-y`,
`tunasync-unity-mcp` として保存後に再起動してください。NDMF / アップロードの
長い待機を行う場合は、`~/.codex/config.toml` に生成された
`[mcp_servers.unity-mcp]` テーブルへ `tool_timeout_sec = 1300` を追加できます。
待機がタイムアウトしてもジョブは継続し、`job_status` で確認できます。

**Claude Desktop** — `claude_desktop_config.json`:

```json
{ "mcpServers": { "unity-mcp": {
    "command": "npx", "args": ["-y", "tunasync-unity-mcp"] } } }
```

**Cursor / その他の MCP クライアント**: 同じコマンド
(`npx -y tunasync-unity-mcp`、stdio トランスポート)。

Creator Console のクライアント別設定ボタンで Codex / Claude / Cursor 用の設定を
クリップボードに取れます。

MCPセッションを起動せずに、読み取り専用のローカル事前診断もできます:

```bash
npx -y tunasync-unity-mcp doctor
```

自動化用JSONは`--json`、ローカルのプロジェクト名/pathまで確認する場合だけ
`--verbose`を付けます。既定出力はそれらを省き、registry tokenは常に出しません。

## 3. 使う

1. Unity プロジェクトを開く (ブリッジは自動起動 — 気になるなら
   `Tools > TunaSync Unity MCP > Creator Console`)。
2. AI に話しかけるだけ。`unity_health_check` で接続確認。以降:
   `execute_editor_command` (エディタ内で C# 実行)、`get_editor_state`、
   `scene_query`、`camera_capture`、`find_recipe` (412 本のレシピ。名前で
   実行できる C# と説明)、VRChat プロジェクトなら `vrc_avatar_audit`、`ndmf_bake_run`、
   `vrc_upload {dry_run:true}`。
3. **エディタを起動していなくても** `vcc_project` (プロジェクト一覧・
   パッケージ確認) と `vpm_manage` (パッケージの追加/更新・プロジェクト作成) は
   動きます。`vpm_manage` には [vrc-get](https://github.com/vrc-get/vrc-get) が
   必要です。VRChat の Unity 6 ベータ SDK を使うプロジェクトでは、1.10.0-beta.1
   以降を使ってください。

エディタの起動順は問いません — サーバーが起動中のエディタを自動発見します
(複数プロジェクト同時も可。`project` パラメータで選択)。

## つながらない時

AI に `unity_health_check` を頼むか、`npx -y tunasync-unity-mcp doctor` を実行して
ください。開いている Unity ごとに、何が足りないかを言います。よくある理由:

- **まだ有効にしていない**: Unity に出ている画面で **有効にする** を押すか、
  `Tools > TunaSync Unity MCP > Enable For This Project` を選びます。
- **メニューに `Tools > TunaSync Unity MCP` が無い**: このプロジェクトにパッケージが
  入っていない (VCC > Manage Project で追加)、またはスクリプトにコンパイルエラーが
  あります。エラーがあると、Unity は新しいプラグインを読み込みません。Console の
  赤いエラーを先に直してください。
- **Unity が確認の画面を出している / まだ読み込み中**: 答えるか、終わるのを待ちます。
- **AI がツールを知らない**: サーバーを登録したあと、AI クライアントを再起動します。

## 更新のしかた

両方を更新して、同じリリースにそろえます。

1. **Unity パッケージ**: VCC → Manage Project → **TunaSync Unity MCP** を更新。
   Unity を開いたまま更新した時は、Unity の画面を 1 度クリックします。そこで新しい版に
   入れ替わります。
2. **サーバー**: MCP クライアントのセッションを再起動または再接続 (Claude Code は
   `/mcp` reconnect)。このとき `npx` が最新版を取ってきます。

MCP クライアントはツール一覧を**クライアントセッションの接続時に 1 回だけ**
取得します。再起動しないと古いツール説明を使い続け、新しいパラメータが
「Input validation error」で弾かれることがあります。`unity_health_check` は
`server:{version, build, pid, startedAt}` とプラグインの版を返すので、どのビルドが
応答したかは常に確認できます。

## セキュリティモデル

- ブリッジは **127.0.0.1 のみ**でリッスンします。ブリッジ自体はネットワークに
  何も公開せず、テレメトリも送りません (実 `vrc_upload` の公開は VRC SDK 経由で
  VRChat と通信し、`npx` は npm からサーバーパッケージを取得します — それらは
  呼び出し側自身のネットワーク操作です)。
  AI に見せた内容 (ファイルの中身、ログ、撮った写真など) は、お使いの AI サービスへ
  送られます。
- フレーム接続には、あなたの OS ユーザーしか読めないファイルに置かれた
  セッショントークンの提示が必要です — 共有マシンの他 OS ユーザーのプロセスは
  接続できません (あなた自身のユーザーや管理者として動くプロセスはその
  ファイルを読めます。トークン不要の HTTP ヘルスピークは意図的に読み取り専用の
  状態 JSON をローカルの任意プロセスへ返します)。
- AI がエディタで C# を実行できるのは、**あなたがそのプロジェクトでブリッジを
  有効化し、自分で MCP クライアントを設定した後**だけです。

## 実 VRChat アップロードの許可

実 `vrc_upload` には `confirm:true` **に加えて**、人の許可が必要です。方法は 2 つ
あり、Unity の **Tools > TunaSync Unity MCP > Creator Console > VRCアップロード
安全ゲート** で選びます。MCP から許可する手段はありません。

### 毎回ボタンを押す

どの PC も、最初はこの方法です。そこの **アップロード1回を許可** を押します (許可の
前に、もう一度確認が出ます)。リポジトリがあるなら `tools/arm-vrc-upload.bat` でも
よく、マーカーファイルを自分で作ることもできます:

```powershell
New-Item -Force -ItemType File "$env:LOCALAPPDATA\UnityMCP\arm\vrc-upload.arm"
```

30 分で失効します。次の実アップロードの途中、VRChat SDK と必要な型の準備が
できて、何かを変更・組み立てる直前に、Unity 側のプラグインが消費します。
それより前の準備段階での失敗 (SDK のコントロールパネルにログインしていない、
SDK が無い など) では消費されません。組み立てに進んだ後に失敗した場合は消費
されるので、再試行の前に arm し直してください。それより前に拒否された呼び出し
(`confirm` が無い、プラグインが古い、使える arm が無い — この場合は SDK の
コントロールパネルを開く前に拒否されます) と `dry_run` でも消費されません。
**AI に作らせないでください** — 人間がボタンに触れたこと自体が、このゲートの
意味です。

「arm claim lock is held」で実アップロードが拒否され続ける場合 (エディタが
異常終了した後など) は、Creator Console で許可を解除してから arm し直すか、
`tools/arm-vrc-upload.bat` を実行してください。どちらも arm ファイルと同じ
場所に残った `vrc-upload.arm.lock` を削除します。

### チャットで許可する (2.7.0)

いつもチャットで「上げて」と頼んでいるなら、**これからはチャットの許可で上げる…**
を 1 回押してください。この PC のあなたのユーザーの、すべてのプロジェクトで有効で、
元に戻すまで続きます。その後は、こうなります:

1. AI が点検 (`dry_run`) をします。エラーが無ければ、その答えに番号 (`ticket`) が
   付きます。
2. アップロードの時に、AI が、あなたの言葉とその番号を渡します。番号が使えるのは、
   同じシーン・オブジェクト・ID・プラットフォーム・指定の 1 回だけで、60 分以内、
   Unity を閉じるまでです。VRChat に届くのは、アップロードを始めた時のシーンの中身
   です。SDK が断る物が無いかは、その時にもう一度調べます。

あなたの言葉がこのアップロードを指しているかどうかは、AI にしか分かりません。AI には、
言葉は、言った物に 1 回だけ使えると伝えてあり、点検のたびに、前のアップロードに使った
言葉も知らせます。
Creator Console の一覧には、最近のアップロードの結果と、あなたの言葉が残ります。

上げられる物は変わりません。自分の、非公開の物だけで、何かを公開にすることは
ありません。同じ物を最後に上げたのが、プロジェクトの別のコピーや別のシーンだった時は、
点検が知らせます。

**VRChat 自身の確認。** VRChat の SDK も、コンテンツの権利を持っていることの確認を、
コントロールパネルの画面で人に求めます。Unity を起動するたびに、物ごとに 1 回で、
更新でも出ます。切り替える時に、この VRChat の文を表示します。オンにすると、チャットで
許可する物すべてについて、これを保証したことになります。あなたの同意を VRChat が
すでに記録している物では、この画面はもう出ません。新しい物では今までどおり出て、
だれかが PC で OK を押すまで、アップロードは待ちます。毎回ボタンを押す方法では、
今までどおり出ます。

### 置き場所

`%LOCALAPPDATA%\UnityMCP\arm` です (macOS/Linux は `~/.local/share/UnityMCP/arm`。
`$XDG_DATA_HOME` を設定している場合はその下)。`vrc-upload.arm` が「1回を許可」、
`vrc-upload.arm.chat` が切り替え、`vrc-upload.arm.history` が最近 200 回分の一覧で、
一覧はいつ消してもかまいません。どこにも送りません。

`UNITY_MCP_ARM_FILE` (絶対パスのみ。相対パスは無視されます) で `vrc-upload.arm` と
残りの 2 つの場所を、`UNITY_MCP_ARM_TTL_MIN` (分。最大 1440) で「1回を許可」の期限を
変えられます。Unity エディタの環境に設定してください。`tools/*-vrc-upload.bat` も
`UNITY_MCP_ARM_FILE` に従います。macOS で Unity Hub から起動したエディタは、シェル
だけで設定した変数を引き継ぎません。

### 実アップロードがすること

- 扱うのは、サインイン中の VRChat アカウントの**非公開**のものだけです。公開中の
  ものの更新は拒否し、新規は非公開で作り、何かを公開にすることはありません。
- **新規のワールドには、生成 AI を使ったかどうかの本人の申告が必要です**。
  [VRChat がワールドの作者全員に求めている](https://creators.vrchat.com/worlds/ai-usage-disclosure/)
  ためです。当てはまるものを AI に伝えてください: `assets` (見た目や音)、`code`
  (スクリプトやシェーダー)、`other` (そのほか。例: エディタで作業する AI
  エージェント)、`none` (使っていない)。これが `ai_usage` になり、
  `ai_usage_details` に説明も付けられます。既定値はありません。更新では、
  ワールドに保存済みの内容がそのまま使われます。変えるときは VRChat SDK の
  コントロールパネル (Builder > AI Usage) で変えてください。
- `dry_run:true` は、アップロードせずに検査だけを行います。VRChat 側に保存
  されている内容は見えません。
- 1 回のアップロードは 1 つのプラットフォーム分 (Unity で選んでいるもの) です。
  どれかは返答に出ます。Quest と Android の人にも見せるには、ビルドターゲットを
  Android に変えて、もう一度アップロードしてください。
- VRChat 側に新しいファイルが載ったのを確かめてから、成功と報告します。更新
  すると前の版と入れ替わり、このツールでは元に戻せません。
- Unity 6 のエディタからの実アップロードは拒否します。一度 Unity 6 から上げた
  ものは、Unity 2022 から更新できなくなるためです。
