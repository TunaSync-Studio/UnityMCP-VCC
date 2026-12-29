# UnityMCP v2 Wire Protocol (PROTOCOL_V = 1)

Ground truth for both sides. `server/src/protocol.ts` and
`package/com.tunasync.unity-mcp/Editor/Core/Protocol.cs` mirror this file;
any change lands in all three or not at all.

## Topology

Unity plugin hosts a `TcpListener` on `127.0.0.1:<port>`. MCP server
processes (N of them, one per MCP client session — Claude, Cursor, any
MCP host) connect as TCP clients.

- Preferred port: `47700 + (fnv1a32(normalizedProjectPath) % 64)`.
  `normalizedProjectPath` = absolute project root, backslashes → `/`,
  trailing slash stripped, lower-cased (Windows). On bind failure probe
  `+1..+8`, then port 0 (OS-assigned). Registry is source of truth.
- Discovery registry: `%LOCALAPPDATA%\UnityMCP\registry\<fnv1a32-hex8>.json`
  (macOS/Linux: `$XDG_DATA_HOME`, else `~/.local/share`, + `/UnityMCP/registry`
  on both sides; `UNITY_MCP_REGISTRY_DIR` overrides it for both)
  written by plugin (atomic: temp file + File.Replace), touched every 60 s,
  deleted on quit. Startup sweeps sibling files whose `pid` is dead.

```json
{
  "schemaVersion": 1,
  "port": 47712,
  "projectPath": "C:/UnityProjects/My Avatar Project",
  "projectName": "My Avatar Project",
  "pid": 12345,
  "unityVersion": "2022.3.22f1",
  "pluginVersion": "2.7.0",
  "protocolV": 1,
  "startedAt": "2026-08-05T12:00:00Z",
  "token": "32-hex same-user auth token (v2.1+)"
}
```

Auth (v2.1+): the plugin generates a per-editor-session token, publishes it
only via this user-ACL'd registry file, and requires clients to echo it as
`hello.client.token`. Missing/mismatched token -> pre-welcome
`res {error:{code:"AUTH_REQUIRED"}}` then close (constant-time compare).
The HTTP health peek stays tokenless (read-only info).

Consent (v2.1+): the listener starts only when the per-user x per-project
consent record (`%LOCALAPPDATA%/UnityMCP/consent/<hash8>.json`,
`{"schemaVersion":1,"enabled":true,"decidedAt":"iso"}`) says enabled, or
env `UNITY_MCP_AUTOCONSENT=1`. Priority: UnityMCP.disabled marker >
consent file > env autoconsent > (batchmode: stay off) > GUI one-time
dialog.

- `<projectRoot>/UnityMCP.disabled` prevents startup. While listening, the editor
  checks for it once a second on the main thread and just before a write,
  including eval and queued package imports. On detection it stops listening,
  disconnects clients and removes its registry entry. Code already running may
  continue. In `Tools > TunaSync Unity MCP > Creator Console`, **Stop** stops
  immediately. Click **Enable** to restart, even if you removed the file.
- Registry invariant: **one project = one entry, written by the MAIN editor
  process only.** Unity side processes (AssetImportWorker, launched with
  `-adb2` / `-name AssetImportWorkerN`) must never run the bootstrap: they
  share the project and its consent record but have no editor loop, and a
  worker's registry write would point clients at a process that can only
  answer BUSY_MODAL.

## Framing

`uint32` big-endian payload length, then that many bytes of UTF-8 JSON.
Max frame 64 MiB; the first frame of a connection (`hello`, read before the
token check) 64 KiB. If the first 4 bytes of a new connection are `GET `,
`HEAD`, `POST` or `OPTI`, the plugin switches to one-shot HTTP mode:
respond `HTTP/1.1 200` with a JSON body
`{status:"ok", projectName, unityVersion, pluginVersion,
protocolV, compiling, clients, jobs, evalEngine}` (no `projectPath` since
2.6.8: the endpoint is unauthenticated and the path embeds the OS user
name), drain the rest of the
request, and close. This is a health snapshot only — there is no HTTP RPC
transport; all real traffic is the framed protocol.

## Envelope

```json
{ "v": 1, "id": "<uuid>", "type": "<frameType>", "payload": { } }
```

- `v` is present only on `hello` / `welcome`.
- JSON property names are camelCase on the wire, both directions.
- `res` and `progress` frames REUSE the `id` of the `req` they answer,
  and `pong` reuses the `id` of its `ping`. All other frames carry a
  fresh id.

