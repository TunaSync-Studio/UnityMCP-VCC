---
name: session_lock_check
old_tool: session_lock_check
request_type: sessionLockCheck
description: "Who may write to the editor when several AI sessions share it: show, take or give back the write lease. A tool now, not a recipe: session_lease."
category: concurrency
tags: [session, lease, lock, parallel, redirect]
params: []
kind: redirect
sync: sync
requires: []
qa: clean
---
```text
Use the MCP tool session_lease {action:"status"} (also acquire, release, takeover).
Calls that write take the lease by themselves. A second session gets LEASE_HELD as long as the first one is alive.
```
