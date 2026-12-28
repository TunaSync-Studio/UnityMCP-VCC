---
name: ndmf_bake_run
old_tool: ndmf_bake_run
request_type: ndmfBakeRun
description: "Bake an avatar (NDMF, Modular Avatar) into a prefab and leave the avatar in the scene as it is. A tool in v2, not a recipe."
category: avatar-ndmf
tags: [vrchat, avatar, ndmf, bake, ma, vrcsdk, redirect]
params:
  - {name: avatar, type: string, required: true, desc: "Avatar object path or prefab asset path"}
kind: redirect
sync: sync
requires: []
qa: clean
---
```text
Superseded in v2. Use the MCP tool: ndmf_bake_run {avatar:"<object path or prefab path>"}.
It bakes a copy into a prefab. Do not call AvatarProcessor.ProcessAvatar on the avatar in the
scene: that changes the original.
```