## Frame types

| type | dir | payload |
|---|---|---|
| `hello` | C→P | `{v:{min,max}, client:{name,version,pid,sessionId,token}, features:[...]}` — `token` = the registry entry's auth token (required v2.1+; missing/mismatched → pre-welcome `AUTH_REQUIRED` and close) |
| `welcome` | P→C | `{v, plugin:{version}, unity:{version,projectPath,projectName}, editor:{sessionId,pid,domainReloadCount}, eval:{engine}, lease:{holder?}, features:[...]}` |
| `req` | C→P | `{method, params, timeoutMs?, leaseHint?}` |
| `res` | P→C | `{ok:true, result}` or `{ok:false, error:<ErrorObj>}` — exactly one per req id |
| `progress` | P→C | `{pct?, message?, phase?, seq}` — 0..n before the `res` of the same id |
| `event` | P→C | `{kind, data}` — uncorrelated broadcast |
| `cancel` | C→P | `{targetId}` — acked by its own `res {found:bool}`; the target later resolves `CANCELLED` (or completes if it raced) |
| `ping` | C→P | `{}` — answered on the transport thread even during compile/modal |
| `pong` | P→C | `{}` (res-style: echoes ping id) |
| `bye` | P→C | `{reason:"domain_reload"\|"quit"\|"shutdown", resumeHintMs?}` — last frame before close. Only `domain_reload` promises a comeback; clients treat any other reason as terminal (plugins ≤ 2.6.10 sent `"disabled_by_operator"` on an operator stop) |

Event kinds: `log`, `compile.started`, `compile.finished`,
`reload.imminent`, `playmode.changed`, `job.progress`, `job.terminal`,
`lease.lost`.

Handshake: client must send `hello` within 5 s of connect or be dropped.
Version pick = `min(client.max, plugin.max)`; if below either min →
`res VERSION_UNSUPPORTED` then close.

Backpressure: max 32 in-flight `req` per connection → `PROTOCOL_ERROR`. At
most 16 connections per editor; further ones are closed at once.

## ErrorObj

```json
{
  "code": "EVAL_COMPILE_ERROR",
  "message": "...",
  "retryable": false,
  "detail": {},
  "unityStack": "first line only",
  "consoleErrors": ["errors logged during this request"],
  "diagnostics": [{ "file": "", "line": 1, "col": 1, "severity": "error", "csCode": "CS1002", "text": "" }]
}
```

## Error codes

Plugin-side: `PARSE_ERROR, PROTOCOL_ERROR, VERSION_UNSUPPORTED,
HELLO_TIMEOUT, AUTH_REQUIRED, METHOD_NOT_FOUND, INVALID_PARAMS,
HANDLER_EXCEPTION, TIMEOUT, CANCELLED, DOMAIN_RELOAD*, BUSY_MODAL*,
PLAY_MODE_ACTIVE, PERMISSION_REQUIRED, LEASE_HELD, LEASE_LOST,
JOB_NOT_FOUND, JOB_NOT_RESUMABLE, EVAL_COMPILE_ERROR, EVAL_RUNTIME_ERROR,
EVAL_ENGINE_UNAVAILABLE` (`*` = retryable:true).

`BUSY_MODAL`: the main thread has been silent for more than 3 s, and nothing
of the request ran. The plugin answers it at once, and for a request whose
deadline passes while it waits for a silent main thread (2.7.0). While no dialog
waits for somebody, the server asks again every second, up to the caller's
deadline less a reserve for the request itself (a sixth of its time, at most
10 s); only then the error reaches the caller. `detail` = `{started:false, pid,
projectPath, projectName, batchMode, lastTickAgoMs, modal?, modalCount}` —
`modal {title, buttons[], kind}` names the native dialog blocking the main
thread when one exists (Windows; probed via user32 off the main thread; with
several, one that waits for somebody comes first). `kind` (2.6.1) is `"progress"` (a
`(busy for MM:SS)` counter in the title or an `msctls_progress32` child —
clears itself; do NOT press Cancel, that aborts the operation),
`"decision"` (someone must dismiss it; retrying alone will not clear it) or
`"human-only"` (2.6.10: more than one button, or a copyright, terms, consent,
license or account prompt - the user answers it, no tool ever does).
An editor whose heartbeat has stopped while its process lives (a main thread
that has been silent for minutes) is a connection like any other for the server
since 2.7.0: what the transport thread serves still answers, the rest ends as
`BUSY_MODAL`. Lease note (2.6.3, F-6): a write-path auto-refresh keeps the TTL
from acquire; only an explicit `ttl_s` changes it.

