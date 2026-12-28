---
name: vrc_portal_setup
old_tool: vrc_portal_setup
request_type: vrcPortalSetup
description: "Put the SDK's portal marker into the world scene and set the world it leads to."
category: vrchat-world
tags: [vrchat, world, portal]
params:
  - {name: targetWorldId, type: string, required: false, desc: "World ID, wrld_ and 36 characters; empty = choose it later in the Inspector"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string id = ((string)args["targetWorldId"])?.Trim(); if (id == "") id = null;
if (id != null && !System.Text.RegularExpressions.Regex.IsMatch(id, "^wrld_[0-9a-fA-F-]{36}$")) return new { success = false, error = "targetWorldId: wrld_ and 36 characters" };
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var type = T("VRC.SDK3.Components.VRCPortalMarker"); var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/VRCPortalMarker.prefab");
if (type == null || prefab == null) return new { success = false, error = "the VRChat Worlds SDK is not in this project" };
var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab); Undo.RegisterCreatedObjectUndo(go, "MCP portal"); var part = go.GetComponentInChildren(type, true);
if (id != null) { var so = new SerializedObject(part); so.FindProperty("roomId").stringValue = id; so.ApplyModifiedProperties(); }
if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.MoveToView(go.transform);
return new { success = true, name = go.name, targetWorldId = id, position = go.transform.position.ToString(), warning = id == null ? "the portal leads nowhere until its World ID is set" : null };
```
