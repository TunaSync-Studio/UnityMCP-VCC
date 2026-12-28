---
name: shader_compile_audit
old_tool: shader_compile_audit
request_type: shaderCompileAudit
description: "Find the shaders of a folder that have errors, with file and line. Every pass is compiled once for the current build target, in the variant Unity uses when no keyword is switched on; an error in another variant shows only when Unity has met it."
category: shader
tags: [unity, shader, compile, error, warning, audit]
params:
  - {name: folder, type: string, required: false, desc: "Default Assets. Packages = every installed package, Packages/<name> = one of them"}
  - {name: warnings, type: boolean, required: false, desc: "Also list warnings; default false"}
  - {name: seconds, type: number, required: false, desc: "Stop compiling after this time, default 20; big shaders take seconds each. 0 = only what Unity knows already"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Rendering
string folder = ((string)args["folder"] ?? "Assets").TrimEnd('/'); bool warnings = (bool?)args["warnings"] ?? false; double seconds = (double?)args["seconds"] ?? 20; if (folder != "Packages" && !AssetDatabase.IsValidFolder(folder)) return new { success = false, error = "folder: there is no folder '" + folder + "'" };
var target = EditorUserBuildSettings.activeBuildTarget; var platform = target == BuildTarget.Android ? ShaderCompilerPlatform.GLES3x : target == BuildTarget.iOS || target == BuildTarget.StandaloneOSX ? ShaderCompilerPlatform.Metal : ShaderCompilerPlatform.D3D;
var stages = new[] { ShaderType.Vertex, ShaderType.Fragment, ShaderType.Geometry, ShaderType.Hull, ShaderType.Domain }; var watch = System.Diagnostics.Stopwatch.StartNew(); bool Late() => watch.Elapsed.TotalSeconds >= seconds;
// The first keyword of every set that has no empty entry: without it the variant does not exist, and compiling it reports errors that nobody will ever meet.
string[] Keywords(string source) => System.Text.RegularExpressions.Regex.Matches(source ?? "", @"^[ \t]*#[ \t]*pragma[ \t]+(multi_compile|shader_feature)(\w*)([^\r\n/]*)", System.Text.RegularExpressions.RegexOptions.Multiline).Cast<System.Text.RegularExpressions.Match>().Select(m =>
{
    string kind = m.Groups[2].Value; var set = m.Groups[3].Value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
    if (set.Length == 0) return kind.StartsWith("_fwdbase") ? "DIRECTIONAL" : kind.StartsWith("_fwdadd") || kind == "_lightpass" ? "POINT" : kind == "_shadowcaster" ? "SHADOWS_DEPTH" : null;
    return set.Any(k => k.Trim('_') == "") || (set.Length == 1 && m.Groups[1].Value == "shader_feature") ? null : set[0];
}).Where(k => k != null).Distinct().ToArray();
// HasShaderStage says yes for a geometry, hull or domain stage that a pass does not have. Compiling it ends the shader compiler and reports errors that the shader does not have.
bool Named(string source, ShaderType stage) => stage == ShaderType.Vertex || stage == ShaderType.Fragment || System.Text.RegularExpressions.Regex.IsMatch(source, @"^[ \t]*#[ \t]*pragma[ \t]+" + stage.ToString().ToLowerInvariant() + @"\b", System.Text.RegularExpressions.RegexOptions.Multiline);
var paths = AssetDatabase.FindAssets("t:Shader", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p).ToArray(); var bad = new List<(string path, string name, bool error, string[] messages)>(); var notCompiled = new List<string>();
foreach (string path in paths)
{
    var shader = AssetDatabase.LoadAssetAtPath<Shader>(path); if (shader == null) continue; var found = ShaderUtil.GetShaderMessages(shader).ToList(); var data = Late() ? null : ShaderUtil.GetShaderData(shader); bool whole = data != null;
    for (int s = 0; whole && s < data.SubshaderCount; s++) for (int i = 0; whole && i < data.GetSubshader(s).PassCount; i++)
    {
        var pass = data.GetSubshader(s).GetPass(i); if (pass.IsGrabPass) continue; string source = pass.SourceCode ?? ""; var keywords = Keywords(source);
        foreach (var stage in stages) if (pass.HasShaderStage(stage) && Named(source, stage)) found.AddRange(pass.CompileVariant(stage, keywords, platform, target).Messages); if (Late()) whole = false;
    }
    if (!whole) notCompiled.Add(path); found = found.Where(m => warnings || m.severity == ShaderCompilerMessageSeverity.Error).ToList(); if (found.Count == 0) continue;
    bad.Add((path, shader.name, found.Any(m => m.severity == ShaderCompilerMessageSeverity.Error), found.OrderBy(m => m.severity).Select(m => m.severity + ": " + m.message + " (" + Path.GetFileName(string.IsNullOrEmpty(m.file) ? path : m.file) + " line " + m.line + ")").Distinct().Take(5).ToArray()));
}
return new { success = true, shaders = paths.Length, withErrors = bad.Count(x => x.error), list = bad.OrderByDescending(x => x.error).Take(50).Select(x => new { x.path, x.name, x.messages }).ToArray(), notCompiled = notCompiled.Count, first = notCompiled.Take(10).ToArray(), hint = notCompiled.Count > 0 && seconds > 0 ? "the time was over: give a smaller folder or more seconds" : null };
```
