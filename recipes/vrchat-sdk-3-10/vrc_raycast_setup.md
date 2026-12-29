---
name: vrc_raycast_setup
old_tool: vrc_raycast_setup
request_type: vrcRaycastSetup
description: "Add a VRC Raycast to an object of an avatar, or change it: a ray that moves another object to the point it hits and can tell the Animator about it. Needs the VRChat Avatars SDK 3.10.3 or newer."
category: vrchat-sdk-3-10
tags: [vrchat, avatar, raycast, ray, hit, animator]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: resultName, type: string, required: false, desc: "Name or path of the object that moves to the point which the ray hits; empty = unchanged"}
  - {name: distance, type: number, required: false, desc: "Length of the ray in metres, 0 (as far as possible) to 1000; empty = unchanged"}
  - {name: direction, type: array, required: false, desc: "Direction of the ray in the space of the object, for example [0, 0, 1]; empty = unchanged"}
  - {name: parameter, type: string, required: false, desc: "Name for the Animator parameters <name>_Hit, <name>_Ratio and <name>_Distance; empty = unchanged"}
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
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var type = T("VRC.SDK3.Avatars.Components.VRCRaycast");
if (type == null) return new { success = false, error = "VRC Raycast is not in this project: it comes with the VRChat Avatars SDK 3.10.3 or newer" };
var go = Resolve((string)args["targetName"]);
if (go == null) return new { success = false, error = "targetName required, or select an object" };
float? distance = (float?)args["distance"]; if (distance < 0f || distance > 1000f) return new { success = false, error = "distance: 0 (as far as possible) to 1000" };
var axis = args["direction"] as JArray; if (args["direction"] != null && args["direction"].Type != JTokenType.Null && (axis == null || axis.Count != 3)) return new { success = false, error = "direction: three numbers, for example [0, 0, 1]" };
var moved = string.IsNullOrEmpty((string)args["resultName"]) ? null : Resolve((string)args["resultName"]).transform;
if (moved != null && go.transform.IsChildOf(moved)) return new { success = false, error = "resultName: the ray must not start on or below the object that it moves" };
var ray = go.GetComponent(type); bool added = ray == null; if (added) ray = Undo.AddComponent(go, type);
var so = new SerializedObject(ray); SerializedProperty P(string n) => so.FindProperty(n) ?? throw new InvalidOperationException("this SDK version has no " + n);
if (moved != null) P("resultTransform").objectReferenceValue = moved;
if (distance != null) P("distance").floatValue = distance.Value;
if (axis != null) P("raycastDirection").vector3Value = new Vector3((float)axis[0], (float)axis[1], (float)axis[2]);
if (!string.IsNullOrWhiteSpace((string)args["parameter"])) P("parameter").stringValue = (string)args["parameter"];
so.ApplyModifiedProperties();
var result = P("resultTransform").objectReferenceValue; var parameter = P("parameter").stringValue; var v = P("raycastDirection").vector3Value;
return new { success = true, target = go.name, added, result = result != null ? result.name : null, distance = P("distance").floatValue, direction = new[] { v.x, v.y, v.z }, parameter,
    next = result == null && string.IsNullOrEmpty(parameter) ? "The ray has no effect yet: give resultName (an object that moves to the hit point) or parameter (a name for the Animator)." : null };
```
