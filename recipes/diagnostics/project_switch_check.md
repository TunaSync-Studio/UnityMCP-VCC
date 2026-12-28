---
name: project_switch_check
old_tool: project_switch_check
request_type: projectSwitchCheck
description: "Check which Unity project is connected. A tool now, not a recipe: unity_health_check."
category: diagnostics
tags: [unity, project, switch, redirect]
params: []
kind: redirect
sync: sync
requires: []
qa: clean
---
```text
Use the MCP tool unity_health_check: it names the project. When several editors are open, pass project to every call.
```
