---
name: ui_button_event_inspect
old_tool: ui_button_event_inspect
request_type: uiButtonEventInspect
description: "List the buttons of the open scenes, inactive ones included, with what each click calls: object, method and text argument, for example the event name of an Udon script. Points out empty and broken entries."
category: ui-tmp
tags: [unity, button, ui]
params: []
kind: recipe
sync: sync
requires: [ugui]
qa: clean
---
```csharp
// requires-using: UnityEngine.UI
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var list = UnityEngine.Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(b =>
{
    var calls = new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
    var clicks = Enumerable.Range(0, calls.arraySize).Select(i => { var call = calls.GetArrayElementAtIndex(i); var to = b.onClick.GetPersistentTarget(i); string method = b.onClick.GetPersistentMethodName(i), text = call.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue; return new { target = to == null ? null : to is Component c ? At(c.transform) + " (" + c.GetType().Name + ")" : to.name, method, text = text == "" ? null : text, broken = to == null || string.IsNullOrEmpty(method) }; }).ToArray();
    return new { path = At(b.transform), active = b.gameObject.activeInHierarchy, b.interactable, clicks, problem = clicks.Length == 0 ? "calls nothing (scripts can still add a listener at runtime)" : clicks.Any(c => c.broken) ? "an entry has no object or no method" : null };
}).OrderBy(b => b.path).ToList();
return new { success = true, count = list.Count, withProblems = list.Count(b => b.problem != null), buttons = list.Take(100).ToArray() };
```
