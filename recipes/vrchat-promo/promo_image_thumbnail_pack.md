---
name: promo_image_thumbnail_pack
old_tool: promo_image_thumbnail_pack
request_type: promoImageThumbnailPack
description: "Five standard pictures of an avatar: front, three-quarter, side, back, detail."
category: vrchat-promo
tags: [promo, picture, avatar, views, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
scene_query {type:"VRCAvatarDescriptor", bounds:true} says where the avatar stands and how tall it is. Then call
camera_capture {position, look_at, output_path} from points around it at chest height: 0, 45, 90 and 180 degrees, then a
close-up. Keep the distance, fov and the light.
```
