---
name: udonsharp_compile
old_tool: udonsharp_compile
request_type: udonSharpCompile
description: "Compile all UdonSharp programs now and wait for it. Returns the errors with file and line."
category: vrchat-world
tags: [vrchat, world, udonsharp, compile, error]
params: []
kind: recipe
sync: sync
requires: [vrcsdk]
qa: clean
---
```csharp
Type FindType(string fullName) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).FirstOrDefault(x => x != null);
var compiler = FindType("UdonSharp.Compiler.UdonSharpCompilerV1");
var programType = FindType("UdonSharp.UdonSharpProgramAsset");
if (compiler == null || programType == null) return new { success = false, error = "UdonSharp is not in this project (it comes with the VRChat Worlds SDK)" };
if (EditorUtility.scriptCompilationFailed) return new { success = false, error = "the project has C# compile errors; UdonSharp compiles only after they are fixed" };
AssetDatabase.Refresh();
if (EditorApplication.isCompiling) return new { success = false, error = "scripts have changed and Unity compiles them first; run this again" };

// Some problems stop UdonSharp before it compiles; it only writes them to the console.
var logged = new List<string>(); Application.LogCallback listen = (text, stack, kind) => { if (kind != LogType.Log && kind != LogType.Warning) lock (logged) logged.Add(text); };
Application.logMessageReceivedThreaded += listen;
try { compiler.GetMethod("CompileSync", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { null }); } finally { Application.logMessageReceivedThreaded -= listen; }

var diagnostics = new List<object>();
const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
var cacheType = FindType("UdonSharp.UdonSharpEditorCache");
var cache = cacheType?.GetProperty("Instance", any)?.GetValue(null);
if (cache != null && cacheType.GetProperty("LastCompileDiagnostics", any)?.GetValue(cache) is Array found)
{
    foreach (var d in found)
    {
        object Get(string field) => d.GetType().GetField(field, any)?.GetValue(d);
        diagnostics.Add(new { severity = Get("severity")?.ToString(), file = Get("file"), line = (int)(Get("line") ?? 0) + 1, message = Get("message") });
    }
}
bool failed = (bool)programType.GetMethod("AnyUdonSharpScriptHasError", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);
int programs = ((Array)programType.GetMethod("GetAllUdonSharpPrograms", BindingFlags.Public | BindingFlags.Static).Invoke(null, null)).Length;
return new { success = !failed && logged.Count == 0, programs, diagnostics, errors = logged.Distinct().Take(20).ToArray() };
```
