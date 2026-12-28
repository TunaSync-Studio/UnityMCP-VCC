---
name: vrc_mirror_toggle_setup
old_tool: vrc_mirror_toggle_setup
request_type: vrcMirrorToggleSetup
description: "Put a mirror into a world and make a switch for it, or make a switch for a mirror that is there: puts UdonSharp's Interact Toggle on a button and turns the mirror off at the start, because mirrors cost a lot. Each player switches only for themselves."
category: vrchat-world
tags: [vrchat, mirror, udon]
params:
  - {name: mirrorName, type: string, required: false, desc: "Name or path of the active object with VRCMirrorReflection; empty = the selected one. With position: the name of the new mirror"}
  - {name: position, type: array, required: false, desc: "[x, y, z] of the middle of a new mirror, the SDK's VRCMirror, e.g. 1 cm in front of a wall"}
  - {name: rotationY, type: number, required: false, desc: "Turn of the new mirror in degrees; at 0 it is looked into from the -Z side, at 90 from the -X side, default 0"}
  - {name: width, type: number, required: false, desc: "Of the new mirror in meters, default 2"}
  - {name: height, type: number, required: false, desc: "Of the new mirror in meters, default 2"}
  - {name: buttonName, type: string, required: false, desc: "Active object that becomes the switch; empty = a new small cube next to the mirror"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Vector3? Point(string key)
{
    var p = args[key]; if (p == null || p.Type == JTokenType.Null) return null;
    if (!(p is JArray a) || a.Count != 3) throw new ArgumentException(key + " must be [x, y, z]");
    return new Vector3((float)a[0], (float)a[1], (float)a[2]);
}
double[] Say(Vector3 v) => new[] { Math.Round(v.x, 2), Math.Round(v.y, 2), Math.Round(v.z, 2) };
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var mirrorType = T("VRC.SDK3.Components.VRCMirrorReflection"); var toggle = T("UdonSharp.Examples.Utilities.InteractToggle"); var add = T("UdonSharpEditor.UdonSharpUndo")?.GetMethod("AddComponent", new[] { typeof(GameObject), typeof(Type) }); var copy = T("UdonSharpEditor.UdonSharpEditorUtility")?.GetMethods().FirstOrDefault(m => m.Name == "CopyProxyToUdon" && m.GetParameters().Length == 1);
if (mirrorType == null || add == null || copy == null) return new { success = false, error = "the VRChat Worlds SDK is not in this project" };
if (toggle == null) return new { success = false, error = "UdonSharp's utility scripts are not in Assets: Tools or Window > Udon Sharp, or import the sample Utilities of the Worlds SDK" };
var at = Point("position"); var turn = Quaternion.Euler(0, (float?)args["rotationY"] ?? 0, 0); var size = new Vector3((float?)args["width"] ?? 2, (float?)args["height"] ?? 2, 1);
var button = string.IsNullOrEmpty((string)args["buttonName"]) ? null : Resolve((string)args["buttonName"]); GameObject mirror;
if (at == null) mirror = Resolve((string)args["mirrorName"]);
else
{
    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.vrchat.worlds/Samples/UdonExampleScene/Prefabs/VRCMirror.prefab"); if (prefab == null) return new { success = false, error = "the prefab VRCMirror is not in this version of the SDK: place a mirror yourself and give its name" };
    mirror = (GameObject)PrefabUtility.InstantiatePrefab(prefab); Undo.RegisterCreatedObjectUndo(mirror, "MCP mirror"); if (!string.IsNullOrEmpty((string)args["mirrorName"])) mirror.name = (string)args["mirrorName"];
    mirror.transform.SetPositionAndRotation(at.Value, turn); mirror.transform.localScale = size;
} if (mirror == null || mirror.GetComponentInChildren(mirrorType, true) == null) return new { success = false, error = mirror == null ? "mirrorName required, or select the mirror" : mirror.name + " has no VRCMirrorReflection" };
if (button != null && (button == mirror || button.transform.IsChildOf(mirror.transform))) return new { success = false, error = "the button must not be part of the mirror: it would disappear with it" };
if (button == null)
{
    button = GameObject.CreatePrimitive(PrimitiveType.Cube); button.name = mirror.name + " Switch"; Undo.RegisterCreatedObjectUndo(button, "MCP mirror switch"); var glass = mirror.GetComponentInChildren<Renderer>(true); var right = mirror.transform.right; float half = 0.5f;
    if (glass != null) { var box = Vector3.Scale(glass.localBounds.extents, glass.transform.lossyScale); half = Mathf.Abs(Vector3.Dot(right, glass.transform.right) * box.x) + Mathf.Abs(Vector3.Dot(right, glass.transform.up) * box.y) + Mathf.Abs(Vector3.Dot(right, glass.transform.forward) * box.z); }
    button.transform.localScale = Vector3.one * 0.1f; button.transform.SetPositionAndRotation(mirror.transform.position + right * (half + 0.2f), mirror.transform.rotation);
}
if (button.GetComponent<Collider>() == null) Undo.AddComponent<BoxCollider>(button);
var script = add.Invoke(null, new object[] { button, toggle }) as Component; Undo.RecordObject(script, "MCP mirror switch"); toggle.GetField("toggleObjects").SetValue(script, new[] { mirror }); copy.Invoke(null, new object[] { script });
Undo.RecordObject(mirror, "MCP mirror off"); mirror.SetActive(false);
return new { success = true, mirror = mirror.name, mirrorPosition = Say(mirror.transform.position), lookedIntoFrom = Say(-mirror.transform.forward), button = button.name, buttonPosition = Say(button.transform.position), mirrorOnAtStart = mirror.activeSelf };
```
