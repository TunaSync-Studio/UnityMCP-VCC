# インストール — TunaSync Unity MCP

[English version](INSTALL.md)

先にバックアップを取り、Unity でプロジェクトを閉じて、入れ方を 1 つ選びます。

> Windows・Unity **2022.3** (2022.3.22f1 で検証)・Node.js 20.19 以上が必要です。
> AI は任意の C# を実行できます。変更履歴を残してください。実アップロード (`vrc_upload`) は二重ゲート
> (`confirm:true` **+** 人の許可) です。
> [画面共有の前に](STREAMING.md) · [安全のために](../README.ja.md)

## 1. Unity パッケージ

VCC または ALCOM で次の URL を使います。

```
https://tunasync-studio.github.io/UnityMCP-VCC/vpm/index.json
```

**VCC**

1. リポジトリ一覧で **TunaSync VPM** が有効か確認します。なければパッケージ設定に
   URL を追加するか、[VCC に追加するボタン](https://tunasync-studio.github.io/UnityMCP-VCC/) を押して登録します。
2. プロジェクトごとにパッケージ一覧を開き、**TunaSync Unity MCP** を追加します。
   導入済みの版を確認します。

**[ALCOM](https://vrc-get.anatawa12.com/alcom/)**

1. ALCOM のリポジトリ一覧で **TunaSync VPM** を探し、なければ URL を追加します。
   有効になっているか確認します。
2. 対象のプロジェクトを選び、**TunaSync Unity MCP** を追加します。
   保留中の変更を適用し、導入済みの版を確認します。

<details><summary>VCC を使わず Unity に入れる場合 (Git URL)</summary>

コマンドプロンプトで `git --version` を確認します。Unity から [Git 2.14.0 以上](https://docs.unity3d.com/2022.3/Documentation/Manual/upm-ui-giturl.html)
を使えるように、Git の導入や PATH の変更後は Unity Hub と Unity を起動し直します。
プロジェクトを開き、Package Manager で Git URL からパッケージを追加します。

```
https://github.com/TunaSync-Studio/UnityMCP-VCC.git?path=/package/com.tunasync.unity-mcp
```

更新は Package Manager で行います。更新の項目がなければ同じ URL をもう一度追加します。

</details>

### 初回起動

Unity でプロジェクトを開き、確認画面を読んで、同意する場合は **有効にする** (Enable)
を押します。選択はユーザーとプロジェクトごとに記録され、有効なら次回から自動で接続を受け付けます。

**有効にする** と **停止** は Unity との接続を切り替えます。接続前や停止中も AI は
レシピの検索、VCC の確認、`vrc-get` でのパッケージ変更、Unity の起動や終了ができます。
**強制終了すると未保存の作業が失われることがあります。**

- `Tools > TunaSync Unity MCP > Creator Console` の **停止** で接続を切れます。
  プロジェクト直下に `UnityMCP.disabled` を置いても停止します。Unity が応答できる間は
  1 秒ごとに、また書き込みの直前にも確認します。実行中のコードは変更を続けることがあります。
  ファイルを自分で削除した場合も、再開には **有効にする** を押してください。表示言語もここで切り替えられます。

<details><summary>自動テストの場合</summary>

画面なしで起動する時は、先に画面ありで有効にし、一度閉じます。
自動テスト用の複製では、その Unity だけに `UNITY_MCP_AUTOCONSENT=1` を設定できます。
画面の有無にかかわらず、初回に「有効」を**記録します**。以前の拒否や停止用ファイルは
優先されます。普段使うアカウント全体には設定しないでください。

</details>

## 2. MCP サーバー (AI クライアント側)

Unity と同じ PC の**コマンドプロンプト**で、1 行ずつ実行します。

```text
node --version
npx --version
```

Node.js 20.19 以上と npx の版を確認します。古い時や見つからない時は
[Node.js LTS](https://nodejs.org/ja/download) を npm と一緒に入れ、端末と AI を開き直して
再確認します。初回は `npx` がサーバーを取得することがあります。PowerShell で
`npx.ps1` が使えない時は `npx.cmd` を使います。

**アプリを 1 つ**選びます。Creator Console からもコピーできます。既存のファイルは
控えを取り、ほかの設定を残して保存し、アプリや拡張を起動し直します。

<details><summary>Claude Code</summary>

コマンドプロンプトで次の 1 行を 1 回だけ実行し、Claude Code を起動し直します。
`--scope user` を付けると、どのフォルダーで起動しても使えます。
別の Unity プロジェクトも編集できます。

```text
claude mcp add --scope user unity-mcp -- npx -y tunasync-unity-mcp
```

</details>

<details><summary>Codex (CLI・デスクトップ・IDE)</summary>

**Unity と同じ Windows PC、同じユーザー**で、コマンドかファイルの一方を使います。
**CLI** の新規登録はコマンドプロンプトで行います。

```text
codex mcp add unity-mcp -- npx -y tunasync-unity-mcp
```

**デスクトップ**ではこの PC の Codex を使い、**IDE 拡張**でもこの PC を選びます。
ファイルで設定する場合は `%USERPROFILE%\.codex\config.toml` に次の設定を追加します。
同じ見出しがあればその中を直します。

```toml
[mcp_servers.unity-mcp]
command = "npx"
args = ["-y", "tunasync-unity-mcp"]
```

長い処理には `tool_timeout_sec = 1300` を追加できます。
時間切れの時は再実行前に `job_status` を確認します。

</details>

<details><summary>Claude Desktop</summary>

`%APPDATA%\Claude\claude_desktop_config.json` を開きます。例を丸ごと使うのは新規作成時だけです。
`mcpServers` 内の `unity-mcp` だけを追加または更新し、項目はカンマで区切ります。
アプリは完全に終了してから開き直します。

```json
{ "mcpServers": { "unity-mcp": {
    "command": "npx", "args": ["-y", "tunasync-unity-mcp"] } } }
```

</details>

<details><summary>Cursor</summary>

作業フォルダーの `.cursor/mcp.json` と全体用の `%USERPROFILE%\.cursor\mcp.json` の
**どちらか一方**を使います。なければ作成します。`mcpServers` 内の `unity-mcp` だけを追加または更新します。

```json
{ "mcpServers": { "unity-mcp": {
    "type": "stdio", "command": "npx", "args": ["-y", "tunasync-unity-mcp"] } } }
```

</details>

ほかのアプリは方式を stdio、コマンドを `npx` とし、引数に `-y` と `tunasync-unity-mcp` を別々に入れます。

## 3. 使う

編集前に `unity_health_check` でパスを確認します。複数開いている場合は
`project` にプロジェクトのフォルダーのフルパスを指定します。

- Unity では `execute_editor_command` (C#)、`get_editor_state`、`scene_query`、
  `camera_capture`、VRChat では `vrc_avatar_audit`、`ndmf_bake_run`、
  `vrc_upload {dry_run:true}` が使えます。
- Unity を閉じても `find_recipe` でコードと説明を検索できます。
  Unity で名前を指定して実行できるのは C# 付きのレシピだけです。
- `vcc_project` で VCC の情報を確認できます。`vpm_manage` でのパッケージ変更には [vrc-get](https://github.com/vrc-get/vrc-get)
  (Unity 6 ベータ SDK では 1.10.0-beta.1 以上) が必要です。

## つながらない時

AI に `unity_health_check` を頼むか、`npx -y tunasync-unity-mcp doctor` を実行して
ください。開いている Unity ごとに、何が足りないかを言います。よくある理由:

- **まだ有効にしていない**: Unity に出ている画面で **有効にする** を押すか、
  `Tools > TunaSync Unity MCP > Enable For This Project` を選びます。
- **停止中** の場合は `Tools > TunaSync Unity MCP > Creator Console` で **有効にする** を押します。
- **`Tools > TunaSync Unity MCP` がない時**は読み込みを待ち、Console のスクリプトの
  エラーを直し、下の手順でこのプロジェクトのパッケージを確認します。
- **`PLUGIN_UPDATE_REQUIRED`** はプラグインに必要な機能がないという意味です。
- **Unity が確認の画面を出している / まだ読み込み中**: 答えるか、終わるのを待ちます。
- **AI がツールを知らない**: サーバーを登録したあと、AI クライアントを再起動します。

### 手元での点検結果

`doctor` の `unity` 行を見ます。`[WARN]` は要確認です。コマンドが成功しても
Unity に接続できていない場合があります。`[FAIL]` は表示された問題を直します。
指定したプロジェクトが見つからない時は、開いているものを確認します。
AI からの接続は `unity_health_check` で確かめます。

端末での点検にはその端末の設定が使われます。JSON は `--json` で出せます。
`--verbose` は名前やパスが出るので、画面共有中は使わないでください。認証用の鍵は表示されません。

## 更新のしかた

1. プロジェクトごとに、入れた時と同じ方法で**パッケージを新しくします**。
   - VCC または ALCOM: プロジェクトのパッケージ一覧で TunaSync Unity MCP を更新し、変更を適用します。
   - Git URL: Package Manager で更新するか、同じ URL を再度追加します。
   - 手元の `file:`: 保存してプロジェクトを閉じ、新しいパッケージのフォルダーを `-PackagePath` に
     指定して [導入スクリプト](../README.ja.md#インストール) を再実行します。
2. Unity に戻って読み込みを待ち、AI アプリを起動し直します。`npx` は、ふつうは新しい
   サーバーを自動で取得します。
3. AI に `unity_health_check` を頼み、`server.version` と `project.pluginVersion` が同じか
   確かめます。Unity が更新前の版なら、保存して開き直し、再確認します。

**`npx` のサーバーが古いままの時だけ**、登録済みの設定で `-y` の次の引数を
`tunasync-unity-mcp@X.Y.Z` に変えます。`X.Y.Z` はプラグインと同じ版です。
指定した版は更新のたびに直します。通常は指定しません。サーバーをソースから作った場合は、
同じ版のソースで作り直します。どちらも AI アプリを起動し直して再確認します。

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
- この接続を通して C# を実行するには、接続を有効にする必要があります。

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
