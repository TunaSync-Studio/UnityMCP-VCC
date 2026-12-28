---
name: ndmf_build_context_inspect
old_tool: ndmf_build_context_inspect
request_type: ndmfBuildContextInspect
description: "What an NDMF build step gets to work with (BuildContext), and how to look at the result of a build."
category: ndmf-advanced
tags: [vrchat, ndmf, build, context, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
A BuildContext exists only while NDMF builds an avatar. A step gets it as ctx:
  ctx.AvatarRootObject, ctx.AvatarRootTransform   the copy that is being built, never the avatar in the scene
  ctx.AvatarDescriptor                            its VRChat descriptor
  ctx.AssetSaver                                  keeps assets that the step makes, e.g. a new mesh
  ctx.Extension<T>()                              shared services, see the note ndmf_extension_list
From outside: the tool ndmf_bake_run builds a copy into a prefab that you can look at, the recipe ndmf_pass_inspect lists the
steps in their order, and Tools > NDM Framework > Show NDMF Console shows the messages of the last build.
```