`TIMEOUT` with `detail.started: false` and `retryable: true` (2.7.0): the
deadline passed before anything of the request ran. Any other `TIMEOUT` may have
changed something; when a dialog is open at that moment, `detail.modal` names it.

`PLAY_MODE_ACTIVE`: `eval.run` refuses while the editor is in play mode
unless `allowPlayMode:true` — play-mode scene edits revert on exit while
asset changes persist.

`PERMISSION_REQUIRED` (2.7.0): a real `vrc.upload` without the permission of a
person. The message says what is missing on this PC.

Server-synthesized: `UNITY_UNREACHABLE, PROJECT_NOT_FOUND,
PROJECT_AMBIGUOUS, RECONNECT_TIMEOUT`; VCC/VPM layer (server-local, no
plugin involved): `VRC_GET_NOT_FOUND, VRC_GET_FAILED`.

MCP tool-level refusals that never cross the wire (not `ErrorCode`s):
`CONFIRM_REQUIRED` (`vrc_upload`), `PLUGIN_UPDATE_REQUIRED` (the
plugin does not advertise a feature the call needs) and `STREAM_MODE_LOCKED`
(streaming mode).

## Methods (P1/P2 infra surface)

| method | notes |
|---|---|
| `sys.info` | static info (same shape as `welcome` minus v) |
| `sys.status` | volatile snapshot: compiling, scriptsFailed (2.7.0: the project has scripts that do not compile, so Unity goes on with the assemblies from before), playMode (`edit`, `play` or, on the way from one to the other, `changing` (2.7.0)), lastTickAgoMs, jobs summary, lease. Served from transport thread (no main-thread hop) |
| `sys.modal` | (2.6.4) `{pid, lastTickAgoMs, modal?, modalCount}` — native-dialog probe (user32), served from the transport thread so it answers while the main thread is blocked. The server asks it for `unity_health_check` and while it waits for a job |
| `sys.compile.status` | Last compile result `{compiling, finishedAt?, diagnostics[], errors?, warnings?, truncated?}` persisted across reload. Counts include all messages. At most 200 are kept, errors first in priority. Older plugins omit counts and truncation. |
| `sys.echo` | `{...}` → same back (tests) |
| `eval.run` | `{code, args?, captureLogs?, runAsJob?, allowPlayMode?}` → `{result, resultErrors?, logs[], logsDropped?, executionMs, engine, cached, wrapped}`, see "Eval results"; refused with `PLAY_MODE_ACTIVE` in play mode unless `allowPlayMode:true` (checked again right before the snippet runs). The plugin groups recorded scene changes into one `Undo` step per call (2.7.0). Some changes, such as edits after `await`, may go unrecorded. `args` (2.7.0, feature `evalArgs`) is an object that the code reads as the JObject `args`; a class of its own takes it as `Execute(JObject args)`. Code that does not take the values it was given is `INVALID_PARAMS` and does not run |
| `lease.acquire` / `lease.release` / `lease.status` / `lease.takeover` | write lease, default TTL 120 s; `{ttlMs?}` per acquire/takeover (clamped 5 s-1 h). After a script reload the holder keeps it for its whole TTL again (2.7.0). Identity = the connection's `hello.client.sessionId`; a foreign `clientId` is INVALID_PARAMS. A takeover cancels the previous holder's running requests; its background jobs go on |
| `job.submit` | `{method, params}` → `{jobId}` |
| `job.status` | `{jobId?}` → one JobRecord; omitted → ALL records as a **bare array** (`JobManager.AllRecords()`). Served from the transport thread since 2.7.0, so it also answers while the job keeps the main thread busy |
| `job.wait` | `{jobId, timeoutMs}` — long-poll; progress frames stream on this req id |
| `job.cancel` | `{jobId}` → `{cancelled, state, message?}`. An eval is marked `cancelled` at once. If its code had started, the reply and job record warn that it can still change the project. Check the project before retrying. |

