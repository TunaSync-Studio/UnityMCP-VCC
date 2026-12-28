---
name: recorder_setup
old_tool: recorder_setup
request_type: recorderSetup
description: "Code that records the game to a movie with Unity's Recorder package, started by script in play mode."
category: recorder
tags: [unity, recorder, movie, video, capture, playmode, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
Needs the package com.unity.recorder and play mode; run it with execute_editor_command and allow_play_mode: true.
using UnityEditor.Recorder; using UnityEditor.Recorder.Input;
var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();    // MP4 by default
movie.name = "Movie"; movie.Enabled = true; movie.OutputFile = "Recordings/movie";    // .mp4 is added; below the project folder
movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
settings.AddRecorderSettings(movie); settings.SetRecordModeToManual(); settings.FrameRate = 30;
var recorder = new RecorderController(settings); recorder.PrepareRecording();
AppDomain.CurrentDomain.SetData("mcp.recorder", recorder);               // so that the next call can stop it
return recorder.StartRecording();
Stop it with the note recorder_capture_run. In VRChat itself record with the camera of the client, not with this package.
```
