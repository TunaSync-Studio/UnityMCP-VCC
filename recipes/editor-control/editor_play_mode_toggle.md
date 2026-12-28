---
name: editor_play_mode_toggle
old_tool: editor_play_mode_toggle
request_type: editorPlayModeToggle
description: "Enter or leave play mode (start, stop), or ask whether it is running. How to test a VRChat world in play mode with ClientSim: press a button, sit on a chair, move the player."
category: editor-control
tags: [unity, play, stop, playmode, clientsim, test, world, redirect]
params: []
kind: redirect
sync: sync
requires: []
qa: clean
---
```text
Use execute_editor_command:
  EditorApplication.EnterPlaymode(); return "starting";
  EditorApplication.ExitPlaymode(); return "stopping";     (pass allow_play_mode:true)
  return EditorApplication.isPlaying;                      (pass allow_play_mode:true)
Then unity_health_check {wait:"compile_idle"}: it waits until the change is over. Save the scene first; what is changed in
the scene during play mode is lost when it ends.

A VRChat world runs in ClientSim, with a player of its own. All of this with allow_play_mode:true. Its menu opens first and
asks to accept a warning:
  var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("VRC.SDK3.ClientSim.ClientSimMenu")).First(t => t != null);
  foreach (Component menu in Resources.FindObjectsOfTypeAll(type)) if (menu.gameObject.scene.IsValid()) type.GetMethod("WarningAccepted").Invoke(menu, null);
Press a button or sit on a chair, wait, and look at what has changed:
  GameObject.Find("Button").GetComponent<VRC.Udon.UdonBehaviour>().SendCustomEvent("_interact"); await Task.Delay(500);
  var me = VRC.SDKBase.Networking.LocalPlayer; return me.GetPosition();      (me.TeleportTo(position, rotation) moves it)
```
