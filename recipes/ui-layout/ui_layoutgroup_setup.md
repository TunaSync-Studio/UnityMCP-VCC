---
name: ui_layoutgroup_setup
old_tool: ui_layoutgroup_setup
request_type: uiLayoutGroupSetup
description: "Add a layout group to a UI element, so that its children line up by themselves: vertical, horizontal or grid."
category: ui-layout
tags: [unity, ui, layout]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: layoutType, type: string, required: true, desc: "enum: Vertical|Horizontal|Grid"}
  - {name: spacing, type: number, required: false, desc: "Space between the children in pixels; empty = as it is"}
kind: recipe
sync: sync
requires: [ugui]
qa: clean
---
```csharp
// requires-using: UnityEngine.UI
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
string layoutType = ((string)args["layoutType"])?.ToLowerInvariant(); float? spacing = (float?)args["spacing"]; var type = layoutType == "vertical" ? typeof(VerticalLayoutGroup) : layoutType == "horizontal" ? typeof(HorizontalLayoutGroup) : layoutType == "grid" ? typeof(GridLayoutGroup) : null;
if (type == null) return new { success = false, error = "layoutType: Vertical, Horizontal or Grid" };
if (!(go.transform is RectTransform)) return new { success = false, error = go.name + " is not a UI element (no RectTransform)" };
var group = go.GetComponent<LayoutGroup>(); bool added = group == null;
if (!added && group.GetType() != type) return new { success = false, error = go.name + " has a " + group.GetType().Name + " already, and an object can have only one layout group: remove it first" };
if (added) group = (LayoutGroup)Undo.AddComponent(go, type);
if (spacing != null) { Undo.RecordObject(group, "MCP layout group"); if (group is GridLayoutGroup g) g.spacing = Vector2.one * spacing.Value; else ((HorizontalOrVerticalLayoutGroup)group).spacing = spacing.Value; }
return new { success = true, target = go.name, component = type.Name, added, children = go.transform.childCount };
```
