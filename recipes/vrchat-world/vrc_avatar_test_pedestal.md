---
name: vrc_avatar_test_pedestal
old_tool: vrc_avatar_test_pedestal
request_type: vrcAvatarTestPedestal
description: "Put the SDK's avatar pedestal into the world scene and set the avatar it shows. Others can use it only when the avatar is public."
category: vrchat-world
tags: [vrchat, pedestal]
params:
  - {name: blueprintId, type: string, required: true, desc: "Avatar ID, avtr_ and 36 characters"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string id = ((string)args["blueprintId"])?.Trim();
if (id == null || !System.Text.RegularExpressions.Regex.IsMatch(id, "^avtr_[0-9a-fA-F-]{36}$")) return new { success = false, error = "blueprintId required: avtr_ and 36 characters" };
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var type = T("VRC.SDK3.Components.VRCAvatarPedestal"); var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/AvatarPedestal.prefab");
if (type == null || prefab == null) return new { success = false, error = "the VRChat Worlds SDK is not in this project" };
var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab); Undo.RegisterCreatedObjectUndo(go, "MCP avatar pedestal"); var part = go.GetComponentInChildren(type, true);
if (id != null) { var so = new SerializedObject(part); so.FindProperty("blueprintId").stringValue = id; so.ApplyModifiedProperties(); }
if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.MoveToView(go.transform);
return new { success = true, name = go.name, blueprintId = id, position = go.transform.position.ToString() };
```
