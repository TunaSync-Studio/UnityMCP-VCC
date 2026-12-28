---
name: unity_health_check
old_tool: unity_health_check
request_type: unityHealthCheck
description: "Is the editor there, which project and version is it, does it compile or play? A tool, not a recipe: unity_health_check."
category: diagnostics
tags: [unity, health, status, connection, redirect]
params: []
kind: redirect
sync: sync
requires: []
qa: clean
---
```text
Use the MCP tool unity_health_check. It answers with the versions of the server and the plugin, the project and port,
the editor's process id, and whether it compiles, plays, runs jobs or holds a lease.
```
