---
name: namespace_refactor_audit
old_tool: namespace_refactor_audit
request_type: namespaceRefactorAudit
description: "List the scripts in Assets that are not in a namespace, where two packages with a class of the same name break the compile, and count those in one."
category: audit
tags: [script, namespace, conflict, duplicate-class]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var scripts = AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().Where(p => p.EndsWith(".cs")).Select(p => (p, script: AssetDatabase.LoadAssetAtPath<MonoScript>(p))).Where(x => x.script != null).ToList();
string Namespace(MonoScript s) { var m = System.Text.RegularExpressions.Regex.Match(s.text, @"^\s*namespace\s+([\w.]+)", System.Text.RegularExpressions.RegexOptions.Multiline); return m.Success ? m.Groups[1].Value : null; }
var found = scripts.Select(x => (x.p, name: Namespace(x.script))).ToList(); var none = found.Where(x => x.name == null).Select(x => x.p).OrderBy(p => p).ToArray();
return new { success = true, scripts = found.Count, withoutNamespace = none.Length, list = none.Take(200).ToArray(), namespaces = found.Where(x => x.name != null).GroupBy(x => x.name).OrderByDescending(g => g.Count()).Take(50).Select(g => new { name = g.Key, scripts = g.Count() }).ToArray() };
```
