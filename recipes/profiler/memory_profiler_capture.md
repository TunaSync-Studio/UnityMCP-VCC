---
name: memory_profiler_capture
old_tool: memory_profiler_capture
request_type: memoryProfilerCapture
description: "Write a snapshot of the editor's memory to a .snap file, which the Memory Profiler package can open. Start with capture, then call result. A snapshot is large, from a few hundred megabytes to more than one gigabyte, and stays on the disk until somebody deletes it."
category: profiler
tags: [unity, memory, profiler, snapshot]
params:
  - {name: action, type: string, required: false, desc: "enum: capture|result - default capture"}
  - {name: outputPath, type: string, required: false, desc: "New .snap file; default in the folder MemoryCaptures of the project, where the package looks"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string action = (string)args["action"] ?? "capture"; const string mark = "MCP memory snapshot"; double Megabytes(long bytes) => Math.Round(bytes / 1048576.0, 1);
if (action == "result")
{
    var saved = SessionState.GetString(mark, "").Split('|'); if (saved.Length != 2) return new { success = false, error = "no snapshot was started here: call it with action: capture" };
    bool failed = saved[0] == "failed", finished = saved[0] == "done"; return new { success = !failed, finished, path = saved[1], megabytes = finished && File.Exists(saved[1]) ? Megabytes(new FileInfo(saved[1]).Length) : (double?)null, error = failed ? "Unity could not write the snapshot" : null };
}
if (action != "capture") return new { success = false, error = "action: capture or result" };
string path = (string)args["outputPath"] ?? "MemoryCaptures/editor " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".snap"; if (!path.EndsWith(".snap") || File.Exists(path)) return new { success = false, error = "outputPath must be a new .snap file: " + path };
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))); SessionState.SetString(mark, "running|" + path);
Unity.Profiling.Memory.MemoryProfiler.TakeSnapshot(path, (file, ok) => SessionState.SetString(mark, (ok ? "done|" : "failed|") + path));
return new { success = true, started = true, path, inUseMegabytes = Megabytes(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()), reservedMegabytes = Megabytes(UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong()), next = "call this again with action: result" };
```
