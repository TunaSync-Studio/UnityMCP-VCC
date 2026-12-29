# tunasync-unity-mcp

MCP (Model Context Protocol) server that drives the Unity Editor: run C# in
the editor, query scenes and editor state, capture screenshots, run NDMF
avatar bakes and VRChat uploads as background jobs, read console
logs, and search a built-in library of Unity/VRChat recipes.

It finds each project's `com.tunasync.unity-mcp` plugin in the local registry
(`UNITY_MCP_REGISTRY_DIR`) and reconnects over TCP after reloads.

Unofficial community tool, not affiliated with VRChat or Unity.

## Status and scope

- Developed and verified on **Windows**. macOS and Linux have matching default
  folders and file permissions, and the server's tests pass there. Unity with the
  plugin was never tried on them: best effort. `native_dialog` works on Windows
  only.
- Verified on **Unity 2022.3.22f1**, the version VRChat's stable SDK uses, and
  without the VRChat SDK also on Unity 6000.0.46f1. VRChat's SDK for Unity 6
  (3.11.0) is an open beta as of December 2026; this tool has not been tested
  with it, and real uploads from Unity 6 are refused.
- **Back up first.** Enable and Stop control the Unity bridge, which allows
  arbitrary C# and requires a local token. Even while disconnected, the AI
  can search recipes, inspect VCC projects, change packages with vrc-get and
  start or close Unity. Forced termination can lose unsaved work.
- **A real `vrc_upload` is double-gated**: it needs `confirm:true` **and** the
  permission of a person: a button in Unity's Creator Console for every upload,
  or, once switched on there, their approval in the chat. It only touches your
  own private avatars and worlds. The permission marks a person's intent; C# that
  runs in the editor is not gated by it. Real uploads were verified on 2026-12-30 with VRChat SDK 3.10.7.
- **Streaming mode**: `UNITY_MCP_STREAM_MODE=1` locks
  `execute_editor_command` / `ndmf_bake_run` / `vrc_upload` / `vpm_manage` /
  `unity_editor` / `asset_import` / `native_dialog` / `vcc_project` /
  `session_lease{takeover}` and masks the user name in `X:\Users\<name>`,
  `/Users/<name>` and `/home/<name>` (plus `UNITY_MCP_STREAM_MASK` terms) in
  all output — for screen-shared sessions.

## Setup

