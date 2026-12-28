---
name: vrc_f_b_t_calibration
old_tool: vrc_f_b_t_calibration
request_type: vrcFBTCalibration
description: "Full body tracking is calibrated in VRChat, not in Unity; what the avatar needs for it."
category: vrchat-ik
tags: [vrchat, full-body, tracking, fbt, humanoid, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
The calibration happens in the VRChat client with the trackers on. In the project the avatar needs the rig type Humanoid with
hips, spine, chest, upper and lower legs and feet mapped (toes are optional) and a view position between the eyes.
Look at the mapping in the model's import settings (Rig > Configure).
```
