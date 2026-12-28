---
name: promo_image_export_for_booth
old_tool: promo_image_export_for_booth
request_type: promoImageExportForBooth
description: "Pictures for a BOOTH product page, taken in Unity."
category: vrchat-promo
tags: [promo, picture, booth, shop, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
BOOTH's lists cut the first picture, the cover, to a square, so make that one square:
  camera_capture {view:"camera", target:"<camera>", width:1500, height:1500}
The others can have another shape. Show what the product contains, and follow the terms of other creators' items that can
be seen in it.
```
