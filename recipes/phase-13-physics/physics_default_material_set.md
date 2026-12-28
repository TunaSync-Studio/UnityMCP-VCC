---
name: physics_default_material_set
old_tool: physics_default_material_set
request_type: physicsDefaultMaterialSet
description: "Read or set the project's default physics material and contact offset."
category: phase-13-physics
tags: [physics, project-settings, physics-material, contact-offset]
params:
  - {name: materialPath, type: string, required: false, desc: "Asset path of a physics material; empty text removes it; omit to only read it"}
  - {name: contactOffset, type: number, required: false, desc: "omit to only read it"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEditor.Animations
// --- injected helper shims (from Phase20RealHandler.cs) ---
Dictionary<string, object> Args() { try { return args.ToObject<Dictionary<string, object>>() ?? new Dictionary<string, object>(); } catch { return new Dictionary<string, object>(); } }
float GetF(Dictionary<string, object> a, string k, float def = 0) { var s = GetS(a, k); if (s != null && float.TryParse(s, out var f)) return f; return def; }
string GetS(Dictionary<string, object> a, string k) { if (a != null && a.TryGetValue(k, out var v) && v != null) return v.ToString(); return null; }
// --- end shims ---
// Unity 6 renamed PhysicMaterial to PhysicsMaterial.
#if UNITY_6000_0_OR_NEWER
Type physicsMaterialType = typeof(PhysicsMaterial);
#else
Type physicsMaterialType = typeof(PhysicMaterial);
#endif
try { var a = Args(); var p = GetS(a, "materialPath"); var pm = string.IsNullOrEmpty(p) ? null : AssetDatabase.LoadAssetAtPath(p, physicsMaterialType); if (!string.IsNullOrEmpty(p) && pm == null) return new { success = false, error = "no physics material at " + p }; var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]); var dm = so.FindProperty("m_DefaultMaterial"); if (p != null) { dm.objectReferenceValue = pm; so.ApplyModifiedProperties(); } if (GetS(a, "contactOffset") != null) Physics.defaultContactOffset = GetF(a, "contactOffset", 0.01f); return new { success = true, defaultMaterial = AssetDatabase.GetAssetPath(dm.objectReferenceValue), contactOffset = Physics.defaultContactOffset }; } catch (Exception e) { return new { success = false, error = e.Message }; }
```
