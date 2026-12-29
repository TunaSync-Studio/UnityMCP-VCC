---
name: unity_test_run
old_tool: unity_test_run
request_type: unityTestRun
description: "Run the project's tests in edit mode or play mode, all of them or a choice, and read the result: numbers, and name and message of every failed test. Start with run, then call result until it is finished. Play mode tests do not work in a project with the VRChat Worlds SDK."
category: testing
tags: [unity, test, test-runner]
params:
  - {name: action, type: string, required: false, desc: "enum: run|result - default run"}
  - {name: mode, type: string, required: false, desc: "enum: edit|play - default edit"}
  - {name: testNames, type: array, required: false, desc: "Full names of tests, like MyTests.PlayerTests.Jumps"}
  - {name: assemblyNames, type: array, required: false, desc: "Test assemblies without .dll"}
  - {name: categoryNames, type: array, required: false, desc: "Categories given with [Category]"}
  - {name: groupNames, type: array, required: false, desc: "Regular expressions for full names, like ^MyTests"}
kind: recipe
sync: sync
requires: [test-framework]
qa: clean
---
```csharp
// requires-using: System.Xml, UnityEditor.TestTools.TestRunner.Api, Newtonsoft.Json.Linq
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
const string file = "Temp/unity-mcp-test-results.xml", mark = "Unity MCP test results";
string Option(string key, string fallback) => string.IsNullOrWhiteSpace((string)args[key]) ? fallback : (string)args[key];
string action = Option("action", "run"), mode = Option("mode", "edit");
// The Test Runner treats an absent or empty filter as "all".
if (action == "run") foreach (string key in new[] { "testNames", "assemblyNames", "categoryNames", "groupNames" })
{
    var value = args[key];
    if (value == null || value.Type == JTokenType.Null || (value.Type == JTokenType.String && string.IsNullOrWhiteSpace((string)value))) continue;
    if (!(value is JArray values) || values.Any(v => v.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)v)))
        return new { success = false, error = key + " must be a list of nonblank names. Omit it for no filter." };
    if (key == "groupNames") foreach (string pattern in values)
        try { new System.Text.RegularExpressions.Regex(pattern); }
        catch (ArgumentException) { return new { success = false, error = "groupNames needs valid regular expressions." }; }
}
string[] List(string key) => args[key] is JArray values && values.Count > 0 ? values.Select(x => (string)x).ToArray() : null;
var saverType = T("UnityEditor.TestTools.TestRunner.CommandLineTest.ResultsSavingCallbacks"); // the test framework's own, writes the result file
if (saverType == null) return new { success = false, error = "this version of the Test Framework keeps its results in another way; use Window > General > Test Runner" };
var saver = Resources.FindObjectsOfTypeAll(saverType).Cast<ScriptableObject>().FirstOrDefault(s => s.name == mark);
void Listen() { var api = ScriptableObject.CreateInstance<TestRunnerApi>(); api.UnregisterCallbacks((ICallbacks)saver); api.RegisterCallbacks((ICallbacks)saver); }
if (action == "run")
{
    if (mode != "edit" && mode != "play") return new { success = false, error = "mode: edit or play" };
    if (EditorApplication.isPlayingOrWillChangePlaymode) return new { success = false, error = "leave play mode first" };
    if (mode == "play" && T("VRC.Core.UnityEventFilter") != null) return new { success = false, error = "play mode tests never end in this project: when play mode starts, the VRChat Worlds SDK removes the events with which Unity's test runner reports. Use edit mode tests, or a project without the Worlds SDK" };
    var unsaved = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s => s.isDirty && !s.isSubScene).Select(s => s.name == "" ? "Untitled" : s.name).ToArray();
    if (unsaved.Length > 0) return new { success = false, error = "save the open scenes first, or Unity stops with a question", unsaved };
    File.Delete(file);
    if (saver == null) { saver = ScriptableObject.CreateInstance(saverType); saver.name = mark; saver.hideFlags = HideFlags.HideAndDontSave; }
    saverType.GetField("m_ResultFilePath").SetValue(saver, file); Listen(); SessionState.SetString(mark, mode); SessionState.SetFloat(mark, (float)EditorApplication.timeSinceStartup);
    ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter { testMode = mode == "play" ? TestMode.PlayMode : TestMode.EditMode, testNames = List("testNames"), assemblyNames = List("assemblyNames"), categoryNames = List("categoryNames"), groupNames = List("groupNames") }));
    return new { success = true, started = true, mode, next = "call this again with action: result" + (mode == "play" ? " and allow_play_mode: true, at once: entering play mode drops the listener, and result puts it back" : "") };
}
if (action != "result") return new { success = false, error = "action: run or result" };
string ran = SessionState.GetString(mark, ""); if (ran == "" || saver == null) return new { success = false, error = "no test run was started here: call it with action: run" };
if (!File.Exists(file))
{
    Listen(); double since = EditorApplication.timeSinceStartup - SessionState.GetFloat(mark, 0f);
    bool lost = ran == "play" && since > 60 && !EditorApplication.isPlayingOrWillChangePlaymode;
    return new { success = !lost, finished = false, seconds = Math.Round(since), error = lost ? "the play mode run seems to be over and nobody listened when it ended: look at Window > General > Test Runner, or run it again and call result at once" : null };
}
var xml = new XmlDocument(); xml.Load(file); string Attr(XmlNode n, string a) => n.Attributes[a]?.Value; var run = xml.DocumentElement;
var failed = xml.SelectNodes("//test-case[@result='Failed']").Cast<XmlNode>().Select(n => new { test = Attr(n, "fullname"), message = n.SelectSingleNode("failure/message")?.InnerText.Trim(), at = n.SelectSingleNode("failure/stack-trace")?.InnerText.Trim().Split('\n')[0] }).ToArray();
return new { success = true, finished = true, mode = ran, allPassed = Attr(run, "result")?.StartsWith("Passed") ?? false, total = Attr(run, "total"), passed = Attr(run, "passed"), failed = Attr(run, "failed"), skipped = Attr(run, "skipped"), seconds = Attr(run, "duration"), failures = failed.Take(50).ToArray() };
```
