---
name: faceemo_data_repair
old_tool: faceemo_data_repair
request_type: faceemoDataRepair
description: "Read the FaceEmo menus of the open scenes and list what is broken in them: lost entries, expressions whose animation file is gone, names that end in (Clone). Only reads; correct them in FaceEmo."
category: sub-vrchat-faceemo
tags: [faceemo, repair, audit]
params:
  - {name: launcherName, type: string, required: false, desc: "Name of one FaceEmo object; empty = all in the open scenes"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = T("Suzuryg.FaceEmo.Components.Data.MenuRepositoryComponent"); string only = (string)args["launcherName"];
if (type == null) return new { success = false, error = "FaceEmo is not in this project" };
var repositories = UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>().Where(c => string.IsNullOrEmpty(only) || c.name == only || At(c.transform) == only).ToList();
if (repositories.Count == 0) return new { success = false, error = "no FaceEmo object in the open scenes" + (string.IsNullOrEmpty(only) ? "" : " named " + only) };
var report = repositories.Select(c =>
{
    int modes = 0, groups = 0; var lost = new List<string>(); var noFile = new List<string>(); var clones = new List<string>(); var seen = new HashSet<object>();
    void Walk(object o, string where)
    {
        if (!seen.Add(o)) return; var t = o.GetType(); string name = t.GetField("DisplayName")?.GetValue(o) as string;
        if (t.Name == "SerializableMode") modes++; else if (t.Name == "SerializableGroup") groups++;
        if (name != null) { where += "/" + name; if (name.EndsWith("(Clone)")) clones.Add(where); }
        if (t.Name == "SerializableAnimation") { var guid = t.GetField("GUID")?.GetValue(o) as string; if (!string.IsNullOrEmpty(guid) && AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(guid)) == null) noFile.Add(where); return; }
        foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            var v = f.GetValue(o); if (f.FieldType.Name.StartsWith("Serializable") && v as UnityEngine.Object == null) { if (f.FieldType.Name != "SerializableAnimation") lost.Add(where + " > " + f.Name); }
            else if (v is ScriptableObject s) Walk(s, where);
            else if (v is System.Collections.IList list && f.FieldType.IsGenericType && typeof(ScriptableObject).IsAssignableFrom(f.FieldType.GetGenericArguments()[0])) for (int i = 0; i < list.Count; i++) if (list[i] as UnityEngine.Object == null) lost.Add(where + " > " + f.Name + " " + i); else Walk(list[i], where);
        }
    }
    var menu = type.GetField("SerializableMenu")?.GetValue(c); bool empty = menu as UnityEngine.Object == null; if (!empty) Walk(menu, "");
    return new { path = At(c.transform), noMenu = empty, modes, groups, lostEntries = lost, animationsWithoutFile = noFile, namesWithClone = clones };
}).ToArray();
return new { success = true, ok = report.All(x => !x.noMenu && x.lostEntries.Count + x.animationsWithoutFile.Count + x.namesWithClone.Count == 0), menus = report };
```
