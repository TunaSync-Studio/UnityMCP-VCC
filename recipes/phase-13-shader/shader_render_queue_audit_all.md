---
name: shader_render_queue_audit_all
old_tool: shader_render_queue_audit_all
request_type: shaderRenderQueueAuditAll
description: "Count materials per render queue, in the whole project or in one folder."
category: phase-13-shader
tags: [material, shader, render-queue, audit]
params:
  - {name: folder, type: string, required: false, desc: "e.g. Assets/Materials; default: the whole project"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string folder = ((string)args["folder"])?.TrimEnd('/');
if (folder != null && !AssetDatabase.IsValidFolder(folder)) return new { success = false, error = "folder: there is no folder '" + folder + "'" };
var materials = AssetDatabase.FindAssets("t:Material", folder != null ? new[] { folder } : null)
    .Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g))).Where(m => m != null).ToList();
return new { success = true, total = materials.Count, queues = materials.GroupBy(m => m.renderQueue).OrderBy(q => q.Key).Select(q => new { queue = q.Key, count = q.Count(), example = AssetDatabase.GetAssetPath(q.First()) }).ToArray() };
```
