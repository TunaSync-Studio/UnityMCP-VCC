---
name: vrc_avatar_upload
old_tool: vrc_avatar_upload
request_type: vrcAvatarUpload
description: "Upload a VRChat avatar, or check it without uploading. A tool now, not a recipe: vrc_upload."
category: vrchat-avatar
tags: [vrchat, avatar, upload, publish, redirect]
params: []
kind: redirect
sync: sync
requires: []
qa: clean
---
```text
Check with vrc_upload {target:"avatar", object_name:"<avatar>", dry_run:true}, then upload with confirm:true.
A new avatar also needs thumbnail_path (vrc_avatar_thumbnail makes one).
A real upload needs the permission of a person. The dry run says under 'permission' what that is on this PC: a button in
Tools > TunaSync Unity MCP > Creator Console, or the user's own words in the chat with the dry run's ticket.
AI agents must never create the files behind that.
```
