---
name: anim_state_machine_merge
old_tool: anim_state_machine_merge
request_type: animStateMachineMerge
description: "How to combine two animator controllers: Modular Avatar's Merge Animator, or by script."
category: phase-13-anim
tags: [animator, controller, state-machine, merge, modular-avatar, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
Unity has no call that merges two state machines.
Avatars: Modular Avatar's Merge Animator adds a controller's layers at build time, without editing the original.
By script: AnimatorController.AddLayer, AnimatorStateMachine.AddState, AnimatorState.AddTransition, and add the
parameters of the second controller first.
```