Product tools (P3) add `scene.query`, `state.get`, `logs.get`,
`logs.clear`, `camera.capture`, `editor.wake`, `asset.importPackage`,
`vrc.*` (incl. `vrc.menuTree` / `vrc.menuAudit`), `ndmf.*` — same envelope
rules. `logs.get` `{level?, regex?, count?, sinceId?}` matches `level`
exactly and answers plugin-side ids. Since 2.7.0 it is served from the
transport thread and returns up to the whole buffer (2000 entries, 500 before).
The server fetches the buffer after every connect and for every `get_logs`,
adds what its live `log` events missed, and filters by minimum severity itself.
`asset.importPackage` requests run one after the other (2.7.0): Unity's import
callbacks do not say which request they belong to. They do name the package, so
that one which somebody else imports meanwhile is not taken for the requested one.
`ndmf.bake` answers with `problems` (2.7.0): what NDMF reported during this bake, as
`{severity, message, plugin, pass, objects[]}`; absent with an NDMF that keeps no
reports. `note` says so when one of them would stop an upload. `consoleErrors[]` are the
errors that the console got meanwhile, `brokenMeshes[]` the meshes of the result with
vertices that are no numbers, `{at, mesh, brokenVertices, of}`; both are absent when there
are none. `stats` counts `{gameObjects, meshes, triangles}` of the result (2.7.0).
`vrc.menuTree` writes every menu out once; a submenu that comes up again carries
`listedBefore: true` instead of `items` (2.7.0). It, `vrc.menuAudit` and the check
`expressions` of `vrc.avatarAudit` name in `addedInBuild: {components, syncedBits?, note}`
what adds menu items or parameters only when the avatar is built (2.7.0). `syncedBits` are
those that it adds, as NDMF counts them; absent without NDMF, and with VRCFury, which does
not tell NDMF. `deadMenuItems` of `vrc.menuAudit` counts every item that does nothing,
and such an item has a `hint` when a parameter with nearly the same name exists (2.7.0).
The check `viewpoint` of `vrc.avatarAudit` compares the descriptor's view position with
the eye bones, or with the head (2.7.0).
The checks `performance` and `quest` of `vrc.avatarAudit` have `belowExcellent`, every
category that lowers the rank: `{rank, value, limits}`, with the most that each better
rank allows (2.7.0). `quest` says in `whatVRChatDoes[]` what follows from that on Quest,
Android and iOS; absent when nothing does.
`vrc.avatarAudit`, `vrc.menuTree` and `vrc.menuAudit` without `avatar` take the
first active avatar and list the rest in `otherAvatars` (2.7.0). `vrc.upload`
never guesses: with several avatars in the open scenes `objectName` is required.
A path that several objects have is `INVALID_PARAMS`, except for `camera.capture`.
`camera.capture` waits until NDMF's preview (Modular Avatar and others) shows what was
changed last; `ndmfPreview` says so when it cannot (2.7.0).
`camera.capture` `{position, lookAt | focusTarget, fov?}` (2.7.0, feature
`capturePosition`) takes the picture from a point of the scene, `[x, y, z]`, with a
camera of its own. With `preview: true` (2.7.0, ignored before) the answer also has the
picture itself, `preview: {data, mimeType, width, height}`: a base64 JPEG, scaled down
until it has at most 90,000 characters. `scene.query` `{bounds: true}` (2.7.0, feature `sceneBounds`)
adds `position` and `rotation` to every hit, and `min` and `max` of what is drawn of
it and its children, all in world space. A `query` with a slash is a path or the end of
one (2.7.0; only names were looked at before). A plugin without the feature would ignore
such a parameter, so the server does not send it there. `type` also finds what derives from
it, and `note` says when the project has no such component (2.7.0).
A real `vrc.upload` checks the permission of a person itself and uses it up, exactly
once, right before the upload starts (2.6.9+, advertised as the `vrcUploadArmClaim`
feature); the server does not look at it (through 2.6.10 it refused a call without the
arm file). It is the arm file, a press in Unity for one upload, or, where the user has
switched on approval in the chat (2.7.0), `approval` (their words) and `ticket`. A dry
run answers with `permission {by: "press"|"chat", ticket?, next}`: `next` says what to
do, and the ticket, which only a dry run without errors has, is good for one upload of
the same thing (scene, object, ID, platform, parameters) within 60 minutes. While one real
upload runs, another one is refused (2.7.0).
Since 2.7.0 it takes `aiUsage` (`["assets"|"code"|"other"|"none"]`) and
`aiUsageDetails` for worlds (feature `vrcWorldAiUsage`), and its result
`{uploaded, blueprintId, version, ...}` is sent only after the record read back
from VRChat lists a file that was not there before. The server sends real uploads
only to a plugin with the `vrcUploadVerified` feature, which stands for these two.
With `dryRun: true` it answers `{valid, issues[{severity, message}], ...}`. An `error` stops
a real upload, too, before the permission is used. A `warning` does not; one that ends with "unless
the build changes it" is about something that the SDK refuses, but that a tool on the avatar
may put right first (2.7.0). `platform` says for whom the upload is (2.7.0).

