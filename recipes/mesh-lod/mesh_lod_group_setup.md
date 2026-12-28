---
name: mesh_lod_group_setup
old_tool: mesh_lod_group_setup
request_type: meshLodGroupSetup
description: "Give an object a LOD Group and fill it from the names of its children: renderers called ..._LOD0, ..._LOD1 and so on go to their level, without such names all renderers go to level 0. An existing group is only read."
category: mesh-lod
tags: [unity, lod, lodgroup, mesh, performance]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: cullBelow, type: number, required: false, desc: "Height on the screen below which the object disappears, as a part of the screen height; default 0.01"}
kind: recipe
sync: sync
requires: []
qa: clean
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
var go = Resolve((string)args["targetName"]);
if (go == null) return new { success = false, error = "targetName required, or select an object" };
float cull = (float?)args["cullBelow"] ?? 0.01f; if (cull < 0f || cull >= 0.5f) return new { success = false, error = "cullBelow: 0 to 0.49" };
object Report(LODGroup g, bool added) => new { success = true, target = go.name, added, levels = g.GetLODs().Select((l, i) => new { level = i, below = Math.Round(i == 0 ? 1.0 : g.GetLODs()[i - 1].screenRelativeTransitionHeight, 3), until = Math.Round(l.screenRelativeTransitionHeight, 3), renderers = l.renderers.Where(r => r != null).Select(r => r.name).ToArray() }).ToArray(), fadeMode = g.fadeMode.ToString(),
    warning = g.GetLODs().All(l => l.renderers.All(r => r == null)) ? "no level has a renderer, so the group does nothing" : null };
var group = go.GetComponent<LODGroup>(); if (group != null) return Report(group, false);
int Level(Renderer r) { for (var t = r.transform; t != null; t = t == go.transform ? null : t.parent) { var m = System.Text.RegularExpressions.Regex.Match(t.name, @"_LOD(\d)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase); if (m.Success) return int.Parse(m.Groups[1].Value); } return -1; }
var all = go.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
if (all.Length == 0) return new { success = false, error = go.name + " has no mesh, so there is nothing to put into the levels" };
var levels = all.Any(r => Level(r) >= 0) ? all.Where(r => Level(r) >= 0).GroupBy(Level).OrderBy(g => g.Key).Select(g => g.ToArray()).ToArray() : new[] { all };
group = Undo.AddComponent<LODGroup>(go);
group.SetLODs(levels.Select((list, i) => new LOD(i == levels.Length - 1 ? cull : Mathf.Max(cull + 0.01f * (levels.Length - i), 0.6f / Mathf.Pow(2f, i)), list)).ToArray()); group.RecalculateBounds();
return Report(group, true);
```
