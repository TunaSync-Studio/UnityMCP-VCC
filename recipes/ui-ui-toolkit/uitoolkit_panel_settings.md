---
name: uitoolkit_panel_settings
old_tool: uitoolkit_panel_settings
request_type: uitoolkitPanelSettings
description: "List the Panel Settings assets of UI Toolkit with theme, scaling and target texture, and which UI Documents of the open scenes use them."
category: ui-ui-toolkit
tags: [unity, ui-toolkit, panel, uidocument]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEngine.UIElements
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var documents = UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Include, FindObjectsSortMode.None);
var list = AssetDatabase.FindAssets("t:PanelSettings").Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p).Select(p => (p, s: AssetDatabase.LoadAssetAtPath<PanelSettings>(p))).Where(x => x.s != null).ToArray();
return new { success = true, count = list.Length, panels = list.Take(50).Select(x => new { path = x.p, theme = x.s.themeStyleSheet != null ? x.s.themeStyleSheet.name : null, scaleMode = x.s.scaleMode.ToString(), reference = x.s.referenceResolution.x + "x" + x.s.referenceResolution.y, x.s.sortingOrder, targetTexture = x.s.targetTexture != null ? x.s.targetTexture.name : null, usedBy = documents.Where(d => d.panelSettings == x.s).Select(d => At(d.transform)).ToArray() }).ToArray(), documentsWithoutPanel = documents.Where(d => d.panelSettings == null).Select(d => At(d.transform)).ToArray() };
```
