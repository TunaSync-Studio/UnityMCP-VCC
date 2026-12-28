---
name: localization_locale_add
old_tool: localization_locale_add
request_type: localizationLocaleAdd
description: "Add a language to Unity's Localization package: makes the Locale asset and registers it in the project."
category: localization
tags: [localization, translate, locale, language, ui-text]
params:
  - {name: code, type: string, required: true, desc: "Language code, like ja, en or zh-Hans"}
  - {name: folder, type: string, required: false, desc: "Folder in Assets for the asset, default Assets/Localization/Locales"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string code = ((string)args["code"])?.Trim(), folder = ((string)args["folder"] ?? "Assets/Localization/Locales").TrimEnd('/');
var locale = T("UnityEngine.Localization.Locale"); var id = T("UnityEngine.Localization.LocaleIdentifier"); var settings = T("UnityEditor.Localization.LocalizationEditorSettings");
if (locale == null || id == null || settings == null) return new { success = false, error = "the package Localization is not in this project" };
if (string.IsNullOrEmpty(code) || !System.Text.RegularExpressions.Regex.IsMatch(folder, "^Assets(/|$)")) return new { success = false, error = "code required, like ja or en, and folder must be in Assets" };
var language = Activator.CreateInstance(id, code); var culture = id.GetProperty("CultureInfo").GetValue(language) as System.Globalization.CultureInfo; if (culture == null) return new { success = false, error = "no language with the code '" + code + "'" };
var there = settings.GetMethod("GetLocale", new[] { id }).Invoke(null, new[] { language }) as UnityEngine.Object; if (there != null) return new { success = false, error = "the project has " + code + " already: " + AssetDatabase.GetAssetPath(there) };
Directory.CreateDirectory(folder); AssetDatabase.Refresh(); string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/" + culture.EnglishName + " (" + code + ").asset");
var asset = locale.GetMethod("CreateLocale", new[] { id }).Invoke(null, new[] { language }) as ScriptableObject; AssetDatabase.CreateAsset(asset, path);
var add = settings.GetMethod("AddLocale"); add.Invoke(null, add.GetParameters().Length == 2 ? new object[] { asset, false } : new object[] { asset }); AssetDatabase.SaveAssets();
var all = ((System.Collections.IEnumerable)settings.GetMethod("GetLocales").Invoke(null, null)).Cast<UnityEngine.Object>().Select(l => l.name).ToArray(); bool active = settings.GetProperty("ActiveLocalizationSettings")?.GetValue(null) as UnityEngine.Object != null;
return new { success = all.Contains(asset.name), path, locales = all, next = active ? null : "the project has no Localization Settings yet: Edit > Project Settings > Localization > Create" };
```
