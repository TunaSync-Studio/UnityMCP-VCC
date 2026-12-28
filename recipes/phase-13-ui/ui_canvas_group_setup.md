---
name: ui_canvas_group_setup
old_tool: ui_canvas_group_setup
request_type: uiCanvasGroupSetup
description: "Set alpha, interactable and blocksRaycasts of a UI object's CanvasGroup; adds the component if needed."
category: phase-13-ui
tags: [ui, canvas-group, alpha]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: alpha, type: number, required: false, desc: "0 to 1"}
  - {name: interactable, type: boolean, required: false, desc: "unchanged when omitted"}
  - {name: blocksRaycasts, type: boolean, required: false, desc: "unchanged when omitted"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
// --- injected helper shims (from Phase19RealHandler.cs) ---
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
// --- end shims ---
try
{
    var argd = args.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>();
    var go = Resolve(argd?.TryGetValue("targetName", out var tn) == true ? tn?.ToString() : null);
    if (go == null) { return new { success = false, error = "targetName required, or select an object" };  }
    var cg = go.GetComponent<CanvasGroup>();
    if (cg == null) cg = Undo.AddComponent<CanvasGroup>(go);
    Undo.RecordObject(cg, "MCP CG setup");
    if (argd?.TryGetValue("alpha", out var a) == true && float.TryParse(a?.ToString(), out var af)) cg.alpha = af;
    if (argd?.TryGetValue("interactable", out var ia) == true && bool.TryParse(ia?.ToString(), out var iab)) cg.interactable = iab;
    if (argd?.TryGetValue("blocksRaycasts", out var br) == true && bool.TryParse(br?.ToString(), out var brb)) cg.blocksRaycasts = brb;
    return new { success = true, target = go.name, alpha = cg.alpha, interactable = cg.interactable, blocksRaycasts = cg.blocksRaycasts };
}
catch (Exception e) { return new { success = false, error = e.Message }; }
```
