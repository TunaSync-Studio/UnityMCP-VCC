---
name: retarget_setup
old_tool: retarget_setup
request_type: retargetSetup
description: "How to play an animation on another humanoid: rig type Humanoid and clips made of muscle curves."
category: animation-rigging
tags: [animation, retarget, humanoid, rig, avatar, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
Both models need the rig type Humanoid (import settings > Rig, or by script):
  var mi = (ModelImporter)AssetImporter.GetAtPath(path); mi.animationType = ModelImporterAnimationType.Human; mi.SaveAndReimport();
Try it on a copy of the model: changing the rig of a finished avatar can break what refers to it.
A clip of muscle curves (clip.humanMotion is true) plays on every humanoid. A clip that moves Transforms by path is bound to
the bone names of its own model.
```
