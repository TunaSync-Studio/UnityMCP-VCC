# Smoke Test Protocol v2

Release gate for TunaSync Unity MCP. Run top to bottom; every line must PASS.
Scripted gates live in `tools/`; each prints `SUMMARY n/n passed` and exits
nonzero on failure.

## 0. Prerequisites

- `cd server && npm run typecheck && npm test && npm run build` — all green.
- A testbed Unity project with the package installed
  (`tools/install-to-project.ps1`) and the editor RUNNING
  (headless ok: `Unity.exe -batchmode -nographics -projectPath <p>`).
- Registry entry visible: `%LOCALAPPDATA%\UnityMCP\registry\*.json` with the
  project path and a live pid.

## 1. Transport gate — `node tools/smoke-p1.mjs <projectSubstring>`

handshake/welcome, 10-parallel correlation, sys.info/status,
METHOD_NOT_FOUND, ping-pong, lease acquire → LEASE_HELD → takeover →
lease.lost event, HTTP health peek (`curl http://127.0.0.1:<port>/`).
11 checks.

## 2. Eval + jobs gate — `node tools/smoke-p2.mjs <projectSubstring>`

C#10 eval + Debug.Log capture + engine "csc", cache hit, syntax error →
errors-first diagnostics with line/col, runtime error, job
submit/wait/progress/cancel, script-write → double domain reload → bye →
reconnect → compile.status → new class usable → spanning job =
JOB_NOT_RESUMABLE. 19 checks. (Probe file content is stamped per run —
identical content would make Refresh a no-op.)

## 3. Full-chain MCP gate — `node tools/smoke-p3-mcp.mjs <projectSubstring>`

Real stdio server → TCP → plugin: initialize, 19 tools listed, health,
eval, sectioned state, scene_query, get_logs, find_recipe
(exact / keyword / redirect), job_status, camera_capture (PNG even under
-nographics via temp-camera fallback). 16 checks. Note: a `DOMAIN_RELOAD`
answer is retryable — when p3 runs right after p2's reload cycle a check
can fail transiently; rerun p3 standalone before treating it as real.

### Unity EditMode tests, headless

```
Unity.exe -batchmode -projectPath <proj> -runTests -testPlatform EditMode -testResults <xml> -logFile <log>
```

Do NOT add `-quit`: with `-runTests` it makes Unity exit before the test
run and the tests are silently skipped (exit code 0, no results XML).

## 4. SDK testbed (defines ON — VRC avatars + NDMF stack)

- Compile: 0 errors with MCP_VRCSDK3_AVATARS / MCP_NDMF active.
- `welcome.features` includes `ndmf`, `vrcAvatars`, `vrcUploadArmClaim`
  (worlds project: `vrcWorlds`, `vrcWorldAiUsage`).
- `vrc_avatar_audit` on a real avatar returns all requested checks.
- `ndmf_bake_run` twice on a real avatar: progress stream → two output
  prefabs; the first keeps its meshes and controllers after the second bake,
  after entering and leaving play mode and after an editor restart.
- `vrc_upload {dry_run:true}`: structured {valid, issues[]} on a real
  descriptor; for a new world without `ai_usage` it names the missing choice.
  REAL upload is never part of the gate (publishes content).
- `camera_capture` of a skinned mesh right after a script moved its bones
  shows the new pose; with `focus_target` it shows that object.
- Two `asset_import` calls at once: each answer names its own package.
- The permission end to end, without publishing: start the Unity Editor with
  `UNITY_MCP_ARM_FILE` pointing at a file in a new, empty folder (e.g.
  `%TEMP%\unitymcp-smoke\vrc-upload.arm`), so that nobody's real press or
  switch is looked at. Creator Console shows DISARMED and that path.
  `vrc_upload {target:"avatar", confirm:true}` is refused with
  `PERMISSION_REQUIRED` before the SDK control panel opens, and
  `dry_run:true` answers `permission.by: "press"` without a ticket. After
  "Approve uploads in the chat from now on…" (a person presses it) the dry run
  answers `by: "chat"` with a ticket, and the real call is still refused
  without `approval`, without `ticket`, and with the ticket of another avatar.
  Do not go further: a call with all of them uploads. Delete the folder
  afterwards.
- EditMode `UploadArmClaimTests` pass on Windows (the claim lock under
  Windows file semantics, racing claimants included), `UploadPermissionTests`
  in projects with and without the VRChat SDK.

## 5. Migration / coexistence (scratch copy of a real project)

- Old `Assets\UnityMCPPlugin` + new package coexist: project compiles
  (different asmdef/namespace), old listener on 8080, new on 477xx.
- Remove old folder → still compiles, tools keep working.

## 6. Operational checks

- Kill the editor process → registry entry swept on next start; server
  reports UNITY_UNREACHABLE fast, reconnects when the editor returns.
- Two editors on two projects: server routes by `project` argument
  (full path, folder name or exact project name); a fragment of both
  names → PROJECT_AMBIGUOUS listing candidates. Close one editor: a full
  path selecting it must answer PROJECT_NOT_FOUND (or the blocked-editor
  error), never route to the other project.
- `UnityMCP.disabled` marker → no listener, no registry entry.

## Result classification

- PASS — check green.
- FAIL — investigate before release; no PARTIAL category exists in v2
  (empty/placeholder results are bugs by definition).
