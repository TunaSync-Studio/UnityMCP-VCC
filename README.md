# TunaSync Unity MCP (v2)

[日本語版 README はこちら / Japanese README](README.ja.md)

![TunaSync Unity MCP — MCP bridge for the Unity Editor](docs/banner.png)

MCP bridge for driving the Unity Editor — built for VRChat avatar/world work.
Ground-up rewrite (2026-08); the legacy 426-tool fork lineage is kept on the
development repository's `legacy-v1` branch (tag `v1-final`) and is not part
of this release tree.

> Unofficial community tool, not affiliated with VRChat or Unity.

## Quickstart

**1 — Unity side (VCC):** add this repository ([one-click page](https://tunasync-studio.github.io/UnityMCP-VCC/)) and install **TunaSync Unity MCP** into your project:

```
https://tunasync-studio.github.io/UnityMCP-VCC/vpm/index.json
```

**2 — AI side (MCP client, Node 20.19+):**

```bash
# Claude Code
claude mcp add unity-mcp -- npx -y tunasync-unity-mcp

# OpenAI Codex CLI
codex mcp add unity-mcp -- npx -y tunasync-unity-mcp
```

**3 —** open the Unity project, approve the one-time consent dialog, check `Tools > TunaSync Unity MCP > Creator Console`, then ask your assistant for `unity_health_check`. It also says what is missing when nothing connects ([help](docs/INSTALL.md#if-it-does-not-connect)).

Local diagnostics (no MCP session required):

```bash
npx -y tunasync-unity-mcp doctor
```

Details (UPM path, manual MCP config, permission for real uploads): `docs/INSTALL.md`.

## Architecture

```
MCP client (Claude, Codex, Cursor, any MCP host - N sessions)
   │  stdio
   ▼
server/  tunasync-unity-mcp (Node 20.19+, MCP SDK 1.x, single esbuild bundle)
   │  TCP 127.0.0.1:<port>, uint32-BE length-prefixed JSON envelopes
   │  correlation ids, tombstones, reconnect state machine, progress bridging
   ▼
package/com.tunasync.unity-mcp  (Editor-only VPM/UPM package)
   TcpListener host per project: port = 47700 + fnv1a32(projectPath) % 64
   discovery registry: %LOCALAPPDATA%\UnityMCP\registry\<hash8>.json
   MainThreadPump / CompileGate / JobManager / LeaseManager / LogCapture
   eval = Unity-bundled Roslyn (DotNetSdkRoslyn csc.dll via NetCoreRuntime,
   out-of-proc, effective C#10 - C#11 features are preview/CS8652 on Unity's
   toolchain - zero bundled DLLs)
```

- The plugin is the listener → up to 16 MCP client processes connect
  concurrently; no port fights, no ghost sockets. (Live-verified 2026-08-07:
  3 simultaneous clients on one plugin, two editors driven side by side,
  per-project leases stolen across clients both ways, and one editor frozen
  for 140 s while the other kept answering.)
- Compiles and script reloads are waited out: a call that had not started runs
  after the reload, one that was running ends with `DOMAIN_RELOAD` and is never
  repeated. The listener re-binds the same port; compile diagnostics survive via
  SessionState (`sys.compile.status`).
- Long operations (NDMF bake, VRC upload, builds) run as jobs with streamed
  progress and reload-aware persistence.
- Multi-session writes are serialized by an auto-acquired lease (TTL 120 s,
  takeover supported, disconnected holders are stealable).
- Kill switch: create `UnityMCP.disabled` at the project root (menu:
  Tools > TunaSync Unity MCP > Toggle Disabled Marker).

## Tool surface (19)

`execute_editor_command` (C# eval, `run_as_job` for long snippets),
`get_editor_state` (sectioned + `max_bytes` guard), `scene_query` (with
`bounds` also where things are), `get_logs`, `camera_capture` (a view, a camera
or any point of the scene; the assistant sees the picture),
`unity_health_check` (+wake; names scripts that do not compile), `session_lease`,
`job_status`, `job_cancel`, `find_recipe`, `ndmf_bake_run`, `vrc_upload`
(avatar/world, `dry_run` = preupload check), `vrc_avatar_audit`.

Plus a **VCC/VPM pair that needs no running editor**:
`vcc_project` (list the projects VCC knows about / read one project's
locked VPM packages — pure file reads) and `vpm_manage` (add / remove /
resolve / **upgrade** / outdated / repo list, and **`create`** — bootstrap
a brand-new project from a VCC template, resolve it and install extras
before Unity ever starts — via the open-source
[vrc-get](https://github.com/vrc-get/vrc-get) CLI; without vrc-get on PATH
the tool answers with install instructions while `vcc_project` keeps
working). Both are locked in streaming mode like the other destructive
tools.

And three editor-lifecycle tools: `unity_editor` (launch / quit / status —
Unity.exe resolved via VCC settings or the Hub, `-projectPath` spawn only;
open-detection is two-stage — `Temp/UnityLockfile` plus the discovery
registry — quit verifies the pid is really Unity and finds Safe-Mode
editors by OS scan; launch and quit name the dialog that needs you),
`asset_import` (first-class non-interactive `.unitypackage` import that
answers with the imported asset list) and `vrc_menu` (expression-menu
`tree` / `audit`; the audit judges every parameter a control drives —
puppets included — and flags menu items that do nothing, because no animator
has the parameter or what it animates no longer exists; both accept a baked
prefab asset path as well as a scene object).

While Unity is only busy (an import, a long command), calls wait for it. When a
dialog holds it, `BUSY_MODAL` errors and `unity_health_check` name that dialog
(title, buttons, and whether it is a self-clearing progress dialog or a
decision a human must answer) — probed via user32 on the plugin's transport
thread, so it works exactly while the main thread is stuck. `native_dialog` can then dismiss a
single-button error notice with the exact `OK` (user-approved
`confirm:true`); dialogs that are the user's own decision — anything with
more than one button, copyright certifications, terms, consent and account
prompts — are reported as `human-only` and are never answered by the tool.

The knowledge of the legacy 426 tools ships as 412 **recipes** (`recipes/`):
367 with C#, 45 notes and pointers. `find_recipe` takes what you want to do in a
few words (English, and common Japanese words) and answers with the recipes
that fit and the arguments they take. `execute_editor_command {recipe, args}`
runs one by its name; an argument that is wrong or missing is named before
anything runs. With the exact name, `find_recipe` returns the code, to read it
first or to adapt it for `execute_editor_command {code}`. Recipes are also MCP
resources (`recipe://<category>/<name>`). They change the project they run in.
For 2.7.0 every C# block was compiled for Unity 2022.3 and 6000.0 and run in
throwaway projects.

## Before you install — scope, status, and what this lets an AI do

- **What it is**: an MCP bridge that lets an AI assistant **execute arbitrary
  C# inside your Unity Editor** (that is the point of `execute_editor_command`
  and most recipes). Treat it like handing someone an editor script console.
  Anything an editor script can do — modify or delete assets, run builds — is
  reachable. Only enable it on projects you are willing to have modified, keep
  them in version control, and stay aware that instructions an AI reads from
  untrusted content (web pages, imported files) can influence what it runs.
- **Consent + auth**: nothing listens until you enable the bridge for that
  project (one-time dialog), the socket is loopback-only, and clients must
  present a token that only your OS user can read.
- **Platform**: developed and verified on **Windows**. The pieces that were
  Windows-hardcoded now handle POSIX (extensionless `dotnet` probe for eval,
  matching registry folders on both sides by default - `$XDG_DATA_HOME`
  or `~/.local/share` - chmod-tightened token files). The
  server's tests pass on macOS (Apple silicon) and Linux, but Unity with the
  plugin has not been tried there yet — treat them as best-effort.
- **Unity**: verified on **2022.3.22f1**, the version VRChat's stable SDK
  uses. The editor tools and the recipes were also run on Unity 6000.0.46f1, in
  projects without the VRChat SDK. VRChat's SDK for Unity 6 (3.11.0) is an open
  beta as of December 2026; this tool has not been tested with it. A real
  `vrc_upload` from Unity 6 is refused: once something was uploaded from Unity 6,
  VRChat no longer accepts updates for it from Unity 2022.
- **`vrc_upload`** uploads private avatars and worlds, new ones and updates.
  Real uploads were verified on 2026-12-29 with VRChat SDK 3.10.7.
  - A real upload is double-gated: `confirm:true` (caller intent) **and** the
    permission of a person. At first that is a button in the Creator Console,
    pressed for every upload. If you approve uploads in the chat anyway, switch
    to that there, once per PC (2.7.0): the assistant then hands over your own
    words and the ticket of a dry run of the same thing, good for one upload.
  - The **editor plugin itself** checks the permission and uses it up right
    before the upload starts, so a client that bypasses this server cannot
    upload through `vrc.upload` without one either. The Creator Console lists
    the last uploads.
  - The permission marks a person's intent; it is not a security boundary. C#
    run inside the editor (for example via `execute_editor_command`) is not
    gated by it.
  - Only your own content that is private can be updated; new content starts
    private. The tool never makes anything public.
  - It reports success only after VRChat lists the new file.
  - Worlds: VRChat asks creators whether they used generative AI. A new world
    needs your answer (`ai_usage`); an update keeps what is saved with it.
  - Keep the server and the Unity package on the same release: the server
    refuses real uploads to an older plugin (`PLUGIN_UPDATE_REQUIRED`;
    `dry_run` is unaffected).

  More about the permission: `docs/INSTALL.md` § "Permitting a real VRChat
  upload".
- **Streaming mode**: `UNITY_MCP_STREAM_MODE=1` locks the destructive /
  publishing tools and masks user paths in all output for screen-shared
  sessions — `docs/STREAMING.md`.
- **NDMF bake** bakes a copy of the avatar: the prefab and the assets made for
  it go to `Assets/UnityMCP_Bakes/`, your source avatar stays as it is. Every
  bake adds files there; delete the bakes you no longer need.

## Known issues

- `vrc_avatar_audit`'s `textureMegabytes` counts textures reachable through
  renderers only (a lower bound). The audit supplements it with
  `textureMegabytesAnimOnly` — textures reached solely via animation
  object-reference curves (e.g. Modular Avatar material swaps). That
  supplement is **always 0 on an unbaked avatar** (MA swaps become curves
  only during the NDMF build): run `ndmf_bake_run` and audit the returned
  `outputPrefabPath` for the true figure — the audit accepts the prefab
  asset path directly.

## Install

Easiest: `npx -y tunasync-unity-mcp` as the MCP command plus the VCC/UPM
package — see `docs/INSTALL.md`. From source (all paths relative to the
repo root):

```bash
npm --prefix server install && npm --prefix server run build
```

Register in the MCP client (stdio): `node <repo>/server/build/index.js`.

Plugin into a Unity project — one line, no folder copying:

```bash
powershell -ExecutionPolicy Bypass -File tools/install-to-project.ps1 -ProjectPath "C:\path\to\YourProject"
```

(adds a UPM `file:` reference). VRC SDK / NDMF integration activates automatically
via asmdef versionDefines when those packages are present; the package also
works in plain Unity projects.

## Development

- Protocol contract: `docs/PROTOCOL.md` = `server/src/protocol.ts` =
  `package/.../Editor/Core/Protocol.cs` (change all three or none).
- Tests: `cd server && npm test` (vitest, mock plugin, no Unity needed).
- Live gates: `tools/smoke-p1.mjs` (transport), `tools/smoke-p2.mjs`
  (eval/jobs/reload), `tools/smoke-p3-mcp.mjs` (full MCP chain);
  protocol doc: `docs/SMOKE_TEST_PROTOCOL.md`.

## License

v2 code (server/, package/, recipes/, tools/, docs/): MIT, (c) TunaSync
(see `LICENSE`). The development repository's `legacy-v1` branch contains
the upstream fork lineage
([swax/UnityMCP-VRC](https://github.com/swax/UnityMCP-VRC), CC BY-NC 4.0);
v2 ships none of it and this release tree does not include that branch.
