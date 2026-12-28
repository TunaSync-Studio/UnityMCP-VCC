---
name: misc_tag_list_export
old_tool: misc_tag_list_export
request_type: miscTagListExport
description: "List the project's tags."
category: phase-13-misc
tags: [project, tag, list]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
try { return new { success = true, tags = UnityEditorInternal.InternalEditorUtility.tags }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