### Eval results (2.7.0)

- `Execute()` may return a `Task`, `Task<T>` or `ValueTask`; the plugin waits for it
  without blocking Unity and answers with its result. A raw snippet with `await` is
  wrapped into an async method. A coroutine (`IEnumerator`) is refused, as nothing
  would run it. `Object` and `Random` mean Unity's.
- A Unity object is `{type, name, instanceId, assetPath?, path?}`, a GameObject also
  has `activeInHierarchy` and `components`. The result itself, when it is a component,
  a material, a ScriptableObject or an importer, has its saved fields in `data` as
  well. A missing
  or destroyed object is `null`.
- `resultErrors`: `"where: exception: message"` for every part that threw while it was
  read and is missing in `result` (ten at most, then a count).
- More than 262,144 characters: `result` is `{truncated:true, preview, note}` with the
  first 10,000.
- `logs` has the first 200 entries, up to 100 errors after them and the last 200;
  `logsDropped` counts the rest.
- An asset that a snippet makes with `AssetDatabase.CreateAsset` in the place of an
  older one keeps what is changed in it afterwards. Unity 2022.3 alone drops that as
  soon as anything else is made or imported. Between `StartAssetEditing` and
  `StopAssetEditing` it still does: fill the asset before `CreateAsset` there.
- Unity calls `EditorApplication.delayCall` only while its window is in front. What a job
  or a request that needs the lease puts off that way, by itself or through a menu item or
  a package, the plugin calls half a second later when Unity has not done it. What was
  waiting before the request is left to Unity.

## Domain reload ritual (plugin)

`AssemblyReloadEvents.beforeAssemblyReload`:
1. persist CompileGate diags + JobManager + LeaseManager to SessionState
2. for every in-flight non-job req: `res {ok:false, error:{code:"DOMAIN_RELOAD", retryable:true}}`,
   with `detail:{started:false}` when nothing of it ran yet (still queued, or an eval that was
   waiting for the compile). Clients may send exactly those again after the reload; the
   official server does (2.7.0+)
3. broadcast `bye {reason:"domain_reload", resumeHintMs:3000}`
4. flush send queues (250 ms budget)
5. close sockets, stop listener

After reload `[InitializeOnLoadMethod]`: restore state, resume jobs whose
executor `CanResume` (2.7.0: an `eval.run` of which nothing ran yet), else mark
them failed `JOB_NOT_RESUMABLE`, and only then
(2.7.0) re-bind the SAME port (kept in SessionState) and rewrite the registry: the
first thing a client asks is how its job ended. The records of finished jobs share
256 KB in SessionState; when they do not fit, the newest results stay and older long
ones are replaced by `{dropped: "..."}`.

## Client state machine (server)

```
idle → discovering → connecting → handshaking → ready
ready --bye(domain_reload)---------→ degraded(grace 180 s) → reconnecting
ready --close/err, registry pid alive→ degraded(grace 30 s) → reconnecting
ready --close, registry pid dead----→ discovering
connect refused, registry pid alive--→ reconnecting (180 s, once per registry entry)
welcome.editor.sessionId changed----→ invalidate caches → ready
*     --grace exhausted-------------→ failed (fail fast UNITY_UNREACHABLE,
                                       background re-discover every 10 s)
```

Backoff 0.25/0.5/1/2/5 s cap, ±20 % jitter. Heartbeat ping every 10 s,
2 misses → forced reconnect. Calls made while `degraded` or `reconnecting`
wait in a hold queue until `ready` or their own deadline; the errors of held
calls carry `detail.started:false`.

Timeout handling (server): reject `TIMEOUT`, send `cancel`, tombstone the
id for 60 s; a late `res` on a tombstoned id is dropped and logged.
