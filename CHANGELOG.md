# Changelog

Format: [Keep a Changelog](https://keepachangelog.com/). Versions tag the
repo as `v2.x.y`; server-only releases explicitly note the unchanged Unity
package version.

## [2.7.1] - 2026-12-30

Unity plugin + npm server release that repairs 2.7.0. There is nothing new to
learn. Update both together: the Unity package in VCC, the server by restarting
your AI client.

**Claude Code set up with an older guide** knows the server only in the folder where
the command was typed. To have it in every folder, type once in Command Prompt:
`claude mcp add --scope user unity-mcp -- npx -y tunasync-unity-mcp`

### Fixed - setting up and updating
- **Claude Code** is registered for every folder now, in all guides, on the page and in the
  window in Unity.
- **Codex**: the text to copy mixed a command with a settings file, so pasting it failed.
  It is one command now. Claude Code, Claude Desktop, Cursor and Codex have a text each,
  and none has a project name in it that has to be replaced first.
- The guides name **Command Prompt**: PowerShell on a new Windows refuses `npx`. The window
  in Unity says where its text goes.
- **A Unity that the assistant opened could stop at "Unity Package Manager Error".** Some AI
  apps hand on only a few of Windows' variables, and Unity needs one that was missing.
- **The install script** (`tools/install-to-project.ps1`) changed the project next door when a
  folder name had brackets, stopped at Japanese names, and lost the first backup when it was
  run again within a second. It now checks what it has written, and it can take the package out
  of a project after the package folder has moved.
- `arm-vrc-upload.bat` and `disarm-vrc-upload.bat` did nothing unless `UNITY_MCP_ARM_FILE`
  was set, or when its path had spaces or brackets.
- `doctor` tells VCC settings that cannot be read from an empty project list, reads settings
  that Windows saved with a BOM, says when two editors share a port or the wrong one answers,
  and does not say "ready" while a warning is left.
- The server answers `--help` and `--version`, and says so when Node.js is too old. When an old
  server keeps running after an update, the note says how to get the new one, for each way of
  installing.
- The page works without JavaScript, and "Copied" appears only when something was copied.
- Streaming mode also hides the project's name in the messages at the start and the whole name
  of a home folder with spaces or an apostrophe.

### Fixed - uploads
- An upload is refused when another scene, avatar or ID has taken the place of the permitted
  one while it was prepared. A ticket is good only for the thumbnail of its dry run.
- An upload counts as done only when the new file is for the same platform. The ID of a new
  world is never read from another open scene.
- `UnityMCP.disabled` also stops an upload right before it would use its permission.

### Fixed - nothing gets lost
- **`camera_capture` replaced any file that was named as its target.** It writes PNG files only,
  and replaces one in `Assets` or `Packages` only with `overwrite:true`. The recipes that take
  pictures (`camera_capture`, `vrc_avatar_thumbnail`, `workflow_promo1`) replace PNG files only,
  too, and outside the project's `Temp` folder only with `overwrite: true`.
- Recipes that change a material, an animation, an Animator Controller, a mesh or a VRChat menu
  save only that. They saved every other unsaved asset of the project as well. With
  `unitypackage_export` and `scene_template_create` Unity itself does so, and they say it.
- `modular_avatar_toggle_add` keeps the clothes and their children when it makes a switch again,
  and checks its settings before it changes anything.
- `vrc_avatar_quest_port` removes only its own previews. `vrc_avatar_menu_try` keeps the last
  copy until a new one is ready.
- `anim_missing_paths` changes a shared clip once, breaks no other Animator, and leaves keys
  alone that would collide. `anim_write_defaults` names the controller behind an override
  instead of changing it, because other avatars may share it.
- `script_switch_off` puts everything back when a script cannot be moved.
  `material_property_set` sees files that Unity has not imported yet.
- `reflection_probe_setup` bakes probes that share a picture into files of their own.
  `aac_layer_generate` keeps earlier controllers. `unity_test_run` leaves test folders alone
  that are there already.
- `unity_editor` quit with `force`: when you cancel the request while it waits, Unity is not
  ended by force any more.
- `vpm_manage` create never writes into a folder that exists, not even when two ask for it at
  once, and names a copy that was not finished. Before Unity's build cache is
  emptied, it is checked for each folder that Unity has not been opened again.
- Changes that something else makes to VCC's settings while a project is added are kept.

### Fixed - connection and jobs
- **`UnityMCP.disabled` stops a running editor, too.** It was looked at only at the start. Unity
  now checks once a second and before each write.
- The write lease is renewed when a change begins, also when it had to wait for scripts to
  compile. A connection that has closed starts nothing any more.
- A cancelled job that waited for scripts to compile does not start after all. When code is
  running already, the answer says that it may still change something.
- When it is not certain which project is meant, the assistant is told so, instead of the server
  picking one. A blank project name counts as none, so the project that was set is used.
  A blank job ID lists the jobs and cancels none.
- `scene_query` can be cancelled, and a pattern that takes too long ends the search with a
  message instead of half a result.
- All compiler errors are counted and errors are kept when there are too many messages. A log
  that had to be shortened says so.
- One Ctrl+Z also takes back what a snippet deletes through a `using` alias, and components
  that it reverted on a prefab. An `async void Execute()` is refused with the reason: Unity
  cannot wait for it.
- After a script reload, `asset_import` says how to see what has arrived before importing again,
  and packages that waited for their turn keep their order.

### Fixed - recipes
- `vrc_avatar_menu_try` keeps the chosen outfit when another switch goes off, does not take the
  idle movement for the effect of a switch, and names parameters that FX lacks.
- `vrc_world_camera_setup` puts spawn points into the scene of the world, and `tmp_text_batch_set`
  puts a text where it was asked for, also below a parent.
- `vrc_mirror_toggle_setup` takes a mirror whose reflecting part is a child.
  `vrc_world_trigger_setup` and `vrc_world_dropbox_setup` say when a trigger is switched off.
- `hierarchy_delete_batch` and `animator_transition_create` find names with a slash.
- `bundle_size_estimate` no longer hangs on references that go round in a circle.
- `unity_yaml_repair` knows the packages in Unity's cache, `asset_orphan_finder` warns about
  lighting that was not looked at, and `unitypackage_export` about unsaved scenes.
- `anim_parameter_rename` leaves fields of other scripts alone that have the same name.
  `asset_bulk_move_asset` moves only the types that were asked for.
- `material_render_queue_set` refuses a wrong number before it changes anything, and can be
  undone. `vrc_raycast_setup` keeps its Animator when no parameter is given.
- `mesh_combine` names the extra material passes that the result lacks.
  `scene_lighting_preset_apply` names the settings file that other scenes share.
- `vrc_i_k_setup` reports missing shoulders. `vrc_avatar_dynamics_pose_test` skips ignored
  PhysBone branches, and the two checks of shaders for Quest skip what is EditorOnly.
- The menu checks follow transitions out of child state machines, and ignore old submenus that
  a control kept after its type was changed.
- `find_recipe` finds sound recipes with Japanese words, and says which recipes are notes to read.

### Notes
- From this version on, two more checks run before every release. One starts with nothing and does
  what the guides say, word for word, up to the first calls in a new project. The other uses names
  with Japanese, spaces and brackets, does everything twice, and puts other files in the way.

## [2.7.0] - 2026-12-29

Unity plugin + npm server release. Update both together: the Unity package in
VCC, the server by restarting your AI client.

**Bake again** what `ndmf_bake_run` made with 2.6.10 or older: those prefabs
can lose their meshes and animator controllers (see "NDMF bake" below).

### Added
- **Recipes run by their name**: `execute_editor_command {recipe, args}`. The
  assistant had to copy the code of a recipe into its call. Now it names the recipe,
  and is told before anything runs which argument is wrong or missing. `args` works for
  code of your own, too. `find_recipe` answers with the arguments of the recipes
  instead of their code, which makes its answers about six times shorter.
- **You can approve uploads in the chat.** Every upload needed a press of "Arm one upload"
  in Unity within 30 minutes, although whoever works with an assistant all day has told it
  in the chat already. A switch in the Creator Console makes that enough: once per PC, for
  all your projects, until you switch it back. The assistant then hands over your own words
  and the ticket of a dry run of the same thing, which is good for one upload. What can be
  uploaded stays the same (only your own private content), and without the switch
  everything is as before.
  VRChat's own question about the rights to the content, which its SDK asks in a window
  after every start of Unity, once for each content, is part of the switch: it shows you
  VRChat's text. New content is still asked for at the PC.
- **The Creator Console lists the last uploads from this PC**: result, platform, version,
  project and by whose words. The dry run warns when the last upload of the same content came
  from another copy of the project or another scene.
- **The assistant sees the picture that `camera_capture` takes.** It got only the path of
  the file, which many AI clients cannot open. The picture in the answer is scaled down to
  what all of them accept; the PNG keeps its size. `UNITY_MCP_IMAGES=0` leaves it out, for
  a model that cannot see.
- **`camera_capture` takes a picture from any point of the scene**: `position`,
  `look_at` and `fov`, without a camera there. `scene_query` with `bounds:true` says
  where the objects are and how large, and finds an object by its path, too.
- **A picture shows the avatar with its switches and other NDMF tools as they are now.**
  NDMF draws its preview one step behind, so the picture right after a change showed the
  state before it.
- **Recipes that repair an avatar project**: put the view point between the eyes
  (`vrc_view_position_set`), make Write Defaults the same everywhere
  (`anim_write_defaults`), change PhysBones by name and value (`vrc_physbone_set`), correct
  the import settings that VRChat refuses (`vrc_avatar_import_fix`), take off components whose
  script is lost (`missing_scripts_remove`), switch off a script that does not compile without
  deleting it (`script_switch_off`), and write a folder into a .unitypackage, as a backup or
  to hand it over (`unitypackage_export`).
- **`unity_health_check` names the scripts that do not compile**, with file, line and error.
  One of them keeps Unity from taking in any other script, and the answer was "ok".
- **Menu switches for clothes, accessories, colours and blend shapes**: the new recipe
  `modular_avatar_toggle_add` makes them with Modular Avatar, also in a group of which one
  is on at a time (outfits, hair colours), renames them and takes them away again. The
  avatar in the scene stays as it is.
- **The assistant can test an avatar's menu without play mode**: the new recipe
  `vrc_avatar_menu_try` tries every switch on a copy of the built avatar and names what
  appears, disappears or changes, and the switches that do nothing. It can also leave the
  copy in one state, to take a picture of.
- `anim_missing_paths` (new recipe) finds the animations of an avatar that lost their
  object, because it was renamed or moved, and writes the new path into the clips when
  asked to.
- `vrc_upload`: `ai_usage` and `ai_usage_details` for worlds. VRChat asks
  every world creator to state whether generative AI was used
  ([VRChat's page](https://creators.vrchat.com/worlds/ai-usage-disclosure/)).
  A new world needs your answer - there is no default, and the assistant is
  told to ask you. An update keeps what is saved with the world.
- `vpm_manage`: `prerelease`; `create` takes `unity` and `packages` as
  `id@version`, and its answer names the project's Unity version.
- `vcc_project` list names VCC's project templates and says why a list could
  not be read.
- `unity_editor` launch: `allow_version_change` (see "Changed").
- `vrc_avatar_audit` also gives the rank for mobile, says what VRChat does with such an
  avatar there, and names the categories that pull a rank down, each with its number and
  the most that the better ranks allow.
- `vrc_menu` and `vrc_avatar_audit` say when Modular Avatar, lilycalInventory or VRCFury
  add to the menu later, while the avatar is built, and how many synced bits that takes.
  The menu just looked empty.
- `vrc_avatar_quest_port` can make the copy that VRCQuestTools builds for Quest, to look at
  it without switching the project to Android. `texture_compress_quest` also limits the
  size of textures for PC, and `material_property_set` makes colour variants as copies.
- New UdonSharp templates: a switch that everybody sees, a teleport, pickups that come
  back, saved player data, network events with parameters and VRCTween animations.
- Recipes do more for worlds: `scene_overview` (new) describes what is in the open
  scenes, `vrc_world_camera_setup` sets the spawn point, `vrc_mirror_toggle_setup`
  can place the mirror, too, `vrc_yamaplayer_install` takes place, direction and width,
  `bake_status_verify` can bake the light and wait for it, `tmp_text_batch_set` puts a
  text on a wall, `vrc_world_chair_setup` makes a seat of any bench,
  `vrc_world_pickup_setup` takes the object that is named, too, also as one with all its
  parts, `layer_collision_matrix_set` sets up VRChat's layers, and `workflow_quest1` checks
  whether a world is light enough for Quest. `input_simulate_press` walks the player of
  ClientSim and says how far it came.
- `find_recipe` says when none of the recipes fits, and `scene_query` finds components by
  what they derive from, too (`type:"Renderer"`).
- The consent dialog is available in Japanese and says that AI tools can run C#
  in the editor.
- `unity_health_check` and `doctor` say when the server and the Unity package are
  of different releases, and which one to update.
- **When no editor is found, `unity_health_check` and `doctor` say why**: for each
  Unity editor that is open, whether the package is missing, not enabled yet or turned
  off, whether a dialog waits for you, or whether Unity is still importing.
- `doctor` names the vrc-get version.
- **`await` in `execute_editor_command`.** A snippet can wait for something while
  Unity goes on. One that returned a task which was still running froze Unity for good.
- `ndmf_bake_run` answers with `problems`, what NDMF reported during the bake, with the
  errors of the console, and with meshes that a tool has broken. An avatar with an error in
  it was saved without a word. It also counts the triangles of the result.
- `vrc_avatar_audit` also looks where the view point is, and the dry run of an avatar names
  components whose script is lost.
- The npm package contains the licences of the libraries it bundles
  (`build/THIRD_PARTY_LICENSES.txt`).

### Changed
- **`unity_editor` launch opens a project only in its own Unity version.** Unity
  converts a project when a newer editor opens it, which cannot be undone;
  that needs `allow_version_change:true` now.
- **`vpm_manage`** refuses what used to do more than asked: an `upgrade` with a
  version but no package (it upgraded everything), blank values, a VRChat SDK
  made for another Unity version (vrc-get only asks, and `-y` answered yes).
  `create` needs a full path and makes Unity 2022.3 projects unless `unity`
  says otherwise.
- **15 batch recipes need a folder.** Without one they changed every material,
  texture or model in the project. The `ndmf_bake_run` recipe now points at the
  tool of the same name; the recipe ran NDMF on the avatar in the scene itself.
- **Recipes that create a file no longer replace an existing one.** Scripts,
  animation clips, prefabs and other assets need a free name; exports and pictures
  take `overwrite:true`.
- **Real uploads need the Unity package of this release.** `npx` updates the server
  by itself, VCC does not update the package. With an older one nothing is uploaded,
  the permission file stays, and the answer asks for the update. The dry run and
  every other tool still work with it.
- Only the Unity plugin looks at the permission for an upload now. Without one the answer is
  `PERMISSION_REQUIRED` instead of `ARM_REQUIRED`, and `UNITY_MCP_ARM_FILE` and
  `UNITY_MCP_ARM_TTL_MIN` count in the environment of the Unity Editor alone.
- Real uploads from Unity 6 editors are refused: once something was uploaded
  from Unity 6, VRChat no longer accepts updates for it from Unity 2022.
- `asset_import` calls run one after the other; two at once could swap their
  answers.
- **A call waits while Unity is busy** and runs afterwards. During a compile every
  `execute_editor_command` failed with `DOMAIN_RELOAD`, and in the seconds after a
  reload, or during an import, every call failed with `BUSY_MODAL`. What had
  already started is still reported and never repeated, and a dialog that needs an
  answer is still named at once. `unity_health_check` with
  `wait:"compile_idle"` waits until Unity answers again. The first call of a session
  waits as well when it meets an editor that is just reloading its scripts, as
  projects with the VRChat SDK do right after they were opened. A project whose
  editor crashed is no longer taken for a frozen one when some other program has
  got its process id since.
- Uploads, bakes and other jobs stop waiting when Unity shows a dialog, and say
  which one (`waiting_for_user`). The job goes on once you have answered it.
  `job_status` also answers while a job keeps Unity busy.
- **`vrc_upload` needs `object_name` when several avatars are in the open scenes.**
  It took the first one. The dry run and the upload name the avatar they used;
  `vrc_avatar_audit` and `vrc_menu` start with an active avatar and list the others.
- **Unity objects in a snippet's result arrive as type, name and path**, one that is
  returned by itself also with the fields the Inspector shows. Reading all of their
  properties filled the 256 KB with a single material, and left copies of meshes and
  materials in the scene.
- `unity_editor` asks for the full path when it gets only a project's name. It
  answered that no editor has this project open.
- `Object` and `Random` in a snippet mean Unity's, not .NET's (CS0104), and `Task` needs
  no `using`.
- A snippet no longer fails with CS0006 ("Metadata file ... could not be found")
  when it is compiled in the moment in which Unity replaces the project's
  assemblies, for example right after a script was deleted.

### Fixed - VRChat uploads
- **A failed upload could be reported as uploaded.** The SDK returns normally
  after a network timeout, and only logs it when a file could not be stored.
  The tool now reads the record back from VRChat and reports success only when
  it lists a new file; the answer carries the new version number.
- The check for components that VRChat does not allow on avatars works again.
  It looked for the SDK's search in a class that does not have it and reported
  nothing.
- Refused before the permission is used: play mode, scripts that do not compile, more than
  one PipelineManager, a missing thumbnail, an account that may not publish, and what
  the SDK does not build. For worlds these are VRChat's layers, a missing spawn point,
  UdonSharp errors and everything else that the SDK's panel lists as an error; for avatars
  a missing Animator, textures without "Streaming Mip Maps", sounds without "Load In
  Background", too many synced bits, parameters that the menu uses but the avatar does not
  have, Dynamic Bones, models without "Read/Write", a humanoid rig whose chest, neck or
  shoulders are not assigned, more PhysBones, contacts or constraints than the SDK allows,
  and more.
- The dry run names the same reasons, and looks at `blueprint_id` and the PipelineManager
  the way the upload does. It called uploads fine that were refused afterwards. What a tool
  on the avatar may still put right during the build is a warning: VRCFury does so with most
  of these, Avatar Optimizer and converters for Quest with meshes and materials.
- The answers name the platform that is uploaded. PC and Quest/Android need one upload each.
- Right before the permission is used, the upload makes sure that the scene, the ID and the
  signed-in account are still the ones it has checked.
- Messages contain VRChat's own answer, and an SDK timeout is no longer reported
  as a cancelled job. When an upload breaks off, they say whether VRChat may have the
  new version already.

### Fixed - NDMF bake
- **Baked prefabs lost their meshes and controllers**: the assets were kept in a
  folder that NDMF empties after every avatar build and when play mode ends.
  They now stay next to the prefab, in `<output_dir>/Generated`. Every bake adds
  files there; delete the bakes you no longer need.

### Fixed - Unity plugin
- **No log messages arrived after play mode**: once play mode had ended,
  `get_logs` and the logs of `execute_editor_command` stayed empty until the next
  script reload.
- **Many calls at once no longer bring each other to a standstill.** Every waiting
  `execute_editor_command` held a thread that the running one needed. 40 at once
  paused for 20 seconds, and on a fully loaded PC until all of them had timed out.
  They run in the order they came in now, without a pause.
- **Code that makes menus, clips or other assets no longer leaves empty ones when it
  runs again.** When an asset takes the place of an older one, Unity 2022.3 drops
  whatever is changed in it after `AssetDatabase.CreateAsset` as soon as the next asset
  is made. Assets that `execute_editor_command` makes keep it now.
- **Work that is put off gets done while you look at another window.** Unity calls
  `EditorApplication.delayCall` only while its own window is in front. With the AI client
  in front, nothing happened after such a snippet, menu item or package function until
  somebody clicked on Unity.
- **The first question, whether to enable the bridge, comes up behind other windows, too.**
  When the assistant had opened Unity, the question waited for a click on Unity's window, and
  the launch waited with it until its time was up.
- **What code changes in a scene is no longer lost.** Unity takes no notice of what is
  changed without `Undo` or `EditorUtility.SetDirty`: the scene did not count as changed,
  `SaveOpenScenes` left it out, and Unity closed without asking. In the instance of a prefab,
  which nearly every avatar is, the new value of a script was gone even after the scene had
  been saved. What `execute_editor_command` changes in the open scenes counts now and is
  saved with them.
- **Ctrl+Z takes back what the assistant's code has done in a scene, one call at a time.**
  Unity puts everything that happens without a click or a key in its window into one step, so
  a single Ctrl+Z could take back all that the assistant had done since. What code does
  without `Undo` was not in there at all: new values, new objects and components, another
  parent, what it deletes (`Object.DestroyImmediate` is final in Unity), and what
  `PrefabUtility` does to an instance with `InteractionMode.AutomatedAction`. When other
  steps had changed the same parent before, Ctrl+Z after that could lose objects or crash
  the editor. Every `execute_editor_command` is a step of its own now, with all of that in
  it. Some things are kept, but stay on Ctrl+Z: a new order of the same children, components
  that the project's own scripts add and what they delete without `Undo`, and what comes
  after an `await`. So do new values of components in two cases, because comparing them
  would take too long: in a scene with thousands of the same component, for that one, and
  once code has been calling the methods of `Undo` for more than a second.
- `EditorSceneManager.SaveOpenScenes` in `execute_editor_command` answers with an error
  when a scene has no file yet. Unity opened a dialog, and every call waited behind it.
- `vrc_avatar_audit` counts PhysBones the way the SDK does; it included ignored
  bones.
- `camera_capture` shows skinned meshes in their current pose and, with
  `focus_target`, the object it was asked to frame. An idle editor showed the
  state of its last frame.
- `execute_editor_command`: the same snippet no longer answers with an old
  result after the build target, a script define or a constant of the project
  changed; results over 256 KB are cut and marked again; a cancelled or
  superseded call no longer runs its code afterwards. Cached snippets are removed
  after 30 days.
- **Nearly every recipe failed in projects with Unity's Localization package**
  ("The type 'JObject' exists in both ..."), and `Tuple` could not be used in any
  project. Libraries that bring a second copy of such a type along no longer get
  in the way of the real one; VRChat SDK 3.11 comes with one for `Span`.
- `execute_editor_command` reads `using` lines the way they are meant: several on
  one line work, and those inside a text block stay there. 11 recipes that write a
  script (UdonSharp, editor windows, DOTween, ...) produced files without most of
  their `using` lines.
- `execute_editor_command` leaves nothing out without saying so: `resultErrors` names
  what could not be read, `logsDropped` counts the log messages that were too many (the
  last ones and the errors are kept now, not only the first 500). Texts that look like
  a date arrive as they are, and a dictionary keeps entries whose keys look the same.
- A snippet's own static fields start anew with every run, and a snippet that had to
  wait for a compile no longer runs in the play mode that has begun meanwhile.
- The write lease keeps the time it was taken for when Unity reloads its scripts; it fell
  back to two minutes.
- `unity_health_check` with `wait:"compile_idle"` also waits until Unity has entered or
  left play mode.
- After a script reload `job_status` knows how the last jobs ended. A question that came
  too early was answered with "unknown job", and one long result cost all the others
  theirs.
- A job whose code had not begun yet when Unity reloaded its scripts runs afterwards; it
  was given up.
- **An avatar's bones could be found twice.** While NDMF shows a preview in the Scene view
  (Modular Avatar's Scale Adjuster, for example), it keeps copies of them in a hidden
  scene, under the same names. The tools and the recipes see only what the Hierarchy
  shows; they could change a copy and call it a success.
- Objects with a "/" in their name are found.
- `asset_import` waits for its own package; another one that was imported in the same
  moment ended it.
- `vrc_menu` tree: a submenu that comes up a second time looked empty. It is marked as
  `listedBefore`.
- `vrc_menu` audit: `deadMenuItems` was 0 when a menu item used a parameter that no
  animator has. It counts every item that does nothing, and says when a parameter with
  nearly the same name exists (`jacket` and `Jacket`).
- `camera_capture` refuses a `target` or `focus_target` that does not exist or does not
  belong to the view; the picture just showed something else.
- `bundle_size_estimate` counts what a world takes along, and names the object that uses it.
  It also counted what an instance has replaced in its prefab.
- `get_logs` also answers while a dialog or an import blocks the editor, and
  returns up to 2000 messages.
- An editor whose registry file was locked for a moment stays visible to the
  others.
- The tests inside the package no longer keep a project from compiling: they are left
  out in a project without Unity's Test Framework, and compile without the VRChat SDK.
- The name of the dialog that blocks Unity is also found while Unity cannot answer
  Windows' messages; asking for it could hang the connection.
- A timeout says whether anything of the request ran.
- Connection messages in the Console carry no stack trace, and the check for a
  blocking dialog is no longer listed as a client.
- The first message of a connection, read before the token check, is limited to
  64 KiB.
- The connection no longer follows the project's shared JSON settings
  (`JsonConvert.DefaultSettings`), which any other package can change.
- A package archive unpacked by hand over an older version is noticed by Unity.
  Every file of the 2.6.10 archive was dated 2026-01-01, and Unity tells a
  changed file by its date alone: with a tool that keeps those dates, the old
  code would have gone on running. The date of the files now changes with their
  contents. (VCC and ALCOM set the dates themselves.)

### Fixed - server
- `get_logs` listed only what arrived while the server was connected; errors
  from before that, or from a domain reload, were missing.
- **An editor that has stood still for minutes** (a long import, a dialog nobody has
  answered) no longer counts as closed. `job_status` and `get_logs` failed, and a call
  without `project` went to another open project.
- `get_logs` still has the last messages of an editor that crashed or was closed.
- A part of a project's name keeps its meaning: when a project with exactly that name
  opens later, the server asks instead of changing over.
- A lost connection no longer invites a second upload or bake: the answer keeps
  the job id, points at `job_status` and is not marked retryable. When a script reload
  ends a job, it says how the job ended.
- The server ends when its MCP client closes; before, it could live on and keep
  the write lease.
- A timeout says what to do next, when Unity may still be working on the request.
- Large answers (tens of MB) no longer run into the timeout.
- The avatar and upload tools name the VRChat SDK that a project lacks; the answer
  was only "unknown method".
- `unity_editor` launch took the window that shows Unity's import progress for a
  question to the user. It tells them apart now, and so does `native_dialog`. When
  Unity does ask something, or has ended again, the answer comes after a few seconds
  instead of three minutes, and quit names the dialog that keeps the editor open. A
  second launch does not start a second editor while the first one is still at such a
  question.
- **Project folders with a Japanese name**: `unity_editor` and `native_dialog` did not
  find the editor of such a project when the plugin was not running in it.
- Dialogs are also found when everything runs over ssh. When the dialogs or the
  programs of the PC cannot be read at all, the tools say so; it looked as if there were
  none. Looking for them no longer holds up the other calls.
- A `regex` for `get_logs` that would never end is stopped after a second; it blocked the
  server for good. An answer that arrived while the PC stood still is no longer late.
- After a crash, `unity_editor` launch refused to open the project until somebody
  deleted `Temp/UnityLockfile`, and `vpm_manage` did not clean the old build cache. On
  Windows the server now sees that no Unity holds that file.
- Streaming mode locks `native_dialog` and also masks user names with spaces,
  in `/Users`, `/home`, network paths and the home folders of a NAS, and in recipe
  resources.
- `unity_editor` quit works on macOS and Linux; editors of other users count as
  open; `find_recipe` honours `names_only` for exact names.
- After an update in VCC while Unity is open, the server says that Unity has yet to take
  the new version in, and how. It went on asking for the update.
- `unity_health_check` with `wake` says when Unity's window could not be put in front; it
  always said "ok".
- `unity_editor` quit makes sure that the process has this project open. After a crash,
  the editor of another project can have got the same process id.

### Fixed - recipes
The code of 355 recipes was corrected, and eight became notes. What mattered most:
- **Only the object you name is changed.** 61 recipes changed the selected object
  when the name they were given did not exist. And of several objects with one name
  - every avatar has a `Body` - the first one was taken. Both are errors now; a path
  like `AvatarB/Body` says which one is meant.
- **Success means that something happened.** `addressables_group_create` and
  `localization_table_create` create what they are named after, `unity_test_run`
  returns the results instead of only starting the tests, `udonsharp_compile`
  answers with file, line and message of every error, and
  `anim_parameter_default_set` and the physics defaults are really set.
- **About 40 recipes only looked whether a package is installed and answered
  success.** They do now what they are called: `font_asset_create` makes the
  font asset, `spline_create` the curve, `ik_constraint_setup` the constraint,
  `tonemap_setup`, `color_grading_apply` and `depth_of_field_setup` set the
  values in a post-processing profile, `input_simulate_press` holds a key,
  `mesh_simplify` sets up the tool that is installed, and `ndmf_pass_inspect`
  lists the build steps in the order NDMF runs them. Six became notes, because a
  window or your own code has to do it (Recorder, Sentis, Multiplayer Play Mode, whose
  three recipes are the note `mppm_clone_create` now).
- `shader_compile_audit` compiles every shader of a folder once, in the stages that
  its passes have. Unity remembers errors only of shaders that were drawn since the
  last script reload, so broken ones were missed.
- `unity_test_run` says that play mode tests cannot report in a project with the
  VRChat Worlds SDK. The run never ended and the editor stayed in play mode.
- **`asset_orphan_finder` and `asset_usage_report` look at the open scenes as they are in
  the editor.** They read the saved files only: what a new or unsaved scene uses was listed
  as unused.
- `mesh_simplify` tries the settings and says how many triangles the build will have. Meshia
  breaks a mesh that has triangles without any area; the recipe finds them, and can write a
  simplified mesh without them.
- `vrc_expr_params_audit` finds the parameters that nothing on the avatar uses, and takes
  them out of the list when asked to. `vrc_avatar_dynamics_pose_test` says when hair or a
  skirt starts inside a collider, which no setting of the PhysBone can make good.
- Every recipe says what it does and what each argument means. 98 had no real
  description, so `find_recipe` could hardly find them.
- **`find_recipe` finds the right recipe.** It compared pieces of words (`set`
  found `asset`, `textures` did not find `texture`). Now it takes whole words in any
  form, knows words with the same meaning and common Japanese ones, and names in
  `notInLibrary` what no recipe has. Of 54 questions kept for the test, the right
  recipe was among the first three for 30 before and for 52 now.
- `package_manager_install` waits for Unity's answer and reports it; it answered
  success as soon as it had asked. The three build recipes name the errors of a
  failed build, and build for the target the project is set to unless told otherwise.
- About 110 recipes asked for uGUI or the Test Framework without using them, and did
  not compile in a project without these packages. Five do need one and say so.
- `booth_unitypackage_import` shows what a package adds and which of your files it
  would overwrite; the tool `asset_import` imports it. Before, it started the
  import and reported success.
- `unity_yaml_repair` changes a file only when asked to. It used to write a comment
  next to every lost script and called that repaired.
- `anim_parameter_rename` also renames the parameter in transitions, blend
  trees, state settings and VRChat parameter drivers. Before, everything that used
  the old name stopped working.
- `asset_bulk_move_asset` keeps subfolders together; it used to empty them all
  into the target folder. It and `asset_bulk_rename_asset` list what failed.
- Recipes that write a script check that the packages it needs are installed,
  name the class like the file and, for UdonSharp, create the program asset as
  well, so that the script can be added to an object. The DOTween templates say that
  DOTween does not run inside VRChat.
- Size limits, mobile shaders, spatial audio and event timings come from the
  installed VRChat SDK, and Unity constraints are converted by the SDK itself.
  `vrc_expr_params_audit` counts Int and Float with fewer bits the way SDK 3.10.6
  and newer do.
- The persistence recipes use VRChat's real limits (100 KB of PlayerData and 100 KB
  of PlayerObject data per player and world) and read the test data where
  ClientSim keeps it.
- The VRCFury recipes set up what they are asked for through VRCFury's own API;
  they added an empty component or looked for one that does not exist.
- `vrc_menu_enum_fix` used wrong numbers for the puppet controls and changed every
  menu in the project. It reports now, and repairs only when told to.
- The scene scans include inactive objects, and the physics material and drag
  recipes compile on Unity 6.

### Security
- The bundled MCP SDK is 1.32.3 (was 1.30.0), and `npx` installs one package
  instead of about 95; `npm audit` reports nothing.
- On Windows the server starts `powershell` and `taskkill` by their full path. A
  file of that name in the folder where the AI client was opened could have been
  started instead.

## [2.6.10] - 2026-11-09

Unity plugin + npm server release. Publish both together. The arm gate is
exactly 2.6.9's (the plugin claims the arm; the server only pre-checks).

### Added
- `native_dialog` tool (19th): clicks the exact `OK` button of exactly one
  single-button native notice owned by the Unity editor of an exact project,
  only with a fresh user-approved `confirm:true`; never Cancel/No/Discard.
- **Human-only dialogs are never answered**, whatever `confirm` says: any
  dialog with more than one button, or whose title/text is a copyright
  certification, terms, consent, license or account prompt (for example the
  VRChat SDK "Copyright ownership agreement"). Checked by the server and again
  right before the click. The user answers those in the editor.
- `unity_health_check` / BUSY_MODAL report such dialogs as `kind: human-only`
  with advice to ask the user.

### Fixed
- Native dialog body text was never captured (always empty); non-ASCII button
  labels came back garbled.

### Changed (vrc_upload, plugin side)
- Existing avatars are now fail-closed like worlds: the record must be the
  requested ID, owned by the signed-in SDK user and already private.
  Updating public content from vrc_upload is refused.
- The SDK builder UI is disabled during BuildAndUpload (as the control panel's
  own Upload button does). New content no longer loses its fresh ID mid-upload
  ("Failed to agree"). New content reports a note to save the scene.
- The upload result now reports the new blueprintId for new content (it was
  empty).
- World dry run now fails when the VRChat layers / collision matrix are not
  set up; the SDK refuses to build such a world, so the real upload used to
  fail only after the arm was spent.
- SDK credentials are synchronized (BestHTTP cookie -> ApiCredentials) before
  any remote metadata call ("Missing Credentials" while the SDK looks signed in).
- Existing content: remote metadata is loaded and kept; never sent empty.
  New content: Name/Description/Tags set, release status `private`; a new
  avatar needs a thumbnail (dry run reports it).
- Worlds are private-only and fail closed: the scene's PipelineManager owns
  the identity, an existing world must belong to the signed-in user and be
  private, a new world needs an explicit name and an existing thumbnail and
  gets capacity 32 / recommended 16 (SDK UI defaults).
- The arm is claimed after credentials, metadata and these checks are ready
  and re-verified, before the first change (avatar blueprintId pin) and the
  build, so a failed preparation keeps the arm.

## [2.6.9] - 2026-11-02

Unity plugin + npm server release. Publish both together: a real
`vrc_upload` needs the server and the Unity package from this release.

### Fixed
- **Every MCP-driven real `vrc_upload` was refused (2.6.7–2.6.8)**: the
  npm server consumed the human arm file before submitting the job, and
  the plugin-side arm check added in 2.6.7 (M-1) then found no file, so
  the job always failed with "arm file not found" (fail-safe — nothing
  was published, but the arm was used up). The Unity plugin is now the
  single consumer: once the VRChat SDK builder is ready, before anything
  is changed or built, it checks the TTL and deletes the arm while
  holding an exclusive claim lock (`vrc-upload.arm.lock`, created with
  `FileMode.CreateNew`). A setup failure before that point (SDK control
  panel not logged in, SDK types missing) leaves the arm in place; an
  attempt that goes on to build uses it up. One arm still buys exactly
  one attempt, also when attempts race - including two editors sharing
  one arm (L-3) - and a client that bypasses the server still cannot
  skip it on `vrc.upload` (M-1). The claim deliberately does not rely on
  `File.Move`: Mono on macOS/Linux implements it as link + unlink, so two
  concurrent moves of one file can both succeed. The server only
  pre-checks the arm (early `ARM_REQUIRED` without submitting anything)
  and never consumes it.
- Arm TTL: the plugin reads `UNITY_MCP_ARM_TTL_MIN` the way the server
  does (culture-invariant, positive and finite - `1.5` no longer becomes
  15 minutes in locales with a decimal comma, and `Infinity` is
  ignored), and an arm stamped more than a minute in the future (the
  clock was set back after arming) is refused by both the server and the
  plugin instead of outliving its TTL.
- The feature check is bound to the connection that carries the real
  upload: `job.submit` is sent with `requireWelcome` (new `CallOptions`
  field), so if the editor reconnects to a plugin build without
  `vrcUploadArmClaim` between the check and the submit, the client
  refuses to send (`PLUGIN_UPDATE_REQUIRED`, arm untouched) instead of
  trusting the earlier check. The pre-check waits as long as `job.submit`
  used to (15 s), so a reload in progress is waited out as before.
- A claim lock left behind by a crashed editor no longer needs manual
  cleanup: arming or disarming (Creator Console, `tools/*.bat`) removes
  it, and Creator Console reports it.
- **Creator Console and the upload claim now use the same arm file and
  lifetime**: both honor `UNITY_MCP_ARM_FILE` / `UNITY_MCP_ARM_TTL_MIN`
  from the Unity Editor's environment. Before, the Console armed and
  showed the default path with a fixed 30 minutes while the claim honored
  the overrides. The Console evaluates the arm with the claim's own rules
  (`UploadArmClaim.Inspect`), so it no longer showed DISARMED for a huge
  lifetime the gate accepted, or ARMED for a future-dated arm the gate
  discards; it shows the arm file and the effective lifetime.
- A call without a usable arm is refused before the SDK control panel is
  opened (read-only check), and the SDK types the upload needs are looked
  up before the claim, so a missing type no longer uses up the arm.
- `tools/disarm-vrc-upload.bat` broke on its own "(no arm file)" message
  (unescaped parenthesis inside a block).
- **A project selector could switch projects**: a pooled client is
  pinned by full path and re-resolves on every reconnect, and while that
  editor was restarting the substring fallback could connect it to
  another project whose path contains it (`.../Avatar` -> `.../Avatar2`).
  An absolute path now selects only that project and a relative path
  matches whole folder names (never part of one), with no substring
  fallback for either; a bare name prefers the project whose name or
  folder is exactly that name; when the exactly named project is
  registered but down, the call says so instead of picking another; and a
  selector keeps meaning the project it first resolved to for the rest of
  the server session - an editor that quits removes its registry entry, so
  a bare `fox_neo01` used to fall through to `fox_neo01_jacket` while
  it restarted.
- **macOS/Linux defaults**: the server's default registry and arm folder
  now match the plugin's `LocalApplicationData` (`$XDG_DATA_HOME`, else
  `~/.local/share` - what Unity's Mono answers on macOS and Linux).
  Through 2.6.8 the server looked under `~/AppData/Local` there, so the
  two sides never met unless `UNITY_MCP_REGISTRY_DIR` (and
  `UNITY_MCP_ARM_FILE`) were set for both. `unity_editor` status/launch and
  the `vpm_manage` library check use the same folder. An explicit
  `LOCALAPPDATA` is still honored first (the plugin ignores it), and on
  macOS an editor started from Unity Hub does not see variables set only
  in a shell.
- Tests: the server arm tests now emulate the plugin-side gate of each
  plugin generation (claim / read-only check / none); the old test only
  asserted that the server deleted the file, which is how the conflict
  with the plugin-side check went unnoticed. New Unity EditMode tests
  (`UploadArmClaimTests`) cover the claim itself, including racing
  claimants; `featureContract.test.ts` pins the `vrcUploadArmClaim`
  string and the claim's position across server and plugin in CI;
  `requireWelcome.test.ts` covers the send-time check, including a
  reload into a downgraded build; `discovery.test.ts` and
  `dataDir.test.ts` cover the selector and default-folder changes.

### Changed
- **Real uploads need the server and the Unity package from the same
  release**: the plugin advertises the `vrcUploadArmClaim` feature, and
  the server submits a real upload only to a plugin that advertises it.
  Otherwise it answers `PLUGIN_UPDATE_REQUIRED` (not retryable; nothing
  submitted, the arm left in place; `dry_run` is unaffected). An older
  server with the new plugin also fails safe: the plugin refuses with
  "arm file not found" and a hint to update the server.
- Project selectors (see Fixed): an absolute path is exact-only, a
  relative path must match whole folder names (`VRChat/Manuka` works,
  `VRChat/Man` does not), a bare name that exactly matches one project's
  name or folder selects it even when other projects contain that name
  (it used to be `PROJECT_AMBIGUOUS`), and a selector's meaning is kept for
  the server session.
- `UNITY_MCP_ARM_TTL_MIN` must be a plain positive number and is capped
  at 1440 minutes on both sides (`0x10` used to mean 16 minutes on the
  server and the default on the plugin); `UNITY_MCP_ARM_FILE` must be an
  absolute path everywhere (a relative value is ignored), and
  `tools/*-vrc-upload.bat` honor it.

## [2.6.8] - 2026-08-12

Unity plugin + npm server release: the audit's remaining actionable
robustness items, CI, and a documentation refresh. Supersedes 2.6.7 on
npm (2.6.7 shipped to GitHub/VPM only; everything in it is included
here).

### Added
- **CI** (`.github/workflows/ci.yml`): typecheck, the full vitest suite
  (real-TCP mock plugin included), the esbuild bundle and the metadata
  smoke now run on every push/PR, on Ubuntu and Windows. Shipped quality
  was previously guarded by local release gates only.

### Fixed
- Robustness (audit follow-ups): the log-query regex is length-capped
  (ReDoS surface); `vpm_manage` rejects `-`-leading package/version
  values (argument injection); the arm file is consumed atomically
  (rename claim — two concurrent real-upload attempts can no longer
  both pass one arm); `unity_editor launch`'s `editor_path` must point
  at a Unity editor binary; the TCP dial phase is timeout-bounded (a
  SYN hang could park the reconnect loop forever); a send on a closing
  socket answers retryably instead of waiting out the 60 s timeout;
  VCC's `settings.json` is updated via temp+rename (no more torn file
  on a mid-write crash); `vrc-get` discovery no longer accepts
  `.cmd`/`.bat` shims it cannot spawn.
- Plugin robustness: connection count capped at 16 (pre-auth
  thread/handle exhaustion); `ndmf.bake`'s `outputDir` must stay under
  `Assets/` with no traversal; a malformed request field answers
  `INVALID_PARAMS` instead of tearing the session down; an oversized
  response answers an error instead of silently killing the session;
  `asset.importPackage` unsubscribes its callbacks when the import
  throws synchronously; the unauthenticated HTTP health endpoint no
  longer discloses the project path (user name) — `projectName` stays;
  csc diagnostics are forced to English (`-preferreduilang:en`) so
  Japanese-locale editors stop producing mojibake diagnostics.
- Documentation refresh: READMEs (EN/JA) describe the current 18-tool
  surface (upgrade action, two-stage editor detection, dialog naming,
  baked-prefab audits), the POSIX status, the Unity-6-out-of-scope
  policy, and the both-sides arm gate; `NOTICE.md` credits the bundled
  MIT dependencies (@modelcontextprotocol/sdk, zod); the recipe-format
  doc explains the body-only `sha1` and the doc/redirect text blocks.

## [2.6.7] - 2026-08-12

Unity plugin + npm server release: fixes from an independent external
audit of the public repository (static review of all files plus test and
distribution verification on a clean machine).

### Security
- **Token files are tightened on POSIX and watched on Windows** (H-1):
  the discovery-registry entry and the consent file embed the same-user
  auth token, but no permissions were ever enforced - a relocated
  `UNITY_MCP_REGISTRY_DIR` or a POSIX umask 022 left them readable by
  other local users, and the token is what authorizes C# execution in
  the editor. Files are now chmod 600 (dirs 700) on macOS/Linux,
  best-effort, and Windows logs a one-time warning when the registry
  dir is moved out of `%LOCALAPPDATA%`.
- **The human arm gate is also enforced inside the editor** (M-1): the
  one-shot arm file for real VRChat uploads was checked only by the npm
  server, so a client holding the registry token could drive the plugin
  directly and bypass the human gate. The plugin now reads the arm file
  (existence + TTL, same path and env overrides as the server) before a
  real upload; consuming it stays server-side.

### Fixed
- **`eval.run` works on macOS/Linux editors** (M-2): the engine probe
  looked for `NetCoreRuntime/dotnet.exe` only; non-Windows Unity ships
  an extensionless `dotnet`, so eval was permanently
  `EVAL_ENGINE_UNAVAILABLE` there. Both names are probed now.
- **`unity_editor quit` verifies a registry pid is really Unity**
  (M-3): a stale registry entry plus OS pid reuse could have pointed
  `taskkill` at an unrelated process; registry-sourced pids are now
  checked against the live Unity.exe process list before any kill, and
  a mismatch is reported instead of acted on.
- **A failed editor launch can no longer crash the MCP server** (M-4):
  the detached spawn had no error listener, so an async spawn failure
  raised an unhandled 'error' event.
- **One `pidAlive`** (M-5): the server had two implementations that
  disagreed on EPERM (alive vs dead), so quit could misreport its
  outcome. Single implementation now (EPERM = exists = alive).
- **A vrc-get output overflow is no longer reported as a timeout**
  (M-6): exceeding the 8 MiB output buffer also sets the same `killed`
  flag a timeout does and was answered as retryable; it is now a
  distinct, non-retryable failure - rerunning cannot help.
- Documentation corrections (M-7..M-10, audit): `eval.run`'s wire
  parameter is `runAsJob` (was documented snake_case); the streaming-
  mode lock table lists all seven locked tools plus takeover (README
  and STREAMING.md had the pre-2.6.0 four); the landing page referred
  to a nonexistent `recipe_get` tool (it is `find_recipe`); the p3
  smoke is 16 checks, not 12; the npm README tool list now names all
  18 tools. Headless EditMode instructions documented (`-quit`
  silently skips `-runTests`). `engines.node` raised to `>=20.19` to
  match the toolchain.

## [2.6.6] - 2026-08-11

npm server + Unity package.

### Fixed
- **`unity_editor launch` names the dialog that is blocking startup** (F-15):
  `BUSY_MODAL` can only name a dialog once the plugin has loaded, so a modal
  that blocks Unity *during startup* — the New Input System backend prompt a
  world project raises, a Safe Mode question, the plugin's own consent
  dialog — landed in the one window where nothing could name it, and launch
  timed out with a guess ("a consent dialog, Safe Mode prompt or long import
  may be in the way"). The server now reads the blocking dialogs from the OS
  (user32, detection only, never presses) and returns
  `blockingDialogs: [{title, buttons, text}]` plus a hint that says which one
  to answer; when there is none it says so, so a long import is no longer
  confused with an unanswered prompt.
- `enrichBusyModal` reports `probedPid` (and `probedCandidates` when there was
  more than one candidate), so a named dialog cannot be attributed to the
  wrong editor.
- `sys.modal` returns every visible dialog as `modals`, not just the first —
  stacked dialogs used to be reported only as a count.
- `asset_import` echoes `packagePath` (what the caller passed; `package` is
  Unity's extension-less callback value) and explains `assetCount: 0` instead
  of leaving "already up to date" indistinguishable from "empty or failed".
  The `assets[]` note now says the list is everything Unity imported during
  the window, not a manifest of the package.

## [2.6.5] - 2026-08-10

Unity package only; the npm server is unchanged (stays 2.6.4).

### Fixed
- **The avatar audits accept a baked prefab, so their own advice works**
  (F-13): `textureMegabytesAnimOnly` is 0 on an unbaked avatar and the note
  says to "run ndmf_bake_run and audit the baked result" — but the bake
  answers with a prefab ASSET path while `vrc_avatar_audit` / `vrc_menu`
  resolved scene objects only, so following the note produced
  `INVALID_PARAMS`. Both tools now take an asset path as well: the prefab
  is instantiated as a throwaway copy (`HideFlags.DontSave`), audited, and
  destroyed before the call returns, with `avatarAssetPath` echoed in the
  result so it is clear what was measured. Scene resolution is tried first
  and is unchanged. The note now says to pass `outputPrefabPath` straight
  back.
- **`vrc_menu` audits puppet controls instead of writing them off** (F-11):
  Radial/TwoAxis/FourAxis puppets keep their parameters in
  `subParameters` and leave `parameter` empty — the normal, working
  shape. The audit read `parameter` only, so every puppet hit the
  "no-parameter" early-out: working ones were reported as if broken, and
  a puppet whose parameter was undeclared, unused by any animator, or
  animating deleted transforms was never judged on any axis and could
  not reach `deadMenuItems`. Controls are now judged on every parameter
  they drive (worst axis wins), the judged names ship as `parameters`,
  and `no-parameter` means genuinely nothing is wired. `vrc_menu tree`
  gained `subParameters` for the same reason — a puppet used to dump as
  `parameter: ""` with its wiring invisible. On the first real avatar it
  ran against, the newly-audited puppet turned up two missing transforms.
  Name collection lives outside the Avatars-SDK compile gate so it is
  unit-tested with plain fakes (6 EditMode tests, no SDK required).

## [2.6.4] - 2026-08-10

Unity plugin + npm server release: the 2.6.3 full-test pass proved the
F-5 modal probe never fired in the field and hardened the release flow.

### Fixed
- **The blocked-editor modal probe actually fires now** (F-8): 2.6.3's
  probe asked `sys.status`, which the plugin answers on its transport
  thread *before* the busy-watchdog — the probe always saw `ok` and the
  enrichment silently no-opped (the regression suite had mocked the
  probe, verifying the graft but never the acquisition). The plugin now
  exposes `sys.modal` — a transport-thread fast path returning the
  native-dialog probe directly (watchdog-independent) — and the server
  probes it first, falling back to `sys.echo` (main-thread queued, so
  the >3 s watchdog answers `BUSY_MODAL` with the modal) on pre-2.6.4
  plugins. A live probe that finds NO dialog now says so too — "long
  import/compile, not an unclicked dialog" is the other half of the
  ambiguity this feature exists to remove. Regression tests now run the
  real probe over real TCP against the scriptable mock plugin.
- **`unity_health_check` names the blocking dialog** (F-9): health wraps
  errors in a normal result and so bypassed the error-path enrichment —
  the tool the docs tell people to start with was the one place the
  dialog name never appeared. All three paths are covered now: the
  all-editors-unresponsive answer probes the blocked editor, the
  resolve-error answer runs the same enrichment as other tools, and a
  frozen-but-connected editor is asked via `sys.modal` directly.
- **`build-public-repo.mjs` can no longer gut the public tree** (F-10):
  the wipe step included `server/node_modules` (thousands of files,
  created by the checklist's own `npm ci` verification), which made
  `rmSync` fail half-way on network filesystems with tracked files
  already deleted. node_modules is now kept across regenerations, and a
  wipe failure prints the recovery command
  (`git -C dist/public-repo checkout -- .`) instead of leaving a
  half-destroyed tree unexplained.

## [2.6.3] - 2026-08-10

Unity plugin + npm server release: three findings from the second field
pass (`BUSY_MODAL` short-circuit hunt on a live avatar project).

### Fixed
- **OS process scan can no longer grab the wrong Unity.exe** (F-7): the
  quit/cleanup fallback introduced in 2.6.1 matched command lines by
  substring, so AssetImportWorkers (same exe, same `-projectPath`,
  spawned exactly when imports are churning) and path-prefix sibling
  projects (`fox_neo01` vs `fox_neo01_jacket`) could be picked —
  quitting a worker reported fake success; force-killing one mid-import
  is the Library-corruption case the tool itself warns about. The scan
  now extracts the `-projectPath` value and requires an exact normalized
  match, excludes `-batchMode`/`AssetImportWorker` processes, and
  returns nothing when more than one candidate survives.
- **Long blocks no longer lose the modal name** (F-5): once the registry
  heartbeat aged past the stale threshold, the server answered from its
  own short-circuit without asking the plugin — so `BUSY_MODAL` carried
  a named dialog for short stalls but only "blocked main thread -
  modal dialog, long import, sleep" for long ones, the exact case the
  feature exists for. The server now probes the blocked editor live
  (hello and the watchdog answer run on the plugin's transport thread,
  main thread not required) and grafts `detail.modal` onto the
  unresponsive answer, keeping the candidates/heartbeat diagnostics.
- **Write operations no longer shrink a custom lease TTL** (F-6): the
  write path auto-refreshes the lease with no explicit ttl, and that
  refresh overwrote a `ttl_s: 900` acquire back to the 120 s default —
  opening a takeover window mid-job. An implicit same-holder refresh
  now keeps the acquired TTL; an explicit `ttl_s` still applies.
- `vpm_manage` with `clean_library:false` now answers
  `libraryClean: {skipped, reason}` instead of silently omitting the
  key, so a skipped clean is distinguishable from a forgotten one.

## [2.6.2] - 2026-08-10

Server-only npm republish. The `tunasync-unity-mcp@2.6.1` npm artifact
was published from a tree whose `build/` and `recipes/` outputs had not
been regenerated, so the tarball shipped 4 files instead of ~418 and the
`tunasync-unity-mcp` bin did not exist after install. 2.6.1 on npm is
deprecated; **the Unity package / VPM 2.6.1 zip is unaffected and stays
current** (no plugin changes in this release).

### Fixed
- npm tarball actually contains `build/index.js` and the recipe set.
- `prepack` now rebuilds the bundle and runs the metadata smoke, so a
  publish from an unbuilt tree fails loudly instead of shipping an
  empty package.

## [2.6.1] - 2026-08-09

Unity plugin + npm server release: the four findings from the 2026-08-09
field verification of 2.6.0 (three real avatar projects, every tool live).

### Fixed
- **Editor-open detection no longer depends on the MCP registry** (F-1):
  `unity_editor` and the `clean_library` guard now check Unity's own
  `Temp/UnityLockfile` first, then the discovery registry for the pid.
  The registry-only check missed Safe-Mode/compile-failure editors — the
  plugin is not loaded exactly when quit and cleanup matter most — and
  let `clean_library` delete `Library/Bee` under a live editor (the one
  real-harm finding). `quit` now locates unregistered editors by OS
  process scan (command-line match on the project path) instead of
  no-opping; `launch` refuses on a present lockfile and says when it may
  be a stale crash leftover; skip/refuse messages name the evidence.
  `launch`'s ready-wait still requires a *registry* entry, so the
  lockfile appearing seconds after spawn cannot fake readiness.
- **`BUSY_MODAL` distinguishes progress dialogs from decision dialogs**
  (F-2): `detail.modal.kind` is `"progress"` (busy-counter title like
  `(busy for 01:14)` or an `msctls_progress32` child) or `"decision"`.
  Progress dialogs get "clears itself — do NOT press Cancel"; the old
  blanket "a human must dismiss this" invited an agent to cancel a live
  import/export.
- **`textureMegabytesAnimOnly` note states the unbaked-is-always-0
  rule** (F-3): Modular Avatar material swaps become animation curves
  only during the NDMF build, so auditing the scene avatar shows 0;
  the note now says to bake (`ndmf_bake_run`) and audit the result —
  a field avatar hiding +16% behind material swaps would otherwise
  read as "no hidden textures".
- **Plugin honors `UNITY_MCP_REGISTRY_DIR`** (F-4): the C# registry dir
  now takes the same env override as the server, unblocking discovery
  on POSIX where the two sides disagreed on the default path.

## [2.6.0] - 2026-08-09

Unity plugin + npm server release: the MCP-completeness roadmap from the
2026-08-09 field session (avatar maintenance work that had to leave the
MCP repeatedly). Supersedes 2.5.0 on npm — 2.5.0 shipped to GitHub only
and everything in it is included here.

### Added
- **`BUSY_MODAL` names the blocking dialog** (P0-1): `detail.modal
  {title, buttons[]}` plus a message line naming the native dialog
  (probed via user32 off the main thread), so "long import" and "modal
  nobody clicks" are finally distinguishable — that ambiguity cost the
  field session three hours. Detection only: pressing buttons stays a
  human decision.
- **Play-mode guard for C# execution** (P0-2): `eval.run` (inline and
  job) refuses with `PLAY_MODE_ACTIVE` while the editor is playing,
  because scene edits then revert on exit while asset changes persist.
  `execute_editor_command allow_play_mode:true` is the explicit opt-in.
- **`vpm_manage action:"upgrade"`** (P1-1): one package or everything;
  conflict warnings that `-y` auto-accepts are surfaced verbatim.
- **Derived-cache clean after package writes** (P1-2): add / remove /
  resolve / upgrade delete `Library/Bee` + `Library/ScriptAssemblies`
  (`clean_library`, default true; refuses while that project's editor is
  open; `PackageCache`/`ArtifactDB` are never touched). Stale caches sent
  the next editor start into Safe Mode three times in the field session.
- **`unity_editor` tool** (P1-3): launch / quit / status for the editor
  process (editorless layer). Unity.exe resolves via editor_path > VCC
  settings > Unity Hub; `-projectPath` spawn only (never `-openfile`,
  which hangs Unity); refuses a second instance on an open project; quit
  is graceful-first with an explicit `force` escalation.
- **`asset_import` tool** (P2-1): first-class non-interactive
  `.unitypackage` import answering with the imported asset list.
- **`vrc_menu` tool** (P2-3): expression-menu `tree` and `audit`. The
  audit's third axis — do the transforms a parameter's layers animate
  still exist? — is what catches dead menu items; the first two axes
  (declared, consumed) looked fine for all eight found in the field.
  Source-controller judgement; AAO/SDK internal dummies excluded.
- **`vrc_avatar_audit` texture supplement** (P2-2):
  `textureMegabytesAnimOnly` adds textures reachable only through
  animation object-reference curves (the Modular Avatar material-swap
  case) that `stats.textureMegabytes` cannot see (~8% on a measured
  avatar).

Tool surface: 15 → 18.

## [2.5.0] - 2026-08-09

Unity plugin and npm server release focused on operator UX and local
diagnostics. The wire protocol remains v1.

### Added
- **Creator Console** (EN/JA): truthful transport state, connected MCP server
  version/PID/session, write-lease owner, latest jobs with progress/cancel,
  compile/reload state and sanitized compiler diagnostics.
- Client-aware setup tabs for Codex, Claude Code, Cursor and generic JSON.
- Human-only VRC upload arm/disarm controls. No MCP method can create the
  one-shot arm file; the UI requires a deliberate local confirmation.
- Read-only `npx -y tunasync-unity-mcp doctor` (`--json`, `--verbose`) for
  Node, recipe bundle, registry/HTTP health, VCC projects and vrc-get checks.
- Searchable bilingual GitHub Pages UI for all 412 public recipes, with
  responsive and keyboard-accessible layouts.
- Unity EditMode coverage for generated client setup and the fixed arm TTL.

### Changed
- `UnityMCP.disabled` is now an immediate kill switch: it disconnects clients,
  stops the listener and registry, releases the write lease and signals active
  jobs. Removing it restarts the transport without a domain reload or duplicate
  Editor hooks.
- The banner and setup surfaces now name Codex explicitly.

## [2.4.5] - 2026-08-09

Server-only release (npm). The Unity plugin stays at 2.4.3 because the wire
protocol is unchanged; Codex clients using `npx -y tunasync-unity-mcp` pick up
the new server automatically.

### Added
- MCP server-wide operating/safety instructions, including project selection,
  write-lease discipline, prompt-injection resistance and the human-only arm
  rule for real VRChat uploads.
- Explicit `readOnlyHint`, `destructiveHint` and `openWorldHint` metadata for
  all 15 tools, with mixed-action tools classified by their strongest side
  effect, plus an stdio distribution-bundle smoke test for the metadata.
- OpenAI Codex CLI, desktop and IDE setup instructions, including the optional
  long-job timeout setting.

## [2.4.4] - 2026-08-08

Server-only release (npm). The Unity plugin stays at 2.4.3 — nothing
plugin-side changed, and `npx -y tunasync-unity-mcp` picks this up
automatically. Findings come from a clean-room post-publish audit
(fresh VCC project, published artifacts only).

### Fixed
- **`vrc_physbone_audit` recipe**: an unset `rootTransform` (the normal
  state — "use my own transform") crashed the recipe with
  `UnassignedReferenceException`. Cause: Unity fake-null — `as Transform`
  on a destroyed/unassigned serialized field returns a non-null wrapper,
  so `?? pb.transform` never fired. The recipe now falls back through
  Unity's overloaded `== null`. (The built-in `vrc_avatar_audit` tool was
  never affected.)
- **`LEASE_HELD` now says what to do**: the server appends a hint that a
  live holder keeps renewing the lease (waiting will not free it) and
  points at `session_lease {action:"takeover"}`.
- **`METHOD_NOT_FOUND` for `ndmf.bake` now says why**: the server appends
  a hint that NDMF is missing from that project and installing
  nadena.dev.ndmf (ships with Modular Avatar) registers the executor.

## [2.4.3] - 2026-08-08

### Fixed
- **VPM zip separators**: entries were stored with `\` (PowerShell
  Compress-Archive default), violating ZIP spec 4.4.17.1. Windows VCC and
  vrc-get/ALCOM (which normalizes separators on extract) were unaffected;
  strict extractors on macOS/Linux could flatten paths. The repo build now
  zips via `tar --format zip` and refuses to ship a zip containing `\`
  entries.
- **License detection**: the provenance note appended after the MIT text in
  `LICENSE` made GitHub report the license as NOASSERTION. `LICENSE` is now
  the pristine MIT text; the note lives in `NOTICE.md`.
- `npm run typecheck` (`tsc --noEmit`) is clean again — strict-null fixes
  in `vcc.ts` and `test/vcc.test.ts` (the shipped sources are what
  downstream users typecheck).

### Added
- GitHub Pages landing page with an Add-to-VCC deep link (the Pages root
  was a 404).
- README quickstart + banner (EN/JA).
- `build-vpm-repo.mjs --prev <index.json>` merges already-published
  versions so the VPM listing keeps its history.

## [2.4.2] - 2026-08-07

### Added
- **`vpm_manage action:"create"` — full project bootstrap without Unity.**
  Copies a VCC template (`avatar` / `world` / `base` / any template folder
  name, case-insensitive) to a NEW directory (never overwrites), runs
  `vrc-get resolve` (templates declare packages but lock nothing), installs
  any `packages` extras, and registers the project in VCC's list
  (`register:false` to skip; a `.bak-unity-mcp` of settings.json is written,
  and if VCC is running its exit may drop the entry - opening the project
  from VCC once re-registers it). Follow-up steps report per-step exit codes
  instead of failing the whole call: once the copy succeeded the honest
  answer is "created, but step X needs a retry". Live-fired: real Avatar
  template + real resolve pulled VRChat SDK 3.10.4 and Modular Avatar 1.18.1
  into a throwaway project, verified via `vcc_project info`, then deleted.
  "Make me a new avatar project with MA installed" now works before Unity
  ever starts.

### Changed (UI polish, live feedback)
- Status window: the open-registry button is gone (debug-only surface that
  caused two live bugs - the GUI-pass focus loop and Windows'
  OpenWithDefaultApp dropping the last path segment); the language cycle
  button label is now Auto/EN/日本語 and fits.

## [2.4.1] - 2026-08-07

VCC/VPM write-path live round (F-22..F-28):
add / remove / resolve all verified against the real filesystem on a
throwaway project with a byte-identical baseline restore. Same-day fixes:

### Fixed
- **F-22**: vrc-get answers benign no-ops ("nothing to do": already
  installed, nothing to resolve) with exit 1 - that surfaced as
  `VRC_GET_FAILED`, making a success-equivalent look retryable. Now
  returns `ok({noop:true, exitCode:0})`.
- **F-23**: a vrc-get timeout kill decayed into a generic
  `HANDLER_EXCEPTION` with `retryable:false` and no detail. Timeouts are
  now `VRC_GET_FAILED` with `retryable:true`, the command, the timeout
  and a reconcile hint (`action:'resolve'`).
- **F-24**: unknown `action` values were rejected by the zod enum inside
  the MCP SDK - before `fail()` - so those errors carried no
  `server:{}` identity. Both VCC tools now take `action` as a string and
  validate in the handler: unknown actions answer `INVALID_PARAMS` with
  the full `{error, server}` block.
- **F-25**: the hand-built `VRC_GET_NOT_FOUND`, `STREAM_MODE_LOCKED`,
  `ARM_REQUIRED` and `CONFIRM_REQUIRED` blocks now carry
  `retryable:false` like every `fail()` answer.
- **F-27**: `vcc_project` is locked under `UNITY_MCP_STREAM_MODE` - it
  enumerates every project on the machine, and WIP project names are
  exactly what streaming mode exists to keep off screen.
- **F-28**: subprocess stderr on a *successful* vrc-get run (often
  OS-localized warning chatter) is returned as `warnings`, not `stderr`,
  so agents stop reading success as failure.

### Known (recorded, not fixed)
- **F-26**: vrc-get itself creates a minimal `Packages/vpm-manifest.json`
  on first use, so an add→remove round trip on a virgin project leaves
  that file behind (`hasVpmManifest` flips true). vrc-get's file, not
  ours; harmless, and `resolve` semantics depend on it existing.

## [2.4.0] - 2026-08-07

The editorless round: manage a VRChat project before Unity is even
running, and a status window worth looking at — in two languages.

### Added
- **VCC/VPM layer — two new tools that need NO running Unity Editor.**
  `vcc_project` lists every project the VRChat Creator Companion knows
  about (existence, Unity version, VPM manifest) and reads one project's
  locked packages plus legacy Assets-era folder flags — pure file reads,
  zero external dependencies. `vpm_manage` adds / removes / resolves /
  lists repositories / reports outdated packages through the open-source
  `vrc-get` CLI (`repos|search|outdated|add|remove|resolve|update_repos`);
  without vrc-get on PATH it fails with `VRC_GET_NOT_FOUND` and install
  instructions while `vcc_project` keeps working. Non-zero exits surface
  as `VRC_GET_FAILED` with the full command, output and stderr in detail.
  `vpm_manage` is locked under `UNITY_MCP_STREAM_MODE` like the other
  destructive tools. Tool surface: 13 → 15.
- **Japanese UI + docs.** The status window and its menus are localized
  (EN/JA, auto-detects the editor OS language, cycle button persists the
  choice via EditorPrefs); `README.ja.md` and `docs/INSTALL.ja.md` are
  full translations shipped in the release tree. Protocol errors and tool
  payloads intentionally stay English (machine/AI-facing; `csCode` remains
  the stable key per the F-9 ruling).
- **Status window redesign.** Larger state dot + headline with the plugin
  version; facts box now shows the project name, connected client NAMES
  (not just a count - `TcpHost.ClientNames`), eval engine, lease holder
  and the last real command with an age label
  (`Dispatcher.LastRequestMethod`, sys.* chatter excluded); setup helpers:
  copy a ready-to-paste MCP client config JSON, copy the health URL, open
  the discovery registry folder.

## [2.3.9] - 2026-08-07

External-AI contract review round: the public tree was reviewed by a
GPT-class model acting as a first-time AI client. Its confirmed findings
(several of its quoted lines turned out to be fabrications and were
discarded after source-grep) are all wording/contract fixes — no behavior
changes.

### Docs / contract wording
- `docs/PROTOCOL.md`: the `hello` frame table now includes the **required
  `client.token`** (the prose demanded it since v2.1 but the table omitted
  it — the exact trap that had killed `smoke-p1.mjs`, F-19); "one per
  Claude client" → any MCP host; `pong` id reuse stated in the envelope
  rules; HTTP preamble explicitly "health snapshot only, not an RPC
  transport".
- `README.md`: architecture header names the real npm package
  (`tunasync-unity-mcp`, not the internal `@tunasync/...` name); recipe
  paragraph says to paste the **fenced C# block** (not the whole markdown
  file) and that `args` is a variable in the source, not a tool parameter;
  source-install commands no longer break on a `cd server` working
  directory; `legacy-v1` references marked as development-repo lineage not
  present in the release tree; license section points at the MIT `LICENSE`
  file.
- `docs/INSTALL.md`: "one-step installs"/"only click, ever" made accurate
  (per-project consent); security model wording de-absolutized (bridge
  itself sends nothing vs. VRC SDK/npx network actions; same-user/admin
  processes and the tokenless health peek called out); new section **"Arming
  a real VRChat upload (no repo checkout needed)"** — VCC+npx users have no
  `tools/arm-vrc-upload.bat`, so the manual one-liner is documented.
- Tool descriptions: `execute_editor_command` says to pass the fenced C#
  code, not a recipe file; `vrc_upload` states that omitting `dry_run`
  selects the REAL path and that `confirm:true` means fresh approval of
  THIS upload, not a general work request.
- `armGate.ts` header comment: "one arm = at most one attempt" corrected to
  an armed attempt window with best-effort consumption bounded by the TTL.

## [2.3.8] - 2026-08-07

Multi-project / multi-client live round (F-19..F-21). The headline itself
passed: 2 editors + 3 simultaneous clients
(`clients:3` measured), project selectors fully disjoint, leases independent
per project and stealable across clients both ways, one editor frozen for
140 s leaves the other untouched. `PROJECT_AMBIGUOUS` and `AUTH_REQUIRED`
got their first live firings.

### Fixed
- **F-19: `tools/smoke-p1.mjs` could not run at all since v2.1 auth** — it
  read the registry token but never echoed it as `hello.client.token`, so
  every start died as `timeout waiting __welcome__` while the real cause
  (`AUTH_REQUIRED`) landed unobserved in the event bucket. Now sends the
  token and surfaces pre-welcome refusals with their error code.
- **F-21 (regression): `unity_health_check` reported a frozen editor as
  `status:"ok"`.** `sys.status` answers on the plugin's transport thread, so
  a blocked main thread still returns it and the connected-client fast path
  never consulted the `lastTickAgoMs` evidence it was already carrying
  (2.3.5 surfaced the same freeze as BUSY_MODAL). The verdict is now derived
  from `lastTickAgoMs` with the same 3000 ms threshold as the plugin's
  BUSY_MODAL watchdog: `status:"unresponsive"` + a detail line while the
  editor is stalled.
- **F-20: HTTP health peek answered and then reset the connection.** The
  one-shot HTTP branch closed the socket with unread request bytes in the
  receive buffer, so Windows sent RST and strict clients (node/fetch) saw
  `ECONNRESET` before parsing the 200 (11/14 repro on a process's first
  request; WinHTTP tolerated it). The plugin now flushes, sends FIN
  (`Shutdown(Send)`), and drains the rest of the request before closing.

## [2.3.7] - 2026-08-07

World-path live round (F-14..F-18; the
headline `vrc_upload {target:"world", dry_run:true}` itself passed).

### Added
- **F-14/F-15: eval auto-wrap.** `execute_editor_command` now accepts raw
  statement snippets: when the source does not define `class EditorCommand`,
  the plugin wraps it into the contract, hoists the caller's own top-level
  `using` lines, honors the recipe `// requires-using:` header, and prepends
  a standard editor using set (with `Debug` aliased to `UnityEngine.Debug`).
  When the body reads an `args` variable it never binds (many recipe files
  under-declare `params:` in their front matter — a full-corpus compile gate
  found 101 such bodies), the wrapper also stubs
  `var args = JObject.Parse("{}")` so the recipe runs and reports its own
  `"<field> required"` error instead of failing with CS0103.
  Responses carry `wrapped`; compile diagnostics are mapped back to the
  caller's input lines. This makes the recipe corpus and the docs-style
  top-level examples paste-runnable exactly as README promised
  (verified by a batchmode gate compiling every shipping recipe body
  through the real EvalWrap + csc pipeline).
- **F-18: world dry_run coverage 4 → 10 checks + info counts.** Added spawns,
  ReferenceCamera, RespawnHeightY (>= 0 warning), `scriptCompilationFailed`
  (error), BuildTarget and ColorSpace to `DryRunWorld`; `info` now carries
  audioListenerCount / canvasCount / eventSystemCount. An EventSystem
  *warning* was tried and immediately reverted to an info count: the live
  smoke fired it on a published, working world (73 Canvases, 0 EventSystems)
  — VRChat's client supplies UI input, so absence is normal (matches the
  legacy checker, which only ever reported `eventSystemCount`). Not covered
  (documented as such): lightmap state, layer anomalies, InternalErrorShader
  scans.

### Fixed
- **F-17: hand-built early-return errors now carry `server:{…}`.**
  `ARM_REQUIRED`, `CONFIRM_REQUIRED` and `STREAM_MODE_LOCKED` were the three
  error shapes built outside `fail()` and therefore missed the server
  identity block; all three now emit the same `{error, server}` JSON sibling
  shape as `fail()`.
- **F-18 (redirect wording)**: `vrc_preupload_check` / `vrc_world_upload`
  recipe redirects now name the real MCP parameter (`dry_run`, not the
  plugin-internal `dryRun`), state the dry-run coverage list, and repeat the
  arm-file rule for the real path.

### Docs
- **F-14**: tool description states the eval contract + auto-wrap; README
  recipe paragraph now describes the `params:`/`args` caveat;
  `VRC_UPLOAD_REALFIRE.md` Phase 1 example annotated (auto-wrap 2.3.7+).
- **F-16**: `INSTALL.md` gains an "Updating the server" section — MCP
  clients cache the tool list per session; reconnect after a server update
  or new parameters are rejected as input-validation errors even though the
  running server supports them.

## [2.3.6] - 2026-08-06

### Added
- **F-13 completion (final-report follow-up)**: every ERROR response from
  every tool now carries `server: {version, build, pid, startedAt}` in its
  JSON block — as a **sibling of `error`**, not inside `error.detail`, so no
  per-error detail shape is polluted (wording precision per the live
  verification, which confirmed the placement at 6 distinct construction
  sites). The moment you most need to know which server answered is when it
  errors (a `BUSY_MODAL` mid-stale-build-hunt). Health already had it on its
  status answers.

### Docs
- Tester's end-to-end verification
  report checked into the repo (13/13 findings closed, 13/13 tools
  live-verified, F-4 upgraded to live-confirmed — the "unreachable" call was
  wrong: with a fresh heartbeat the resolve path succeeds and the plugin
  watchdog answers with the F-4 payload; with a stale heartbeat the F-12
  server path answers. Non-deterministic but both diagnoses are correct.)

## [2.3.5] - 2026-08-06

### Added
- **F-13: `unity_health_check` identifies the server itself.** Every health
  answer (ok / unresponsive / no_unity / ambiguous / not_found) now carries
  `server: {version, build, pid, startedAt}` — `build` is the bundle
  timestamp stamped by esbuild (`"dev"` when running from src). Three
  same-day "tested a stale server process" incidents were only caught by
  hand-comparing node start time against the bundle mtime; now the response
  itself proves which build answered.

## [2.3.4] - 2026-08-06

### Changed
- Vocabulary alignment (live-retest follow-up, optional nit): when zero
  registry entries are alive but at least one is `unresponsive`,
  `unity_health_check` reports top-level **`status:"unresponsive"`** instead
  of `"no_unity"` — matching what every other tool says about the same
  editor at the same moment. `"no_unity"` is reserved for genuinely absent
  editors. Detail wording unchanged.

## [2.3.3] - 2026-08-06

### Fixed
- **F-12: a blocked editor no longer reads as "no running Unity Editor"** on
  every non-health tool. `resolveProject` used to filter to alive entries and
  fall through to `PROJECT_NOT_FOUND` (factually wrong, `retryable:false`,
  candidates lost) while `unity_health_check` told the truth. A matching
  entry whose pid is alive but whose heartbeat stalled now throws
  **`BUSY_MODAL`, `retryable:true`**, with
  `detail:{candidates[{...,reason:"unresponsive"}], heartbeatAgeMs}` and a
  "retry once the editor unblocks" message — shared by every tool that
  resolves a project. `unity_health_check` maps that case to
  `status:"unresponsive"` when it reaches resolve (mixed alive/blocked
  registries); the zero-alive early path keeps the F-11 wording.
- `PROJECT_NOT_FOUND` now always carries `detail.candidates` (all registry
  entries incl. dead ones with their reason) — the regression the live
  retest called out (candidates had been the strength of this error).

## [2.3.2] - 2026-08-06

Completion pass (server-side; plugin bumped for lockstep).

### Fixed
- **F-7 log id spaces**: `get_logs` ring entries now carry `pluginId` — the
  plugin-side LogCapture id, which is the id space eval-response `logs[]`
  use — alongside the server-ring `id` (the `since_id` key). The two spaces
  stay distinct on purpose (plugin ids reset on domain reload); they are now
  cross-referenceable and the tool description says which is which.
- Ring entries never carried a stack: the server read `stack` while the
  plugin serializes `firstStackLine`. Both are accepted now, and stack-regex
  filtering works on ring entries again.

### Added
- `test/smoke-f10-bundle.ts` (`npx tsx`): bundle-level E2E that runs the
  SHIPPED `build/index.js` over real stdio + TCP against the mock plugin and
  asserts the F-10 summarization — vitest covers `src/`, this covers the
  artifact.

### Changed
- Won't-fix, recorded: **F-9** compiler messages stay in the Unity editor's
  own UI language by design (`csCode` is the stable machine key; the human
  text is for whoever runs that editor). **F-4** `BUSY_MODAL` detail is
  unreachable in normal operation since the AssetImportWorker guard (kept as
  defense in depth).
- `docs/PROTOCOL.md`: `job.status` all-form documented as a bare array.

## [2.3.1] - 2026-08-06

Live-retest follow-ups (server-side only; plugin bumped for lockstep).

### Fixed
- **F-10: `job_status` summarization was dead in practice.** The summarizer
  only matched a `{jobs:[...]}` wrapper, but the real plugin answers
  job.status(all) with a **bare array** (`JobManager.AllRecords()`) — the
  wrapper existed only in the test mock, so 84/84 green never exercised the
  real shape. The summarizer now accepts both shapes; the mock's builtin
  job.status was corrected to the real bare-array shape and the regression
  test fixtures use it.

### Changed
- **F-11 wording**: a registry entry whose pid is alive but whose heartbeat
  stalled (blocked main thread / hung editor) is now flagged
  `reason:"unresponsive"` instead of `"stale"`, and `unity_health_check`'s
  no-Unity answer explains that the process is likely still listening and the
  call should be retried once the editor unblocks. (Found by blocking the
  main thread 150 s: classification was correct, the "no running Unity
  Editor" message was misleading.)

## [2.3.0] - 2026-08-06

Fixes for the 2026-08-06 live full-surface test
(live findings round, run on a real avatar project).

### Fixed
- **F-1 `scene_query` type filtering**: the documented `t:Component` syntax is
  now implemented (plugin-side), `*`/`?` name wildcards work, `type` matches
  short or full type names, and `query` is optional on the MCP surface — the
  live failure was the server *requiring* `query`, so type-only searches
  always ran a name-AND-type filter that matched nothing.
- **F-2 `session_lease` parameters**: `ttl_s` is now honored end-to-end
  (per-acquire/takeover TTL, clamped 5 s–1 h, activity-refresh keeps the
  custom TTL). `client_id` is removed from the tool schema instead of being
  silently ignored — lease identity is the connection session (its liveness
  backs disconnected-holder steal), and the plugin now answers a foreign
  `clientId` with INVALID_PARAMS explaining that contract.
- **F-6 `EVAL_RUNTIME_ERROR` log loss**: runtime-error responses now carry the
  logs captured before the throw in `error.detail.logs` (same entry shape as
  the success path), alongside the existing `unityStack`/`consoleErrors`.
- **F-3 docs**: eval level corrected to effective **C#10** (C#11 features are
  preview/CS8652 on Unity 2022.3's bundled Roslyn).

### Changed
- **F-4 `BUSY_MODAL` diagnosability**: the error now carries
  `detail: {pid, projectPath, projectName, batchMode, lastTickAgoMs}` and is
  `retryable:false` with an explicit hint when the answering process is
  batchmode (the stale-AssetImportWorker case that delayed the 2026-08-06
  incident diagnosis); transient editor stalls stay `retryable:true`.
- **F-5 `job_status` all-jobs listing** is summarized by default (identity +
  progress + `{code,message}` errors; no `result`/`logs` payloads — a single
  eval job carried ~180 log entries). `include_details:true` or `job_id`
  returns full records.
- **F-8** `ndmf_bake_run` description now states that bake output stays in
  `Assets/UnityMCP_Bakes/` and should be cleaned after validation runs.
- Deferred: F-7 (dual log id spaces — needs a design pass over ring vs eval
  scope ids), F-9 (locale-dependent compiler messages — `csCode` already
  carries the stable signal).
- Versions 2.3.0 in lockstep. Tests 80 → 84. Plugin compile-gated on a clean
  2022.3.22f1 batchmode project (0 CS errors).

## [2.2.0] - 2026-08-06

Operator-safety layer (server-side).

### Added
- **Human arm gate for real `vrc_upload`** (`src/armGate.ts`): a real upload
  now requires BOTH `confirm:true` (caller intent) and a human-created
  one-shot arm file (operator intent) — `tools/arm-vrc-upload.bat` /
  `disarm-vrc-upload.bat`, default
  `%LOCALAPPDATA%/UnityMCP/arm/vrc-upload.arm`, TTL 30 min
  (`UNITY_MCP_ARM_TTL_MIN`), consumed per attempt, `UNITY_MCP_ARM_FILE`
  override. Missing/stale arm → `[ARM_REQUIRED]`, nothing is submitted.
  `dry_run` is unaffected. Runbook: `docs/VRC_UPLOAD_REALFIRE.md`.
- **Streaming mode** (`src/streamMode.ts`, `UNITY_MCP_STREAM_MODE=1`): locks
  `execute_editor_command`, `ndmf_bake_run`, `vrc_upload` (incl. dry_run) and
  `session_lease{takeover}` with `[STREAM_MODE_LOCKED]`, and masks
  `<drive>:\Users\<name>` segments plus `UNITY_MCP_STREAM_MASK` custom terms
  in all tool output, error text and progress messages. Read/query tools stay
  available. Docs: `docs/STREAMING.md`.

### Changed
- `vrc_upload` tool description documents the double gate. Server + plugin
  versions 2.2.0 in lockstep (plugin code unchanged — version constant only).
  Tests 62 → 80 (arm gate, stream locks, masking units).
- Real `vrc_upload` no longer labeled experimental: the live publish path was
  verified the same day on a real avatar project
  (tester live report §1-14, pre-arm-gate session).

## [2.1.0] - 2026-08-06

Distribution hardening.

### Added
- First-run consent gate (per user x per project): the listener never
  starts for a user who has not agreed. GUI shows a one-time dialog;
  decision stored in `%LOCALAPPDATA%/UnityMCP/consent/<hash8>.json`;
  `UNITY_MCP_AUTOCONSENT=1` covers fleet/CI headless use. Menu + Status
  Window expose enable/disable.
- Same-user auth: per-editor-session 32-hex token published only via the
  user-ACL'd registry file; clients echo it as `hello.client.token`;
  mismatch -> `AUTH_REQUIRED` (constant-time compare). HTTP health stays
  tokenless.
- npm packaging for the server (`tunasync-unity-mcp`, bin + bundled
  recipe library, MIT).

### Fixed
- AssetImportWorker processes no longer run the bootstrap. Previously a
  worker (spawned by heavy imports, sharing the project's consent) would
  start its own listener and clobber the discovery registry entry, so
  clients connected into a process with no editor loop and saw endless
  BUSY_MODAL. Registry invariant now: one project = one entry, written by
  the MAIN editor only.

### Changed
- Distribution recipe set excludes owner-specific categories and
  parameterizes environment paths. Root LICENSE is MIT for the v2 tree
  (CC BY-NC lineage lives only on `legacy-v1`).

## [2.0.0] - 2026-08-05

Ground-up rewrite. Legacy 426-tool fork preserved on `legacy-v1`
(tag `v1-final`).

### Added
- Plugin-hosted TCP listener (port 47700+hash, discovery registry,
  multi-client, multi-project) — replaces the single :8080 WebSocket.
- Correlation ids + tombstones; reconnect state machine; BUSY_MODAL watchdog.
- Domain-reload ritual with persisted compile diagnostics
  (`sys.compile.status`) and same-port re-bind.
- Job manager (progress streaming, SessionState persistence,
  JOB_NOT_RESUMABLE determinism); NDMF bake and VRC upload as jobs.
- Out-of-proc Roslyn eval via Unity's bundled toolchain (C#10/11, errors-first
  line/col diagnostics, source-hash cache, zero bundled DLLs).
- Session write-lease (TTL 120 s, takeover, disconnected-holder steal).
- 13-tool MCP surface + 428-recipe library with `find_recipe` and
  `recipe://` resources.
- VPM/UPM package `com.tunasync.unity-mcp` with versionDefines-gated
  VRC SDK / NDMF integration; `tools/install-to-project.ps1` file: installer.
- `UnityMCP.disabled` kill switch (recovered from the 2026-06-15 deployed
  delta, now a first-class feature).

### Removed
- 413 thin wrapper tools (preserved as recipes).
- CodeDomCompiler fallback (the only CC BY-NC-derived file; license-clean).

### Fixed (vs v1)
- Compile-wait main-thread deadlock; ghost socket close; correlation-less
  response mixing; :8080 double-bind between MCP clients; fire-and-forget
  long operations with no completion signal.
