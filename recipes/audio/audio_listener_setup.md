---
name: audio_listener_setup
old_tool: audio_listener_setup
request_type: audioListenerSetup
description: "Find the Audio Listeners that are on in the open scenes. There should be one; name the object that keeps it and the others are switched off."
category: audio
tags: [unity, audio, listener]
params:
  - {name: keepName, type: string, required: false, desc: "Name or path of the active object whose listener stays on; empty = only look"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
GameObject Named(string n)
{
    if (string.IsNullOrEmpty(n)) return null;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var keep = Named((string)args["keepName"]); if (keep != null && keep.GetComponent<AudioListener>() == null) return new { success = false, error = keep.name + " has no Audio Listener" };
var on = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Where(l => l.isActiveAndEnabled).ToArray(); var off = new List<string>();
if (keep != null)
{
    foreach (var l in on.Where(l => l.gameObject != keep)) { Undo.RecordObject(l, "MCP audio listener"); l.enabled = false; off.Add(At(l.transform)); }
    var own = keep.GetComponent<AudioListener>(); if (!own.enabled) { Undo.RecordObject(own, "MCP audio listener"); own.enabled = true; }
    on = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Where(l => l.isActiveAndEnabled).ToArray();
}
return new { success = true, listeners = on.Select(l => At(l.transform)).OrderBy(p => p).ToArray(), ok = on.Length == 1, switchedOff = off };
```
