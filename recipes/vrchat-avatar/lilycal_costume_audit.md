---
name: lilycal_costume_audit
old_tool: lilycal_costume_audit
request_type: lilycalCostumeAudit
description: "Read the costumes of the lilycalInventory Costume Changers on an avatar: what each costume shows and hides, objects that are missing, and objects that some costumes switch on and others off while the rest says nothing, where the result is easy to misjudge."
category: vrchat-avatar
tags: [vrchat, lilycal, costume, audit, ma, vrcsdk]
params:
  - {name: avatarName, type: string, required: false, desc: "Name or path of an active object: an avatar, or only an outfit; empty = the selected object"}
kind: recipe
sync: sync
requires: [vrcsdk]
qa: review
---
```csharp
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var avatar = Resolve((string)args["avatarName"]);
if (avatar == null) return new { success = false, error = "avatarName required, or select an object" };
var type = T("jp.lilxyzw.lilycalinventory.runtime.CostumeChanger");
if (type == null) return new { success = false, error = "lilycalInventory is not in this project" };
object Get(object o, string n) { for (var t = o?.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly); if (f != null) return f.GetValue(o); } return null; }
var changers = avatar.GetComponentsInChildren(type, true); if (changers.Length > 0 && !(Get(changers[0], "costumes") is Array)) return new { success = false, error = "this version of lilycalInventory keeps its costumes in another way" };
var report = changers.Select(c =>
{
    var costumes = ((Array)Get(c, "costumes")).Cast<object>().Select(x => (name: Get(x, "menuName") as string, items: (Get(Get(x, "parametersPerMenu"), "objects") as Array ?? new object[0]).Cast<object>().Select(o => (obj: Get(o, "obj") as GameObject, on: (bool)Get(o, "value"))).ToList())).ToList();
    var all = costumes.SelectMany((x, i) => x.items.Where(o => o.obj != null).Select(o => (i, o.obj, o.on))).ToList();
    return new { path = At(c.transform), costumes = costumes.Select(x => new { x.name, shows = x.items.Where(o => o.obj != null && o.on).Select(o => o.obj.name).ToArray(), hides = x.items.Where(o => o.obj != null && !o.on).Select(o => o.obj.name).ToArray(), missingObjects = x.items.Count(o => o.obj == null) }).ToArray(),
        unclear = all.GroupBy(o => o.obj).Where(g => g.Any(o => o.on) && g.Any(o => !o.on) && g.Select(o => o.i).Distinct().Count() < costumes.Count).Select(g => new { obj = At(g.Key.transform), notListedIn = costumes.Where((x, i) => !g.Any(o => o.i == i)).Select(x => x.name).ToArray() }).ToArray() };
}).ToArray();
return new { success = true, avatar = avatar.name, costumeChangers = report.Length, problems = report.Sum(x => x.unclear.Length + x.costumes.Sum(y => y.missingObjects)), report, note = "An object that a costume does not list gets the opposite of the value it has in the others: clothes listed only in their own costume are off in the rest." };
```
