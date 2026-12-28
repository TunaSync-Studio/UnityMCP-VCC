---
name: build_define_symbols_remove
old_tool: build_define_symbols_remove
request_type: buildDefineSymbolsRemove
description: "Remove a scripting define symbol for desktop builds; all scripts recompile. Android and iOS have their own lists."
category: phase-13-build
tags: [build, scripting-define, symbol, remove]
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
if (!list.Contains(symbol)) return new { success = false, error = "the list has no symbol " + symbol, symbols = list };
list.Remove(symbol); PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", list));
return new { success = true, changed = true, symbols = list };
```
