---
name: joint_setup
old_tool: joint_setup
request_type: jointSetup
description: "Add Joint (Hinge / Spring / Configurable / Fixed) + Rigidbody to target."
category: physics
tags: [unity, joint, physics]
params:
  - {name: targetName, type: string, required: false, desc: "Name or path of an active GameObject; empty = the selected one"}
  - {name: jointType, type: string, required: false, desc: "enum: Hinge|Spring|Configurable|Fixed - default Hinge"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// --- injected helper shims (from PhysicsHandler.cs) ---
GameObject Resolve(string n)
{
    if (string.IsNullOrEmpty(n)) return Selection.activeGameObject;
    var same = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => n.EndsWith(t.name, StringComparison.Ordinal)).Select(t => (t, p: "/" + AnimationUtility.CalculateTransformPath(t, null))).Where(x => x.p == n || x.p.EndsWith("/" + n, StringComparison.Ordinal)).ToArray();
    if (same.Length == 0) throw new ArgumentException("no active GameObject named '" + n + "' in the open scenes");
    if (same.Length > 1) throw new ArgumentException(same.Length + " active objects match '" + n + "', give the path of one: " + string.Join(", ", same.Take(5).Select(x => x.p)));
    return same[0].t.gameObject;
}
// --- end shims ---
try
{
    var argd = args.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>();
    var go = Resolve(argd?.TryGetValue("targetName", out var tn) == true ? tn?.ToString() : null);
    if (go == null) { return new { success = false, error = "targetName required, or select an object" };  }
    string jointType = argd?.TryGetValue("jointType", out var jt) == true ? jt?.ToString() : "Hinge";

    Type type = jointType switch
    {
        "Hinge" => typeof(HingeJoint),
        "Spring" => typeof(SpringJoint),
        "Configurable" => typeof(ConfigurableJoint),
        "Fixed" => typeof(FixedJoint),
        _ => null
    };
    if (type == null) { return new { success = false, error = "invalid jointType" };  }

    if (go.GetComponent<Rigidbody>() == null) Undo.AddComponent<Rigidbody>(go);
    Undo.AddComponent(go, type);
    return new { success = true, target = go.name, jointType };
}
catch (Exception e) { return new { success = false, error = e.Message }; }
```
