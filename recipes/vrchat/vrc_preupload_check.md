---
name: vrc_preupload_check
old_tool: vrc_preupload_check
request_type: vrcPreUploadCheck
description: "Check a VRChat world before uploading: descriptor, spawns, layers, blueprint id, thumbnail, AI usage. A tool now, not a recipe: vrc_upload with dry_run."
category: vrchat
tags: [vrchat, world, preupload, validation, check, redirect]
params: []
kind: redirect
sync: sync
requires: []
qa: clean
---
```text
Use the MCP tool vrc_upload {target:"world", dry_run:true} with the arguments of the upload you plan.
It checks: scene descriptor, spawns, reference camera, respawn height, number of PipelineManagers and blueprint id,
VRChat layers and collision matrix, audio listeners, compile errors, play mode, build target, color space, thumbnail and
AI usage. It counts Canvas and EventSystem objects; a world normally has no EventSystem.
Not covered: baked lighting, and materials whose shader is missing (material.shader.name is "Hidden/InternalErrorShader").
```
