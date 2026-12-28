---
name: localization_table_create
old_tool: localization_table_create
request_type: localizationTableCreate
description: "Create a string table collection of Unity's Localization package, with one table for each locale of the project."
category: localization
tags: [localization, translate, language, ui-text]
params:
  - {name: tableName, type: string, required: true, desc: "Name of the collection, e.g. Menu Texts"}
  - {name: folder, type: string, required: false, desc: "Folder in Assets for the tables, default Assets/Localization"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string tableName = (string)args["tableName"], folder = ((string)args["folder"] ?? "Assets/Localization").TrimEnd('/'); var settings = T("UnityEditor.Localization.LocalizationEditorSettings");
if (settings == null) return new { success = false, error = "the package Localization is not in this project" };
if (string.IsNullOrWhiteSpace(tableName) || !System.Text.RegularExpressions.Regex.IsMatch(folder, "^Assets(/|$)")) return new { success = false, error = "tableName required, and folder must be in Assets" };
int locales = (settings.GetMethod("GetLocales")?.Invoke(null, null) as System.Collections.ICollection)?.Count ?? 0; if (locales == 0) return new { success = false, error = "the project has no locales yet: Edit > Project Settings > Localization > Locale Generator" };
Directory.CreateDirectory(folder); AssetDatabase.Refresh();
try { var table = settings.GetMethod("CreateStringTableCollection", new[] { typeof(string), typeof(string) }).Invoke(null, new object[] { tableName, folder }) as UnityEngine.Object; return new { success = table != null, tableName, locales, path = AssetDatabase.GetAssetPath(table) }; }
catch (TargetInvocationException e) { return new { success = false, error = e.InnerException.Message }; } // for example a name that exists already
```
