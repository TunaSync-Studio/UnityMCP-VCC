---
name: vrchat_avatar_log_filter
old_tool: vrchat_avatar_log_filter
request_type: vrchatAvatarLogFilter
description: "Find the console messages of an avatar build."
category: vrchat-sub-eco
tags: [vrchat, avatar, build, log, ndmf, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
get_logs {level:"warning", regex:"avatar|ndmf|modular"} right after the build.
NDMF lists its problems per avatar: right-click the avatar > NDM Framework > Show NDMF Console.
```
