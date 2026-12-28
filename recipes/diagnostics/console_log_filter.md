---
name: console_log_filter
old_tool: console_log_filter
request_type: consoleLogFilter
description: "Read the Unity console, filtered by level or text. A tool now, not a recipe: get_logs."
category: diagnostics
tags: [unity, console, log, error, filter, redirect]
params: []
kind: redirect
sync: sync
requires: []
qa: clean
---
```text
Use the MCP tool get_logs {level:"error", regex:"...", count:50}. With since_id it returns only what is new.
```
