---
name: anim_transition_condition_add
old_tool: anim_transition_condition_add
request_type: animTransitionConditionAdd
description: "How to add a condition to an animator transition (AddCondition: mode, threshold, parameter)."
category: phase-13-anim
tags: [animator, transition, condition, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
transition.AddCondition(AnimatorConditionMode.If, 0f, "ParameterName");
Modes: If / IfNot (Bool, Trigger), Greater / Less (Float, Int), Equals / NotEqual (Int). The order is
mode, threshold, parameter. The parameter must exist in the controller. Then EditorUtility.SetDirty(controller)
and AssetDatabase.SaveAssetIfDirty(controller).
```
