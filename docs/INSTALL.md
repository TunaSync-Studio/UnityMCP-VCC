# Install — TunaSync Unity MCP

[日本語版はこちら / Japanese version](INSTALL.ja.md)

Back up the project, close it in Unity and choose one installation method.

> Windows, Unity **2022.3** (tested on 2022.3.22f1), Node.js 20.19+.
> AI can run any C# in Unity. Use version control. A real `vrc_upload` is
> double-gated: `confirm:true` **plus** the permission of a person.
> [Before sharing your screen](STREAMING.md) · [Safety](../README.md)

## 1. Unity package

Use this repository URL with VCC or ALCOM.

```
https://tunasync-studio.github.io/UnityMCP-VCC/vpm/index.json
```

**VCC**

1. Check that **TunaSync VPM** is enabled in the repository list. If missing,
   add the URL in package settings or use the [VCC button](https://tunasync-studio.github.io/UnityMCP-VCC/) and confirm.
2. For each project, open its package list, add **TunaSync Unity MCP** and
   check the installed version.

**[ALCOM](https://vrc-get.anatawa12.com/alcom/)**

1. Check **TunaSync VPM** in ALCOM's repositories. Add the URL if missing
   and make sure it is enabled.
2. Select your project, add **TunaSync Unity MCP**, apply pending changes
   and check the installed version.

<details><summary>Plain Unity without VCC (Git URL)</summary>

Check `git --version` in Command Prompt. Unity needs [Git 2.14.0 or newer on PATH](https://docs.unity3d.com/2022.3/Documentation/Manual/upm-ui-giturl.html).
After installing Git or changing PATH, restart Unity Hub and Unity.
Open the project in Unity. In Package Manager, add a package by Git URL.

```
https://github.com/TunaSync-Studio/UnityMCP-VCC.git?path=/package/com.tunasync.unity-mcp
```

To update, use Package Manager's update option if available, or add the same URL again.

</details>

### First launch

Open the project in Unity. Read the prompt and choose **Enable** if you agree.
Unity saves your choice per user and project. If enabled, it listens at startup.

**Enable and Stop control the Unity connection.** Even when disconnected,
the AI can search recipes, inspect VCC projects, change packages on disk
with `vrc-get` and start or close Unity. **Forcing Unity to quit can lose unsaved work.**

- Click **Stop** in `Tools > TunaSync Unity MCP > Creator Console` to disconnect.
  You can also create `UnityMCP.disabled` in the project folder. Unity checks once
  a second while it can respond and again before a write. Code already running
  can still make changes. Click **Enable** to restart, even if you removed the file.

<details><summary>Unattended tests</summary>

Headless Unity cannot ask. First enable the bridge in the editor and close it.
For unattended tests on a disposable copy, `UNITY_MCP_AUTOCONSENT=1` in the
Unity process **saves** an initial Yes, even in the GUI. It cannot override
a previous No or a disabled marker. Avoid setting it for your whole account.

</details>

## 2. MCP server (your AI client)

In **Command Prompt** on Unity's Windows PC, run each line.

```text
node --version
npx --version
```

Expect Node.js 20.19+ and an npx version. If missing or old, install [Node.js LTS](https://nodejs.org/en/download)
with npm, reopen Command Prompt and your AI app, then recheck. `npx` may download
the server. If PowerShell blocks `npx.ps1`, use `npx.cmd`.

Choose **one** app. Creator Console can copy these settings. Back up existing
files, keep other entries, save and restart the app or extension.

<details><summary>Claude Code</summary>

Run this line once in Command Prompt, then restart Claude Code. With
`--scope user` it works in every folder where you start Claude Code. The
tools can edit any of your Unity projects.

```text
claude mcp add --scope user unity-mcp -- npx -y tunasync-unity-mcp
```

</details>

<details><summary>Codex (CLI, desktop or IDE)</summary>

Use **the Windows PC and user running Unity**. Choose the command or the file.
For a new **CLI** entry, run this in Command Prompt.

```text
codex mcp add unity-mcp -- npx -y tunasync-unity-mcp
```

**Desktop** — Use local Codex. **IDE extension** — Select this local PC.
For file setup, add or edit this section in `%USERPROFILE%\.codex\config.toml`.

```toml
[mcp_servers.unity-mcp]
command = "npx"
args = ["-y", "tunasync-unity-mcp"]
```

For long jobs you can add `tool_timeout_sec = 1300` here. Check `job_status` after a timeout.

</details>

<details><summary>Claude Desktop</summary>

Edit `%APPDATA%\Claude\claude_desktop_config.json`. Use the full example
only for a new file. In `mcpServers`, add or update only `unity-mcp`.
Separate entries with commas. Quit the app fully before reopening.

```json
{ "mcpServers": { "unity-mcp": {
    "command": "npx", "args": ["-y", "tunasync-unity-mcp"] } } }
```

</details>

<details><summary>Cursor</summary>

Choose **one** file, `.cursor/mcp.json` in the workspace or
`%USERPROFILE%\.cursor\mcp.json` for all workspaces. Create it if missing.
In `mcpServers`, add or update only `unity-mcp`.

```json
{ "mcpServers": { "unity-mcp": {
    "type": "stdio", "command": "npx", "args": ["-y", "tunasync-unity-mcp"] } } }
```

</details>

Other apps use stdio, command `npx` and separate arguments `-y` and `tunasync-unity-mcp`.

## 3. Use it

Ask for `unity_health_check` and check the project path before editing.
With several editors open, give the full folder path as `project`.

- In Unity, try `execute_editor_command` (C#), `get_editor_state`, `scene_query`,
  `camera_capture` or, for VRChat, `vrc_avatar_audit`, `ndmf_bake_run`,
  `vrc_upload {dry_run:true}`.
- `find_recipe` searches code and notes, even with Unity closed. Only entries
  containing C# can run by name in Unity.
- `vcc_project` reads VCC projects. `vpm_manage` changes packages with [vrc-get](https://github.com/vrc-get/vrc-get)
  (1.10.0-beta.1 or newer for the Unity 6 beta SDK).

## If it does not connect

Ask your AI for `unity_health_check`, or run `npx -y tunasync-unity-mcp doctor`.
For every Unity editor that is open, they say what is missing. The usual reasons:

- **Not enabled yet**: press **Enable** in the window that Unity shows, or choose
  `Tools > TunaSync Unity MCP > Enable For This Project`.
- **Stopped**: click **Enable** in `Tools > TunaSync Unity MCP > Creator Console`.
- **Missing `Tools > TunaSync Unity MCP`** — Wait for Unity to load, fix script
  errors in Console and check the package in this project as described below.
- **`PLUGIN_UPDATE_REQUIRED`** means the plugin lacks a required feature.
- **Unity shows a dialog, or is still importing**: answer it, or wait.
- If tools are missing, restart the AI app after registration.

### Reading the local check

Read the `unity` line from `doctor`. A warning (`[WARN]`) needs attention
even if the command succeeded. Unity may still be disconnected. For `[FAIL]`,
fix the reported problem. If the selected project is missing, check which
project is open. Confirm the connection in your AI app with `unity_health_check`.

The terminal uses its own settings. Add `--json` for JSON. `--verbose` can
show names and paths, so keep it off screen. Registry tokens are omitted.

## Updating

1. **Update the package** in each project, the way you installed it.
   - VCC or ALCOM: update TunaSync Unity MCP in the project's package list and
     apply the changes.
   - Git URL: update in Package Manager or add the same URL again.
   - Local `file:`: save and close the project. Rerun the [installer](../README.md#install)
     with `-PackagePath` pointing to the new package folder.
2. Return to Unity, wait for loading and restart the AI app. `npx` normally
   gets the new server by itself.
3. Ask for `unity_health_check` and compare `server.version` with `project.pluginVersion`.
   If Unity still shows the previous version, save, reopen it and check again.

**Only if the `npx` server stays older**, edit the existing entry. Keep `-y`
and change the next argument to `tunasync-unity-mcp@X.Y.Z`, with the plugin's
release number for `X.Y.Z`. Change it again with each update. Normally leave
the version off. If you built the server from source, rebuild it from the
matching release. Then restart the AI app and check again.

## Security model

- The bridge listens on **127.0.0.1 only**; the bridge itself exposes
  nothing to the network and sends no telemetry. (Real `vrc_upload`
  publishing talks to VRChat through the VRC SDK, and `npx` fetches the
  server package from npm — those are the callers' own network actions.)
  What the assistant asks for (file contents, logs, pictures of the scene) goes to
  the AI service that your client uses.
- Framed connections must present a per-session token that lives in a file
  only your OS user can read — processes running as other OS users on a
  shared machine can't attach. (Anything running as *your* user or as
  admin can read that file; the tokenless HTTP health peek intentionally
  serves read-only status JSON to any local process.)
- Running C# through this connection requires the bridge to be enabled.

## Permitting a real VRChat upload

A REAL `vrc_upload` needs `confirm:true` **plus** the permission of a person.
There are two ways, and you choose in Unity: **Tools > TunaSync Unity MCP >
Creator Console > VRC upload safety gate**. No MCP method can do that for you.

### With a button for every upload

Every PC starts with this. Press **Arm one upload** there; it asks once more
before it permits anything. From a repo checkout, you can instead run
`tools/arm-vrc-upload.bat`, or create the marker file yourself:

```powershell
New-Item -Force -ItemType File "$env:LOCALAPPDATA\UnityMCP\arm\vrc-upload.arm"
```

It expires after 30 minutes. The Unity plugin consumes it during the next
real upload, once the VRChat SDK builder and the types it needs are ready
and before anything is changed or built: a setup failure before that point
(SDK control panel not logged in, SDK missing) leaves it in place, while an
attempt that goes on to build uses it up even if the build or upload then
fails — arm again before retrying in that case. Calls refused earlier
(missing `confirm`, outdated plugin, no usable arm — refused before the SDK
control panel is even opened) and `dry_run` leave it in place too. Never let
the AI create it — the whole point is that a human touched the button.

If real uploads keep being refused with "arm claim lock is held" (for
example after an editor crash), disarm and arm again in Creator Console, or
run `tools/arm-vrc-upload.bat`; both remove the leftover
`vrc-upload.arm.lock` next to the arm file.

### With your approval in the chat (2.7.0)

If you tell the assistant in the chat to upload something anyway, press
**Approve uploads in the chat from now on…** once. It holds for all projects of
your user on this PC until you switch it back. From then on:

1. The assistant does a dry run. Without errors, its answer contains a ticket.
2. For the upload it hands over your own words and that ticket. The ticket is
   good for one upload of the same scene, object and ID, for the same platform and
   with the same parameters, for 60 minutes and until Unity is closed. VRChat gets
   the scene as it is when the upload starts; what the SDK would refuse is checked
   once more at that point.

Whether your words mean this upload, only the assistant can tell. It is told that
they count for what they name, once, and a dry run reminds it of the words that the
last upload was made for. The Creator Console lists the last uploads with their
result and your words.

What can be uploaded stays the same: only your own private content, and nothing
is ever made public. A dry run warns when the last upload of the same content came
from another copy of the project or another scene.

**VRChat's own question.** The SDK also wants a person to certify the rights to the
content, in a window of its control panel: once for each content after every start
of Unity, also for an update. The switch shows you VRChat's text, and by
switching on you certify it for everything you approve in the chat. The window
then does not come any more for content that VRChat has your agreement for. For
new content it still comes, and the upload waits until somebody presses OK at the
PC. With the button for every upload it comes as before.

### Where this is kept

In `%LOCALAPPDATA%\UnityMCP\arm` (macOS/Linux: `~/.local/share/UnityMCP/arm`,
or `$XDG_DATA_HOME/UnityMCP/arm` when that is set): `vrc-upload.arm` is a press,
`vrc-upload.arm.chat` the switch, and `vrc-upload.arm.history` the list of the
last 200 uploads, which you can delete at any time. Nothing of it is sent anywhere.

`UNITY_MCP_ARM_FILE` (an absolute path; a relative one is ignored) gives
`vrc-upload.arm` and with it the other two another place, and
`UNITY_MCP_ARM_TTL_MIN` (minutes, at most 1440) changes how long a press is good.
Set them in the environment of the Unity Editor. `tools/*-vrc-upload.bat` honor
`UNITY_MCP_ARM_FILE` too. On macOS, an editor started from Unity Hub does not see
variables set only in your shell.

### What a real upload does

- It works with **private** content of the signed-in VRChat account only.
  Updating public content is refused, new content starts private, and nothing
  is ever made public.
- **New worlds need your statement about generative AI**, because
  [VRChat asks every world creator for it](https://creators.vrchat.com/worlds/ai-usage-disclosure/).
  Tell your assistant what applies: `assets` (visuals or audio), `code`
  (scripts or shaders), `other` (any other use, for example an AI agent
  working in the editor) or `none`. It becomes `ai_usage`, with an optional
  text in `ai_usage_details`. The tool has no default. An update keeps what is
  saved with the world; change that in the VRChat SDK control panel
  (Builder > AI Usage).
- `dry_run:true` runs the checks without uploading. It cannot see what is
  saved on VRChat's side.
- One upload is for one platform, the one that Unity is switched to; the answer
  names it. For players on Quest and Android, upload once more with Android as
  the build target.
- It reports success only after VRChat lists the new file. An update replaces
  the previous version, and this tool cannot bring that one back.
- From a Unity 6 editor, real uploads are refused: VRChat does not accept
  updates from Unity 2022 any more for content uploaded from Unity 6.

## 日本語版

日本語の手順は [INSTALL.ja.md](INSTALL.ja.md) にあります。
