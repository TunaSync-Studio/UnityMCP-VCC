---
name: vrc_persistence_audit
old_tool: vrc_persistence_audit
request_type: vrcPersistenceAudit
description: "Check the saved player objects of the open world scene: every VRCEnablePersistence needs a VRCPlayerObject on it or above it, and on it or below it something that syncs - an UdonBehaviour, VRCObjectSync or VRCObjectPool."
category: vrchat-world
tags: [vrchat, world, persistence, playerobject, audit]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var saveType = T("VRC.SDK3.Components.VRCEnablePersistence"); var playerObject = T("VRC.SDK3.Components.VRCPlayerObject"); var udonType = T("VRC.Udon.UdonBehaviour");
if (saveType == null || playerObject == null || udonType == null) return new { success = false, error = "needs a VRChat Worlds SDK with persistence" };
var problems = new List<string>(); var saved = new List<object>(); var others = new[] { "VRC.SDK3.Components.VRCObjectSync", "VRC.SDK3.Components.VRCObjectPool" }.Select(T).Where(t => t != null).ToArray();
foreach (Component c in UnityEngine.Object.FindObjectsByType(saveType, FindObjectsInactive.Include, FindObjectsSortMode.None))
{
    string path = At(c.transform); var udon = c.GetComponentsInChildren(udonType, true); int synced = udon.Count(u => udonType.GetProperty("SyncMethod")?.GetValue(u)?.ToString() != "None"), sdk = others.Sum(t => c.GetComponentsInChildren(t, true).Length); bool inside = c.GetComponentInParent(playerObject, true) != null;
    if (!inside) problems.Add(path + ": no VRCPlayerObject on this object or above it, so nothing is saved");
    if (udon.Length + sdk == 0) problems.Add(path + ": nothing on this object or below it can be saved: no UdonBehaviour, VRCObjectSync or VRCObjectPool"); else if (synced + sdk == 0) problems.Add(path + ": its UdonBehaviours do not sync (sync mode None), so nothing is saved");
    saved.Add(new { path, inPlayerObject = inside, udonBehaviours = udon.Length, thatSync = synced, objectSyncAndPools = sdk });
}
return new { success = true, playerObjects = UnityEngine.Object.FindObjectsByType(playerObject, FindObjectsInactive.Include, FindObjectsSortMode.None).Length, saved, problems, limits = "VRChat keeps up to 100 KB of PlayerData and 100 KB of PlayerObject data (compressed) for each player of a world", note = "Of an UdonBehaviour only its synced variables are saved. PlayerData needs no component and is not listed: search the scripts for PlayerData.Set." };
```
