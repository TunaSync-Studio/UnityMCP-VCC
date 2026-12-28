---
name: unity_console_clear
old_tool: unity_console_clear
request_type: unityConsoleClear
description: "Clear the Unity console. A tool now, not a recipe: get_logs with clear."
category: editor
tags: [unity, console, log, clear, redirect]
params: []
kind: redirect
sync: sync
requires: []
qa: clean
---
```text
Use the MCP tool get_logs {clear:true}. It clears the console window and the messages the tool has kept.
```
