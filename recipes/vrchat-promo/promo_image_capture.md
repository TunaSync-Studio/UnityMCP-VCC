---
name: promo_image_capture
old_tool: promo_image_capture
request_type: promoImageCapture
description: "How to take a picture of an avatar or a world: from a position looking at a point, of an object, or with a camera of the scene."
category: vrchat-promo
tags: [promo, picture, screenshot, capture, camera, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
The tool camera_capture {position:[x, y, z], look_at:[x, y, z], width:1920, height:1080} takes it from any point of the scene,
{view:"scene", focus_target:"<object>"} frames an object, {view:"camera", target:"<camera>"} uses a camera you have placed,
{view:"game"} the game camera. vrc_avatar_thumbnail makes a portrait.
```
