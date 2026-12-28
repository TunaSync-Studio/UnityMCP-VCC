---
name: ndmf_extension_list
old_tool: ndmf_extension_list
request_type: ndmfExtensionList
description: "NDMF extension contexts: services that build steps share, e.g. for editing animators."
category: ndmf-advanced
tags: [ndmf, plugin, extension, animator, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
NDMF has nadena.dev.ndmf.animator.AnimatorServicesContext and VirtualControllerContext: editable copies of the avatar's
animators, which keep paths right when objects are renamed or moved. In Configure():
  InPhase(BuildPhase.Transforming).WithRequiredExtension(typeof(AnimatorServicesContext),
      s => s.Run("My step", ctx => { var animators = ctx.Extension<AnimatorServicesContext>(); }));
```
