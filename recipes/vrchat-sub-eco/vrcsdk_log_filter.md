---
name: vrcsdk_log_filter
old_tool: vrcsdk_log_filter
request_type: vrcsdkLogFilter
description: "Find the console messages of the VRChat SDK and of Udon."
category: vrchat-sub-eco
tags: [vrchat, sdk, udon, log, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
get_logs {level:"warning", regex:"VRC|Udon"}.
```
