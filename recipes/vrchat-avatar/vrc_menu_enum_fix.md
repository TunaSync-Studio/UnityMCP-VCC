---
name: vrc_menu_enum_fix
old_tool: vrc_menu_enum_fix
request_type: vrcMenuEnumFix
description: "Find expression menu controls whose type is no VRChat ControlType (Button 101, Toggle 102, SubMenu 103, TwoAxisPuppet 201, FourAxisPuppet 202, RadialPuppet 203), e.g. 104-106 from a script that kept counting. NDMF can drop such controls without a message. dryRun: false repairs and saves them."
category: vrchat-avatar
tags: [vrchat, menu, expressions, enum, repair]
params:
  - {name: menuPath, type: string, required: false, desc: "Asset with one or more VRCExpressionsMenu; empty = all menus in Assets/"}
  - {name: dryRun, type: boolean, required: false, desc: "Default true = only report; false = repair and save"}
kind: recipe
sync: sync
requires: []
qa: review
---
```csharp
string menuPath = (string)args["menuPath"]; bool dryRun = (bool?)args["dryRun"] ?? true;
var paths = string.IsNullOrEmpty(menuPath) ? AssetDatabase.FindAssets("t:VRCExpressionsMenu", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray() : new[] { menuPath };
var menus = paths.SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p)).Where(m => m != null && m.GetType().Name == "VRCExpressionsMenu").ToList(); // several can lie in one file
if (menus.Count == 0 && !string.IsNullOrEmpty(menuPath)) return new { success = false, error = "no VRCExpressionsMenu in " + menuPath };
int controls = 0, repaired = 0; var report = new List<object>();
foreach (var menu in menus)
{
    var so = new SerializedObject(menu); var list = so.FindProperty("controls");
    for (int i = 0; list != null && i < list.arraySize; i++)
    {
        controls++; var type = list.GetArrayElementAtIndex(i).FindPropertyRelative("type"); if (type.enumValueIndex != -1) continue;
        int raw = type.intValue, index = raw >= 104 && raw <= 106 ? raw - 101 : raw >= 0 && raw <= 5 ? raw : -1; // counted on from SubMenu, or the index written as the value
        string meant = index >= 0 ? type.enumNames[index] : null; bool fix = !dryRun && index >= 0;
        if (fix) { type.enumValueIndex = index; repaired++; }
        report.Add(new { menu = AssetDatabase.GetAssetPath(menu) + " > " + menu.name, control = i, name = list.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue, value = raw, meant, repaired = fix });
    }
    if (so.ApplyModifiedProperties()) EditorUtility.SetDirty(menu);
}
if (repaired > 0) AssetDatabase.SaveAssets();
return new { success = true, menus = menus.Count, controls, bad = report.Count, repaired, dryRun, report = report.Take(100).ToArray() };
```
