---
name: vrc_event_timing
old_tool: vrc_event_timing
request_type: vrcEventTiming
description: "List the values of EventTiming in the installed SDK and how to use them: at which point of a frame a delayed Udon event runs."
category: vrchat-sdk-3-10
tags: [vrchat, udon, eventtiming]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var type = T("VRC.Udon.Common.Enums.EventTiming");
if (type == null) return new { success = false, error = "the VRChat Worlds SDK is not in this project" };
return new { success = true, values = Enum.GetNames(type), use = new[] { "SendCustomEventDelayedFrames(nameof(Step), 1, EventTiming.LateUpdate);", "SendCustomEventDelayedSeconds(nameof(Step), 0.5f, EventTiming.PostLateUpdate);" }, note = "It is the last argument of each call, not a setting of the UdonBehaviour. Bones and tracking data of players are final only in PostLateUpdate. Needs: using VRC.Udon.Common.Enums;" };
```
