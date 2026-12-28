---
name: shader_graph_inspect
old_tool: shader_graph_inspect
request_type: shaderGraphInspect
description: "List all .shadergraph and .shadersubgraph files of the project and its packages with their size, up to 500."
category: shader-vfx
tags: [unity, shadergraph]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

var all = AssetDatabase.GetAllAssetPaths().Where(p => p.EndsWith(".shadergraph", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".shadersubgraph", StringComparison.OrdinalIgnoreCase)).OrderBy(p => p).ToList();
long KB(string p) { var f = FileUtil.GetPhysicalPath(p); return File.Exists(f) ? new FileInfo(f).Length / 1024 : 0; }
return new { success = true, count = all.Count, truncated = all.Count > 500, graphs = all.Take(500).Select(p => new { path = p, subGraph = p.EndsWith("subgraph", StringComparison.OrdinalIgnoreCase), sizeKB = KB(p) }).ToArray() };
```
