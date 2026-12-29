# Streaming mode (配信モード)

## Before you share your screen / 配信前の確認

1. In your AI app, set these environment variables on the **existing**
   `unity-mcp` server. Replace the example names with the exact project names
   to hide, matching case. Separate them with `;`. The default mask hides
   user names in home folder paths only.
2. Disable other unrestricted Unity entries, close unused clients and restart
   the app. A second entry leaves the first one active.
3. Ask **each connection** to run `vcc_project` with action `list`.
   Wait for `STREAM_MODE_LOCKED` before going live. A list means the connection
   is still unrestricted.

```
UNITY_MCP_STREAM_MODE=1
UNITY_MCP_STREAM_MASK=ProjectA;ProjectB
```

1. AI アプリで、**今ある** `unity-mcp` の設定に上の環境変数を追加します。
   自動で隠れるのは個人フォルダーのパスにあるユーザー名です。隠したいプロジェクト名は
   大文字と小文字も合わせ、例の名前と入れ替えます。複数なら `;` で区切ります。
2. 設定を増やすだけでは元の接続が残ります。制限のない接続を無効にし、使わない
   アプリを閉じてから、使うアプリを再起動します。
3. **接続ごとに**「`vcc_project` で `list` を実行して」と頼みます。
   一覧が出たら制限が効いていません。すべてで `STREAM_MODE_LOCKED` を確認してから配信します。

## What it does

| Surface | Behavior when enabled |
|---|---|
| `execute_editor_command` | **Locked** (`[STREAM_MODE_LOCKED]`) — arbitrary C# = arbitrary side effects |
| `ndmf_bake_run` | **Locked** — writes assets |
| `vrc_upload` | **Locked entirely**, including `dry_run` (publishing surface stays zero) |
| `vpm_manage` | **Locked** — modifies projects / shells out |
| `unity_editor` | **Locked** — editor process control |
| `asset_import` | **Locked** — writes into the project (can overwrite assets) |
| `native_dialog` | **Locked** — presses a button in the editor (can let a blocked operation continue) |
| `vcc_project` | **Locked** — even a list can reveal project names |
| `session_lease {action:"takeover"}` | **Locked** — cannot steal another session's write lease; `acquire/release/status` still work |
| All other tools (`get_editor_state`, `scene_query`, `camera_capture`, `get_logs`, `find_recipe`, `unity_health_check`, `job_status`, `job_cancel`, `vrc_avatar_audit`, `vrc_menu`) | Available |
| Tool results, error text, progress messages, `recipe://` resource reads | The user-name segment of `X:\Users\<name>` (any slash style, any case, JSON-escaped too; names with spaces are masked whole), `\\host\Users\<name>`, `/Users/<name>` and `/home/<name>` → `****`, + every `UNITY_MCP_STREAM_MASK` term → `****` |

A locked call is refused **before** anything is sent to the Unity plugin.

表の **Locked** は Unity に届く前に止まります。**Available** は使えます。
結果やエラー、進み具合、レシピの本文では、上の対象が `****` に置き換わります。

## What can still show / 映るもの

- `doctor` in a terminal uses that terminal's variables. It cannot verify
  the AI connection. Masks replace literal text, even inside other words.
  Check images, Unity windows and client history before sharing. Other
  servers and direct TCP connections have their own access. Keep viewer
  comments out of AI prompts.
- 端末の `doctor` はその端末の環境変数を使うため、AI の接続の確認には使えません。
  指定した文字列は単語の一部でも隠れます。画像、Unity の画面、AI の履歴は
  配信前に確認します。別のサーバーや直接の TCP 接続は対象外です。
  視聴者のコメントをそのまま AI に渡さないでください。

## Optional PowerShell example / PowerShell を使う場合

Only if the app passes these variables to the server, you can start Claude
Code this way in its usual folder. Replace the names, check the lock as
above and close this window afterwards.

環境変数がサーバーに引き継がれる場合は、いつものフォルダーで次のように Claude Code を
起動できます。名前を入れ替え、上の手順で制限を確認し、終了後はこの画面を閉じます。

```powershell
$env:UNITY_MCP_STREAM_MODE = "1"
$env:UNITY_MCP_STREAM_MASK = "ProjectA;ProjectB"
claude
```

## Emergency stop

Click **Stop** in `Tools > TunaSync Unity MCP > Creator Console` to disconnect
in any stream mode. You can also create `UnityMCP.disabled` in the project
folder. Unity checks once a second while it can respond and again before a
write. Code already running can still make changes. Click **Enable** to
restart, even if you removed the file.
