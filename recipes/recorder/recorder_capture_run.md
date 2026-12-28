---
name: recorder_capture_run
old_tool: recorder_capture_run
request_type: recorderCaptureRun
description: "Stop a recording of Unity's Recorder package that was started by script, and ask whether it still runs."
category: recorder
tags: [unity, recorder, movie, video, capture, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
Start it as the note recorder_setup shows. Then, with execute_editor_command and allow_play_mode: true:
  var recorder = (UnityEditor.Recorder.RecorderController)AppDomain.CurrentDomain.GetData("mcp.recorder");
  return recorder?.IsRecording();                       // null: nothing was started since the last script reload
  recorder.StopRecording(); return "the file is written";
Stop it before you leave play mode. By hand: Window > General > Recorder > Recorder Window.
```
