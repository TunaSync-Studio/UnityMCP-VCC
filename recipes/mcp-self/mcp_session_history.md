---
name: mcp_session_history
old_tool: mcp_session_history
request_type: mcpSessionHistory
description: "Which AI session may write to this editor at the moment. A tool now, not a recipe: session_lease."
category: mcp-self
tags: [session, lease, history, redirect]
params: []
kind: redirect
sync: sync
requires: []
qa: clean
---
```text
Use the MCP tool session_lease {action:"status"}: it names the session that holds the write lease.
What a session did is not recorded. get_logs shows what was written to the console.
```
