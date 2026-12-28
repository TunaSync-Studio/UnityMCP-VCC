---
name: audio_source_batch_set
old_tool: audio_source_batch_set
request_type: audioSourceBatchSet
description: "Read or set the 2D/3D blend of the AudioSources in the open scenes, inactive ones included, or only of those below one object."
category: audio
tags: [unity, audiosource, spatial]
params:
  - {name: action, type: string, required: false, desc: "enum: report|set - default report"}
  - {name: spatialBlend, type: number, required: false, desc: "0 = 2D, 1 = 3D; needed for set"}
  - {name: rootName, type: string, required: false, desc: "Name of the active object to stay below; empty = all open scenes"}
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
string At(Component c) { var t = c.transform; var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
string action = (string)args["action"] ?? "report", rootName = (string)args["rootName"]; float blend = (float?)args["spatialBlend"] ?? -1f;
if (action != "report" && action != "set") return new { success = false, error = "action: report or set" };
if (action == "set" && (blend < 0f || blend > 1f)) return new { success = false, error = "spatialBlend required for set: 0 to 1" };
var root = Named(rootName);
var sources = root != null ? root.GetComponentsInChildren<AudioSource>(true) : UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
int affected = 0;
if (action == "set") foreach (var s in sources) if (s.spatialBlend != blend) { Undo.RecordObject(s, "MCP spatial blend"); s.spatialBlend = blend; affected++; }
return new { success = true, action, totalCount = sources.Length, affected, sources = sources.Select(s => new { path = At(s), s.spatialBlend }).OrderBy(s => s.path).Take(100).ToArray() };
```
