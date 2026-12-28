---
name: prefab_apply_overrides
old_tool: prefab_apply_overrides
request_type: prefabApplyOverrides
description: "Write all changes of a prefab instance into its prefab asset; every other instance of the prefab changes with it. Takes the outermost instance only, so that no outer prefab is changed by accident."
category: prefab
tags: [prefab, apply, overrides]
params:
  - {name: instanceName, type: string, required: false, desc: "Name or path of the active root of the instance; empty = the selected object"}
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
var go = Resolve((string)args["instanceName"]);
if (go == null) return new { success = false, error = "instanceName required, or select an object" };
var root = PrefabUtility.GetOutermostPrefabInstanceRoot(go);
if (root == null) return new { success = false, error = go.name + " is not a prefab instance" };
if (root != go) return new { success = false, error = "Unity would write all changes of " + root.name + ", the outermost prefab around " + go.name + ". Name that one if you want it, or apply single changes in the Inspector" };
if (PrefabUtility.GetPrefabAssetType(root) == PrefabAssetType.Model) return new { success = false, error = root.name + " is an instance of a model file, which cannot be changed. Make a prefab of it first" };
if (PrefabUtility.IsPartOfImmutablePrefab(root)) return new { success = false, error = "the prefab lies in a package that cannot be changed" };
int values = (PrefabUtility.GetPropertyModifications(root) ?? new PropertyModification[0]).Count(m => !PrefabUtility.IsDefaultOverride(m)), addedObjects = PrefabUtility.GetAddedGameObjects(root).Count, addedComponents = PrefabUtility.GetAddedComponents(root).Count, removedComponents = PrefabUtility.GetRemovedComponents(root).Count;
PrefabUtility.ApplyPrefabInstance(root, InteractionMode.UserAction);
return new { success = true, instance = root.name, appliedTo = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(root)), changedValues = values, addedObjects, addedComponents, removedComponents };
```
