---
name: deep_profiler_toggle
old_tool: deep_profiler_toggle
request_type: deepProfilerCapture
description: "Turn the Profiler's Deep Profile on or off by script."
category: profiler
tags: [profiler, deep-profile, performance, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
UnityEditorInternal.ProfilerDriver.deepProfiling = true; EditorUtility.RequestScriptReload(); return "reloading";
It measures every method call and makes the editor much slower. Set it to false the same way afterwards.
```
