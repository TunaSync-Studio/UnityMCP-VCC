---
name: profiler_capture
old_tool: profiler_capture
request_type: profilerCapture
description: "Save what the Profiler has recorded so far to a .raw file. To record: UnityEditorInternal.ProfilerDriver.enabled = true, for the editor itself also profileEditor = true, and enabled = false after a second at most. Unity then reads all of it before it answers again: 4 s of an idle editor kept it busy for more than a minute."
category: diagnostics
tags: [unity, profiler, capture]
params:
  - {name: outputPath, type: string, required: false, desc: "Default Temp/mcp-profiler.raw in the project folder"}
  - {name: overwrite, type: boolean, required: false, desc: "Replace an existing file; default false"}
kind: recipe
sync: sync
requires: []
qa: review
---
```csharp
// requires-using: UnityEditorInternal

string outputPath = Path.GetFullPath((string)args["outputPath"] ?? "Temp/mcp-profiler.raw"); bool isDefault = args["outputPath"] == null;
if (ProfilerDriver.firstFrameIndex < 0) return new { success = false, error = "the Profiler has not recorded anything" };
if (File.Exists(outputPath) && !isDefault && !((bool?)args["overwrite"] ?? false)) return new { success = false, error = outputPath + " exists already; give another name or overwrite: true" };
Directory.CreateDirectory(Path.GetDirectoryName(outputPath)); if (File.Exists(outputPath)) File.Delete(outputPath);
ProfilerDriver.SaveProfile(outputPath);
bool ok = File.Exists(outputPath);
return new { success = ok, error = ok ? null : "Unity wrote no file", outputPath, frames = ProfilerDriver.lastFrameIndex - ProfilerDriver.firstFrameIndex + 1, sizeKB = ok ? new FileInfo(outputPath).Length / 1024 : 0 };
```
