---
name: vrc_world_upload
old_tool: vrc_world_upload
request_type: vrcWorldUpload
description: "Upload a VRChat world, or check it without uploading. A tool now, not a recipe: vrc_upload."
category: vrchat
tags: [vrchat, world, upload, publish, redirect]
params: []
kind: redirect
sync: sync
requires: []
qa: clean
---
```text
Check with vrc_upload {target:"world", dry_run:true}, then upload with {target:"world", confirm:true}.
A new world also needs object_name, thumbnail_path and ai_usage: ask the user, never choose it yourself.
A real upload needs the permission of a person. The dry run says under 'permission' what that is on this PC: a button in
Tools > TunaSync Unity MCP > Creator Console, or the user's own words in the chat with the dry run's ticket.
AI agents must never create the files behind that.
```
