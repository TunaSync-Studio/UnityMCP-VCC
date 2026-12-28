---
name: dependency_cycle_detect
old_tool: dependency_cycle_detect
request_type: dependencyCycleDetect
description: "How to find assets that need each other in a circle."
category: audit
tags: [asset, dependency, cycle, circular, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
AssetDatabase.GetDependencies(path, true) lists everything an asset needs. Two assets a and b form a circle when
GetDependencies(a, true) contains b and GetDependencies(b, true) contains a. Look at one folder at a time: on a
whole project this is slow. Circles between assembly definitions are an error that Unity writes to the console.
```
