---
name: build_define_symbols_add
old_tool: build_define_symbols_add
request_type: buildDefineSymbolsAdd
description: "Add a scripting define symbol for desktop builds; all scripts recompile. Android and iOS have their own lists."
category: phase-13-build
tags: [build, scripting-define, symbol, add]
params:
  - {name: symbol, type: string, required: true, desc: "e.g. MY_FEATURE"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string symbol = ((string)args["symbol"])?.Trim(); var target = UnityEditor.Build.NamedBuildTarget.Standalone;
if (string.IsNullOrEmpty(symbol) || !System.Text.RegularExpressions.Regex.IsMatch(symbol, @"^[A-Za-z_]\w*$")) return new { success = false, error = "symbol required: one name like MY_FEATURE" };
var list = PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Where(s => s != "").ToList();
if (list.Contains(symbol)) return new { success = true, changed = false, symbols = list };
list.Add(symbol); PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", list));
return new { success = true, changed = true, symbols = list };
```
