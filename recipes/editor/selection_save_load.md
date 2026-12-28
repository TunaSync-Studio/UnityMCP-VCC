---
name: selection_save_load
old_tool: selection_save_load
request_type: selectionSaveLoad
description: "Remember the present selection (objects and assets, inactive ones too), or select it again. Kept until the editor closes."
category: editor
tags: [selection, remember, restore]
params:
  - {name: action, type: string, required: false, desc: "enum: save|load - default save"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string action = (string)args["action"] ?? "save"; const string key = "UnityMcp.SavedSelection";
if (action == "save")
{
    SessionState.SetString(key, string.Join("|", Selection.objects.Select(o => GlobalObjectId.GetGlobalObjectIdSlow(o) + "~" + o.GetInstanceID())));
    return new { success = true, action, saved = Selection.objects.Length };
}
if (action != "load") return new { success = false, error = "action: save or load" };
var ids = SessionState.GetString(key, "").Split('|').Where(s => s != "").ToList();
if (ids.Count == 0) return new { success = false, error = "no selection was saved in this editor session" };
var found = ids.Select(s => { var p = s.Split('~'); var o = GlobalObjectId.TryParse(p[0], out var id) ? GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) : null; return o != null ? o : EditorUtility.InstanceIDToObject(int.Parse(p[1])); }).Where(o => o != null).ToArray();
Selection.objects = found;
return new { success = found.Length > 0, action, selected = found.Select(o => o.name).ToArray(), missing = ids.Count - found.Length };
```
