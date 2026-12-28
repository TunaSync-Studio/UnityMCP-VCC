# Install — TunaSync Unity MCP

[日本語版はこちら / Japanese version](INSTALL.ja.md)

Two pieces: a Unity **package** (in your project) and a tiny **MCP server**
(registered in your AI client). Each piece is a single command / a single
repository entry, plus a one-time consent click in the editor.

> **Requirements / status**: Windows, Unity **2022.3** (verified on
> 2022.3.22f1), Node.js 20.19+. This tool lets an AI run arbitrary C# in your
> editor — use it on projects under version control. A real `vrc_upload` is
> double-gated: `confirm:true` **plus** the permission of a person. For
> screen-shared sessions, `UNITY_MCP_STREAM_MODE=1` locks
> destructive/publishing tools and masks paths (`docs/STREAMING.md`). See the
> README's "Before you install" section.

## 1. Unity package

### VCC / ALCOM (VRChat creators — recommended)

Add the repository once:

```
https://tunasync-studio.github.io/UnityMCP-VCC/vpm/index.json
```

VCC: Settings > Packages > Add Repository → paste the URL.
Then in any project: Manage Project → install **TunaSync Unity MCP**.

### Plain Unity (UPM git URL — no VCC needed)

Package Manager → `+` → *Add package from git URL*:

```
https://github.com/TunaSync-Studio/UnityMCP-VCC.git?path=/package/com.tunasync.unity-mcp
```

### First launch

The first time the package loads in a project, Unity asks once: *"Enable the
MCP bridge for this project?"* — click **Enable**. That's the only click for
that project (consent is per user × per project). After that the bridge starts
silently with the editor.

- Change your mind later: `Tools > TunaSync Unity MCP > Creator Console`
  (enable/disable buttons) or drop a `UnityMCP.disabled` file at the
  project root.
- CI / headless: set the environment variable `UNITY_MCP_AUTOCONSENT=1`.

## 2. MCP server (your AI client)

Requires Node.js 20.19 or newer.

**Claude Code**

```bash
claude mcp add unity-mcp -- npx -y tunasync-unity-mcp
```

**OpenAI Codex CLI**

```bash
codex mcp add unity-mcp -- npx -y tunasync-unity-mcp
```

The ChatGPT desktop app, Codex CLI and Codex IDE extension share the same
MCP configuration. In the desktop app / IDE, open **Settings > MCP servers >
Add server**, choose **STDIO**, set command `npx` and arguments
`-y`, `tunasync-unity-mcp`, then save and restart. For long NDMF/upload waits,
you may add `tool_timeout_sec = 1300` to the generated
`[mcp_servers.unity-mcp]` table in `~/.codex/config.toml`; timed-out jobs keep
running and can be inspected with `job_status`.

**Claude Desktop** — `claude_desktop_config.json`:

```json
{ "mcpServers": { "unity-mcp": {
    "command": "npx", "args": ["-y", "tunasync-unity-mcp"] } } }
```

**Cursor / other MCP clients**: same command (`npx -y tunasync-unity-mcp`,
stdio transport).

The Creator Console has copy-ready Codex / Claude / Cursor tabs. A read-only
local preflight is also available without starting an MCP session:

```bash
npx -y tunasync-unity-mcp doctor
```

Add `--json` for automation or `--verbose` to include local project names and
paths. The default output omits those details and never prints registry tokens.

## 3. Use it

1. Open your Unity project (the bridge auto-starts — check
   `Tools > TunaSync Unity MCP > Creator Console` if curious).
2. Talk to your AI. `unity_health_check` confirms the link; from there:
   `execute_editor_command` (run C# in the editor), `get_editor_state`,
   `scene_query`, `camera_capture`, `find_recipe` (412 recipes: C# to
   run by name, and notes), and for VRChat projects `vrc_avatar_audit`,
   `ndmf_bake_run`, `vrc_upload {dry_run:true}`.
3. **Without a running editor**, `vcc_project` (project list, installed
   packages) and `vpm_manage` (add / update packages, create projects) work
   too. `vpm_manage` needs [vrc-get](https://github.com/vrc-get/vrc-get); for
   projects with VRChat's Unity 6 beta SDK that is 1.10.0-beta.1 or newer.

Editor start order doesn't matter — the server discovers running editors
automatically (multiple projects at once are fine; pass `project` to pick).

## If it does not connect

Ask your AI for `unity_health_check`, or run `npx -y tunasync-unity-mcp doctor`.
For every Unity editor that is open, they say what is missing. The usual reasons:

- **Not enabled yet**: press **Enable** in the window that Unity shows, or choose
  `Tools > TunaSync Unity MCP > Enable For This Project`.
- **There is no menu `Tools > TunaSync Unity MCP`**: the package is not in this
  project (VCC > Manage Project), or a script has a compile error. Unity then loads
  no new plugin; fix the red errors in the Console first.
- **Unity shows a dialog, or is still importing**: answer it, or wait.
- **The AI does not know the tools**: restart the AI client after you registered the
  server.

## Updating

Update both sides, so that they are on the same release:

1. **Unity package**: VCC → Manage Project → update **TunaSync Unity MCP**.
   If Unity was open meanwhile, click on its window once: that is when it takes the new
   version in.
2. **Server**: restart or reconnect your MCP client session (`/mcp` reconnect
   in Claude Code). `npx` then fetches the newest version.

MCP clients fetch the tool list **once, when the client session connects**:
without the restart, the client keeps the old tool descriptions and may reject
newer parameters with "Input validation error". `unity_health_check` prints
`server:{version, build, pid, startedAt}` and the plugin's version, so you can
always see which build answered.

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
- The AI can execute C# in your editor **only after** you enabled the
  bridge for that project and configured an MCP client yourself.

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
