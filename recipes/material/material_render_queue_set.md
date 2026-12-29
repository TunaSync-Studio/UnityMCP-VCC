---
name: material_render_queue_set
old_tool: material_render_queue_set
request_type: materialRenderQueueSet
description: "Set the render queue of a material."
category: material
tags: [material, render-queue, sorting, transparent]
params:
  - {name: materialPath, type: string, required: true, desc: "Asset path of the material"}
  - {name: renderQueue, type: integer, required: false, desc: "0 to 5000, or -1 for the shader default. Omit for 2000 (opaque). 3000 = transparent"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
try
{
    string materialPath = (string)args["materialPath"];
    if (string.IsNullOrEmpty(materialPath)) return new { success = false, error = "materialPath required" };
    int queue = 2000;
    string value = args["renderQueue"]?.ToString();
    if (!string.IsNullOrWhiteSpace(value) && (!int.TryParse(value, out queue) || queue < -1 || queue > 5000))
        return new { success = false, error = "Use a whole number from 0 to 5000 for renderQueue, or -1 for the shader default." };
    var mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
    if (mat == null) return new { success = false, error = "material not found" };
    Undo.RecordObject(mat, "MCP render queue");
    mat.renderQueue = queue;
    EditorUtility.SetDirty(mat); AssetDatabase.SaveAssetIfDirty(mat);
    return new { success = true, materialPath, renderQueue = queue };
}
catch (Exception e) { return new { success = false, error = e.Message }; }
```
