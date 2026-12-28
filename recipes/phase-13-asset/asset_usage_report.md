---
name: asset_usage_report
old_tool: asset_usage_report
request_type: assetUsageReport
description: "Find what uses a given asset directly: the scenes, prefabs and materials in Assets/, and the objects of the open scenes, also before they are saved. References from scripts by name are not seen."
category: phase-13-asset
tags: [asset, usage, reference, find, texture, material, used-by, scene]
params:
  - {name: assetPath, type: string, required: true, desc: "Asset to look for"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var asset = AssetDatabase.LoadMainAssetAtPath((string)args["assetPath"] ?? "");
if (asset == null) return new { success = false, error = "assetPath: no asset at '" + (string)args["assetPath"] + "'" };
string assetPath = AssetDatabase.GetAssetPath(asset); string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var usedBy = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/") && p != assetPath && !AssetDatabase.IsValidFolder(p) && AssetDatabase.GetDependencies(p, false).Contains(assetPath)).OrderBy(p => p).ToList();
bool Uses(Component c)
{
    if (c == null) return false; // a lost script
    if (c is Transform) return PrefabUtility.IsAnyPrefabInstanceRoot(c.gameObject) && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(c.gameObject) == assetPath;
    var p = new SerializedObject(c).GetIterator(); var seen = new HashSet<long>();
    for (bool into = true; p.Next(into); into = p.propertyType == SerializedPropertyType.ManagedReference ? seen.Add(p.managedReferenceId) : p.propertyType == SerializedPropertyType.Generic && !(p.isArray && p.arraySize > 2000 && !p.arrayElementType.StartsWith("PPtr")))
        if (p.propertyType == SerializedPropertyType.ObjectReference && !p.name.StartsWith("m_Prefab") && p.name != "m_CorrespondingSourceObject" && p.objectReferenceValue != null && AssetDatabase.GetAssetPath(p.objectReferenceValue) == assetPath) return true;
    return false;
}
var inScenes = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i)).Where(s => s.isLoaded && (!s.isSubScene || s.path.StartsWith("Assets/"))).SelectMany(s => s.GetRootGameObjects()).SelectMany(g => g.GetComponentsInChildren<Component>(true)).Where(Uses).Select(c => At(c.transform) + (c is Transform ? "" : " (" + c.GetType().Name + ")")).ToList();
return new { success = true, assetPath, usedByCount = usedBy.Count, usedBy = usedBy.Take(100).ToArray(), objectsInOpenScenes = inScenes.Count, inOpenScenes = inScenes.Take(50).ToArray() };
```
