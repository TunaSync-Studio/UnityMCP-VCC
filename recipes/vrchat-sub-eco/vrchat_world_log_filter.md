---
name: vrchat_world_log_filter
old_tool: vrchat_world_log_filter
request_type: vrchatWorldLogFilter
description: "Where the VRChat client writes its log, and what to look for after testing a world."
category: vrchat-sub-eco
tags: [vrchat, world, client, log, udon, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
%USERPROFILE%\AppData\LocalLow\VRChat\VRChat\output_log_<date>_<time>.txt, one file per start.
Search the newest one for "UdonBehaviour" and "Exception". The files contain names of users: show only the lines needed.
```
