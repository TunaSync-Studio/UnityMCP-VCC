---
name: tmp_text_batch_set
old_tool: tmp_text_batch_set
request_type: tmpTextBatchSet
description: "Put a text into the scene, like a sign or a label on a wall (TextMeshPro), and say which characters its font lacks, for example Japanese ones; VRChat draws those in worlds with a font of its own. Or list the TextMeshPro texts of the open scenes by font, or give all texts below an object another font."
category: ui-tmp
tags: [unity, textmeshpro, ui, text, label, sign, font, japanese]
params:
  - {name: action, type: string, required: false, desc: "enum: report|set|create - default report; create = put text at position"}
  - {name: rootName, type: string, required: false, desc: "Name or path of an active parent. Blank creates text at the scene root or reports all open scenes. Required for set."}
  - {name: fontPath, type: string, required: false, desc: "The TMP Font Asset, e.g. Assets/Fonts/MyFont SDF.asset; needed for set, else empty = TextMeshPro's default font"}
  - {name: text, type: string, required: false, desc: "For create: the text, also of several lines"}
  - {name: position, type: array, required: false, desc: "For create: [x, y, z] of the middle of the text, e.g. 1 cm in front of a wall"}
  - {name: rotationY, type: number, required: false, desc: "For create: turn in degrees; at 0 it is read from the -Z side, at 90 from the -X side, default 0"}
  - {name: height, type: number, required: false, desc: "For create: height of a line in meters, default 0.1"}
  - {name: color, type: string, required: false, desc: "For create: like #202020, default white"}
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
GameObject Named(string n)
{
    if (string.IsNullOrWhiteSpace(n)) return null;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var type = T("TMPro.TMP_Text"); var fontType = T("TMPro.TMP_FontAsset"); string action = (string)args["action"] ?? "report", rootName = (string)args["rootName"], fontPath = (string)args["fontPath"];
if (type == null || fontType == null) return new { success = false, error = "TextMeshPro is not in this project" };
if (!new[] { "report", "set", "create" }.Contains(action)) return new { success = false, error = "action: report, set or create" };
var root = Named(rootName);
UnityEngine.Object Font() => string.IsNullOrEmpty(fontPath) ? null : AssetDatabase.LoadAssetAtPath(fontPath, fontType) ?? throw new ArgumentException("no TMP Font Asset at '" + fontPath + "'");
if (action == "create")
{
    var at = Point("position"); string text = (string)args["text"], html = (string)args["color"]; if (at == null || string.IsNullOrEmpty(text)) return new { success = false, error = "text and position required for create" };
    var color = Color.white; if (!string.IsNullOrEmpty(html) && !ColorUtility.TryParseHtmlString(html, out color)) return new { success = false, error = "color: like #202020" }; var given = Font(); const string own = "Assets/TextMesh Pro"; bool imported = Resources.Load("TMP Settings") == null;
    if (imported)
    {
        // As Window > TextMeshPro > Import TMP Essential Resources does it.
        const BindingFlags any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic; var home = T("TMPro.EditorUtilities.TMP_EditorUtility")?.GetProperty("packageFullPath", any)?.GetValue(null) as string; string pack = home + "/Package Resources/TMP Essential Resources.unitypackage";
        if (File.Exists(pack)) typeof(AssetDatabase).GetMethod("ImportPackageImmediately", any, null, new[] { typeof(string) }, null)?.Invoke(null, new object[] { Path.GetFullPath(pack) });
        if (Resources.Load("TMP Settings") == null) return new { success = false, error = "TextMeshPro's own files are missing: Window > TextMeshPro > Import TMP Essential Resources" };
    }
    // The mesh of a text takes its colour as it is: in a project with linear colours it would come out too bright. Newer versions of TextMeshPro convert it themselves.
    bool convert = PlayerSettings.colorSpace == ColorSpace.Linear && type.GetField("m_ConvertToLinearSpace", BindingFlags.Instance | BindingFlags.NonPublic) == null; var stored = convert ? color.linear : color;
    var go = new GameObject(new string(text.Where(c => !char.IsControl(c) && c != '/').Take(20).ToArray())); Undo.RegisterCreatedObjectUndo(go, "MCP text"); var label = Undo.AddComponent(go, T("TMPro.TextMeshPro"));
    void Set(string n, object v) => type.GetProperty(n).SetValue(label, v); object Get(string n) => type.GetProperty(n).GetValue(label);
    if (given != null) Set("font", given); Set("text", text); Set("fontSize", ((float?)args["height"] ?? 0.1f) * 10); Set("color", stored); Set("alignment", Enum.Parse(type.GetProperty("alignment").PropertyType, "Center"));
    var box = (RectTransform)go.transform;
    if (root != null) Undo.SetTransformParent(box, root.transform, "MCP text");
    box.sizeDelta = (Vector2)type.GetMethod("GetPreferredValues", Type.EmptyTypes).Invoke(label, null) * 1.02f; box.SetPositionAndRotation(at.Value, Quaternion.Euler(0, (float?)args["rotationY"] ?? 0, 0));
    var has = fontType.GetMethods().First(m => m.Name == "HasCharacters" && m.GetParameters().Length == 4); var call = new object[] { new string(text.Where(c => !char.IsControl(c)).ToArray()), null, true, true }; has.Invoke(Get("font"), call);
    var missing = new string(((uint[])call[1] ?? new uint[0]).Select(c => (char)c).Distinct().ToArray());
    return new { success = true, created = At(go.transform), position = Say(box.position), readFrom = Say(-box.forward), width = Math.Round(box.sizeDelta.x, 2), height = Math.Round(box.sizeDelta.y, 2), font = ((UnityEngine.Object)Get("font")).name, notInTheFont = missing == "" ? null : missing, imported = imported ? own : null, colorInTheInspector = (Color32)stored is Color32 s && (Color32)color is Color32 w && (s.r != w.r || s.g != w.g || s.b != w.b) ? "#" + ColorUtility.ToHtmlStringRGB(stored) + ", so that it looks like " + html : null,
        note = missing == "" ? null : "These characters are boxes here. font_asset_create makes a font that has them. VRChat draws them in worlds with a font of its own, if the TMP Settings of the project list no Fallback Font Assets." };
}
if (root == null && action == "set") return new { success = false, error = "rootName required for set" };
var texts = (root != null ? root.GetComponentsInChildren(type, true) : UnityEngine.Object.FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None).Cast<Component>()).ToList(); var prop = type.GetProperty("font"); int changed = 0;
if (action == "set")
{
    var font = Font(); if (font == null) return new { success = false, error = "fontPath required for set" };
    foreach (var t in texts) { if (prop.GetValue(t) as UnityEngine.Object == font) continue; Undo.RecordObject(t, "MCP text font"); prop.SetValue(t, font); EditorUtility.SetDirty(t); changed++; }
}
return new { success = true, action, texts = texts.Count, changed, byFont = texts.GroupBy(t => { var f = prop.GetValue(t) as UnityEngine.Object; return f != null ? AssetDatabase.GetAssetPath(f) : "(no font)"; }).OrderByDescending(g => g.Count()).Select(g => new { font = g.Key, texts = g.Count(), examples = g.Take(5).Select(t => At(t.transform)).ToArray() }).ToArray() };
```
