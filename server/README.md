# tunasync-unity-mcp

MCP (Model Context Protocol) server that drives the Unity Editor: run C# in
the editor, query scenes and editor state, capture screenshots, run NDMF
avatar bakes and VRChat uploads as background jobs, read console
logs, and search a built-in library of Unity/VRChat recipes.

It pairs with the UnityMCP editor plugin (`com.tunasync.unity-mcp`), which
hosts a TCP listener per Unity project. This server discovers running editors
via a registry in `%LOCALAPPDATA%\UnityMCP\registry` (macOS/Linux:
`~/.local/share/UnityMCP/registry`) and connects out to them.
It survives domain reloads and editor restarts transparently.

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
- **This grants an AI arbitrary C# execution inside your editor.** The plugin
  will not listen until you enable it for that project, the socket is
  loopback-only, and clients must present a per-session token readable only by
  your OS user. Still: use it on projects under version control.
- **A real `vrc_upload` is double-gated**: it needs `confirm:true` **and** the
  permission of a person: a button in Unity's Creator Console for every upload,
  or, once switched on there, their approval in the chat. It only touches your
  own private avatars and worlds. The permission marks a person's intent; C# that
  runs in the editor is not gated by it. Real uploads were verified on 2026-12-29 with VRChat SDK 3.10.7.
- **Streaming mode**: `UNITY_MCP_STREAM_MODE=1` locks
  `execute_editor_command` / `ndmf_bake_run` / `vrc_upload` / `vpm_manage` /
  `unity_editor` / `asset_import` / `native_dialog` / `vcc_project` /
  `session_lease{takeover}` and masks the user name in `X:\Users\<name>`,
  `/Users/<name>` and `/home/<name>` (plus `UNITY_MCP_STREAM_MASK` terms) in
  all output — for screen-shared sessions.

## Setup

Requires Node.js 20.19 or newer and a Unity project with the plugin
installed: [install guide](https://github.com/TunaSync-Studio/UnityMCP-VCC/blob/main/docs/INSTALL.md)
([日本語](https://github.com/TunaSync-Studio/UnityMCP-VCC/blob/main/docs/INSTALL.ja.md)).
Update the server and the Unity package together.

### Claude Code

```
claude mcp add unity-mcp -- npx -y tunasync-unity-mcp
```

Or with a pinned project:

```
claude mcp add unity-mcp --env UNITY_MCP_PROJECT="MyProject" -- npx -y tunasync-unity-mcp
```

### OpenAI Codex

```
codex mcp add unity-mcp -- npx -y tunasync-unity-mcp
```

Or with a pinned project:

```
codex mcp add unity-mcp --env UNITY_MCP_PROJECT="MyProject" -- npx -y tunasync-unity-mcp
```

The desktop app, CLI and IDE extension share this MCP configuration. For
long NDMF/upload waits, set `tool_timeout_sec = 1300` in the server's
`[mcp_servers.unity-mcp]` table in `~/.codex/config.toml`.

### Claude Desktop

```json
{
  "mcpServers": {
    "unity-mcp": {
      "command": "npx",
      "args": ["-y", "tunasync-unity-mcp"],
      "env": {
        "UNITY_MCP_PROJECT": "MyProject"
      }
    }
  }
}
```

## Environment variables

| Variable | Default | Purpose |
|---|---|---|
| `UNITY_MCP_PROJECT` | (auto) | Default project when several Unity editors run at once. An absolute path selects only that project; a relative path (anything with `/` or `\`) matches whole folder names inside a project path; a bare name selects the project whose name or folder is exactly that name, else a unique substring of a project path or name. A selector keeps meaning the project it first resolved to for the rest of the server session (while that editor is down, calls fail instead of switching to another project) |
| `UNITY_MCP_RECIPES_DIR` | bundled `recipes/` | Override the recipe library location |
| `UNITY_MCP_REGISTRY_DIR` | `%LOCALAPPDATA%\UnityMCP\registry` (macOS/Linux: `~/.local/share/UnityMCP/registry`, or under `$XDG_DATA_HOME`) | Override the plugin discovery registry. The default matches the plugin's on every platform; an override must be set for both the server and the Unity Editor |
| `UNITY_MCP_DEFAULT_TIMEOUT_MS` | `60000` | Default per-call timeout |
| `UNITY_MCP_STREAM_MODE` | off | `1` = streaming mode: lock destructive/publishing tools, mask user paths in output |
| `UNITY_MCP_STREAM_MASK` | (none) | Extra literal terms to mask, `;`-separated |
| `UNITY_MCP_ARM_FILE` | `%LOCALAPPDATA%\UnityMCP\arm\vrc-upload.arm` (macOS/Linux: `~/.local/share/UnityMCP/arm/vrc-upload.arm`, or under `$XDG_DATA_HOME`) | For the **Unity Editor**, not for this server: the file that a press of "Arm one upload" creates; the switch for approval in the chat and the list of uploads lie next to it. Absolute paths only (a relative value is ignored). `tools/*-vrc-upload.bat` read it, too |
| `UNITY_MCP_ARM_TTL_MIN` | `30` | For the **Unity Editor**: how many minutes a press is good, a plain positive number, at most `1440` (Creator Console shows the effective value) |
| `UNITY_MCP_IMAGES` | on | `0` = `camera_capture` answers with the path of the PNG alone, for a model that cannot see pictures |
| `UNITY_MCP_VCC_SETTINGS` | `%LOCALAPPDATA%\VRChatCreatorCompanion\settings.json` | VCC settings file (`vcc_project`, `vpm_manage` create, editor paths). The portable VCC betas keep theirs in `VCCUserDataPortable\settings.json` next to the program; vrc-get itself always uses the default folder |
| `UNITY_MCP_VCC_TEMPLATES` | `VRCTemplates` next to the VCC settings | Project templates for `vpm_manage` create |
| `UNITY_MCP_AUTOCONSENT` | off | Read by the Unity plugin: `1` = start without the consent dialog (CI, headless editors) |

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

The 412 recipes (367 with C#, 45 notes and pointers) are found with
`find_recipe` and run by name with `execute_editor_command {recipe, args}`. They
are also exposed as MCP resources under `recipe://<category>/<name>`.

## License

MIT