Install the Unity plugin. [install guide](https://github.com/TunaSync-Studio/UnityMCP-VCC/blob/main/docs/INSTALL.md)
([日本語](https://github.com/TunaSync-Studio/UnityMCP-VCC/blob/main/docs/INSTALL.ja.md)).
In Command Prompt check `node --version` (20.19+) and `npx --version`.
If missing or outdated, install Node.js LTS with npm and reopen the apps.
`npx` may download the server. If PowerShell blocks `npx.ps1`, use `npx.cmd`.
Choose one client and restart it after setup.

### Claude Code

Run this once in Command Prompt. With `--scope user` it works in every folder.
The tools can edit any of your Unity projects, so check the path with
`unity_health_check` first.

```text
claude mcp add --scope user unity-mcp -- npx -y tunasync-unity-mcp
```

To make one project the default while you work in a certain folder, run this
in that folder. Replace `MyProject` with the project name or full path.

```
claude mcp add --env "UNITY_MCP_PROJECT=MyProject" --transport stdio unity-mcp -- npx -y tunasync-unity-mcp
```

### Codex

Use **Unity's Windows PC and user**. For a new CLI entry, run this in Command Prompt.

```text
codex mcp add unity-mcp -- npx -y tunasync-unity-mcp
```

For a default project, insert `--env UNITY_MCP_PROJECT="MyProject"` before
`--`, replacing `MyProject` with the full path.

For desktop, use local Codex. In the IDE extension, select this PC.
For either app or as an alternative to the command, back up
`%USERPROFILE%\.codex\config.toml`. Add or update only this section.

```toml
[mcp_servers.unity-mcp]
command = "npx"
args = ["-y", "tunasync-unity-mcp"]
```

For longer waits you can add `tool_timeout_sec = 1300` here. Restart Codex or the extension.

### Claude Desktop

On Windows, back up `%APPDATA%\Claude\claude_desktop_config.json`.
Use the full example only in a new file. In `mcpServers`, add or update
only `unity-mcp`. Separate entries with commas. Save and reopen the app.

```json
{ "mcpServers": { "unity-mcp": {
    "command": "npx", "args": ["-y", "tunasync-unity-mcp"] } } }
```

### Cursor

Choose **one** file, `.cursor/mcp.json` in the workspace or
`%USERPROFILE%\.cursor\mcp.json` for all workspaces. Create it or back it up.
In `mcpServers`, add or update only `unity-mcp`. Save and restart Cursor.

```json
{ "mcpServers": { "unity-mcp": {
    "type": "stdio", "command": "npx", "args": ["-y", "tunasync-unity-mcp"] } } }
```

### Connection check

Run `npx -y tunasync-unity-mcp doctor` in a terminal. Check `[WARN]` even
on exit 0. Unity may be disconnected. Check the selected project and run
`unity_health_check` in the app. The terminal has its own settings.
Use `--json` for JSON. `--verbose` can show private paths.
Replace `doctor` with `--version` or `--help` for version or usage.

### Updating

Update the plugin the way you installed it (VCC, ALCOM, Git URL or local
`file:`). Wait for Unity to reload and restart the client. `npx` normally gets
the new server by itself. Ask for `unity_health_check` and compare
`server.version` with `project.pluginVersion`. Only if `npx` still runs an older
server, change its existing package argument to `tunasync-unity-mcp@X.Y.Z`
using the plugin's version, and change it again with each update. If you built
the server from source, rebuild it. Restart and check again.

## Environment variables

| Variable | Default | Purpose |
|---|---|---|
| `UNITY_MCP_PROJECT` | (auto) | Default even with one editor. Absolute paths match exactly. Relative paths with `/` or `\` match whole folders. A name matches a project or folder first, then a unique substring. Once matched, it stays with that project for the session. Calls fail if it closes. |
| `UNITY_MCP_RECIPES_DIR` | bundled `recipes/` | Override the recipe library location |
| `UNITY_MCP_REGISTRY_DIR` | `%LOCALAPPDATA%\UnityMCP\registry` (macOS/Linux: `~/.local/share/UnityMCP/registry`, or under `$XDG_DATA_HOME`) | Discovery folder. Set any override on both server and Unity. |
| `UNITY_MCP_DEFAULT_TIMEOUT_MS` | `60000` | Default per-call timeout |
| `UNITY_MCP_STREAM_MODE` | off | `1` = streaming mode: lock destructive/publishing tools, mask user paths in output |
| `UNITY_MCP_STREAM_MASK` | (none) | Extra literal terms to mask, `;`-separated |
| `UNITY_MCP_ARM_FILE` | `%LOCALAPPDATA%\UnityMCP\arm\vrc-upload.arm` (macOS/Linux: `~/.local/share/UnityMCP/arm/vrc-upload.arm`, or under `$XDG_DATA_HOME`) | For the **Unity Editor**, not for this server: the file that a press of "Arm one upload" creates; the switch for approval in the chat and the list of uploads lie next to it. Absolute paths only (a relative value is ignored). `tools/*-vrc-upload.bat` read it, too |
| `UNITY_MCP_ARM_TTL_MIN` | `30` | For the **Unity Editor**: how many minutes a press is good, a plain positive number, at most `1440` (Creator Console shows the effective value) |
| `UNITY_MCP_IMAGES` | on | `0` = `camera_capture` skips the preview. It returns the PNG path first, then the capture details as text |
| `UNITY_MCP_VCC_SETTINGS` | `%LOCALAPPDATA%\VRChatCreatorCompanion\settings.json` | VCC settings file (`vcc_project`, `vpm_manage` create, editor paths). The portable VCC betas keep theirs in `VCCUserDataPortable\settings.json` next to the program; vrc-get itself always uses the default folder |
| `UNITY_MCP_VCC_TEMPLATES` | `VRCTemplates` next to the VCC settings | Project templates for `vpm_manage` create |
| `UNITY_MCP_AUTOCONSENT` | off | In the Unity process only. `1` records initial consent even in the GUI. An earlier refusal or disabled marker takes precedence. Limit this to a disposable test project |

## Tools

19 tools: `unity_health_check`, `execute_editor_command`,
`get_editor_state`, `scene_query`, `camera_capture`, `get_logs`,
`find_recipe`, `ndmf_bake_run`, `vrc_upload`, `vrc_avatar_audit`,
`vrc_menu` (menu tree + dead-item audit), `asset_import` (non-interactive
.unitypackage), `session_lease`, `job_status`, `job_cancel`,
`native_dialog` (closes a single-button error notice that blocks the editor,
Windows only), plus three that need no running editor: `vcc_project` (read the
VCC project list / one project's locked VPM packages), `vpm_manage` (vrc-get
wrapper: add / remove / resolve / upgrade / outdated / repos, and `create` —
bootstrap a new project from a VCC template before Unity ever starts) and
`unity_editor` (launch / quit / status for the editor process itself).

`find_recipe` searches all 412 recipes. Only the 367 with C# run by name
(`execute_editor_command {recipe, args}`). The other 45 are notes and links.
Read any entry at `recipe://<category>/<name>`.

## License

MIT
