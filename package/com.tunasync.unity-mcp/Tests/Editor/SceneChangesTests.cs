using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityMcpSnippet;
using Object = UnityEngine.Object;

namespace TunaSync.UnityMCP.Editor.Tests
{
    public sealed class SnippetCallsTests
    {
        private const string Ours = "TunaSync.UnityMCP.Editor.SnippetCalls.";

        [TestCase("PrefabUtility.RevertAddedComponent(c, InteractionMode.AutomatedAction);")]
        [TestCase("UnityEditor.PrefabUtility.RevertAddedComponent(c, InteractionMode.UserAction);")]
        [TestCase("PrefabUtility.RevertAddedGameObject(go, InteractionMode.AutomatedAction);")]
        [TestCase("UnityEditor.PrefabUtility.RevertAddedGameObject(gameObject: go, action: InteractionMode.UserAction);")]
        public void RevertSeesTheAdditionBeforeUnityRemovesIt(string code)
        {
            Assert.AreEqual(Ours + code.Substring(code.IndexOf("RevertAdded", StringComparison.Ordinal)),
                SnippetCalls.Redirect(code));
            Assert.AreEqual(code, SnippetCalls.Redirect(code, true));
        }

        [Test]
        public void UnityStillChecksTheArgumentsOfARevert()
        {
            Assert.AreEqual("component", Assert.Throws<ArgumentNullException>(() =>
                SnippetCalls.RevertAddedComponent(null, InteractionMode.AutomatedAction)).ParamName);
            Assert.AreEqual("gameObject", Assert.Throws<ArgumentNullException>(() =>
                SnippetCalls.RevertAddedGameObject(null, InteractionMode.AutomatedAction)).ParamName);
        }

        [TestCase("EditorSceneManager.SaveOpenScenes();", Ours + "SaveOpenScenes();")]
        [TestCase("if (x) UnityEditor.SceneManagement.EditorSceneManager.SaveScenes(new[] { s }); y();", "if (x) " + Ours + "SaveScenes(new[] { s }); y();")]
        [TestCase("bool ok = EditorSceneManager\n    .SaveOpenScenes();", "bool ok = " + Ours + "SaveOpenScenes\n();")]
        [TestCase("return EditorApplication.ExecuteMenuItem( \"File/Save\" );", "return " + Ours + "ExecuteMenuItem( \"File/Save\" );")]
        [TestCase("return $\"{EditorSceneManager.SaveOpenScenes()}\";", "return $\"{" + Ours + "SaveOpenScenes()}\";")]
        [TestCase("Object.DestroyImmediate(go); y();", Ours + "DestroyImmediate(go); y();")]
        [TestCase("foreach (var c in x) UnityEngine.Object.DestroyImmediate(c, true);", "foreach (var c in x) " + Ours + "DestroyImmediate(c, true);")]
        [TestCase("Array.ForEach(all, global::UnityEngine.GameObject.DestroyImmediate);", "Array.ForEach(all, " + Ours + "DestroyImmediate);")]
        [TestCase("Undo.DestroyObjectImmediate(go);", Ours + "DestroyObjectImmediate(go);")]
        [TestCase("var l = UnityEditor.Undo.AddComponent<Light>(go);", "var l = " + Ours + "AddComponent<Light>(go);")]
        [TestCase("Undo.RecordObject(a, \"x\"); Undo.RecordObjects(b, \"x\");", Ours + "RecordObject(a, \"x\"); " + Ours + "RecordObjects(b, \"x\");")]
        [TestCase("PrefabUtility.SaveAsPrefabAssetAndConnect(Get(go), path, InteractionMode.UserAction); x(1, InteractionMode.UserAction);",
            Ours + "SaveAsPrefabAssetAndConnect(Get(go), path, InteractionMode.UserAction); x(1, " + Ours + "UserAction);")]
        [TestCase("PrefabUtility.ApplyPrefabInstance(go, InteractionMode.AutomatedAction);", "PrefabUtility.ApplyPrefabInstance(go, " + Ours + "AutomatedAction);")]
        [TestCase("Unpack(go, action: UnityEditor.InteractionMode.UserAction, x: 1);", "Unpack(go, action: " + Ours + "UserAction, x: 1);")]
        [TestCase("Undo.PerformUndo(); UnityEditor.Undo.ClearAll();", Ours + "PerformUndo(); " + Ours + "ClearAll();")]
        [TestCase("int g = Undo.GetCurrentGroup();", "int g = " + Ours + "GetCurrentGroup();")]
        [TestCase("go.AddComponent<Light>().range = 1;", "go.AddComponentWithUndo<Light>().range = 1;")]
        [TestCase("new GameObject(\"a, (\")\n    .AddComponent< A<B, C> > ( );", "new GameObject(\"a, (\")\n    .AddComponentWithUndo< A<B, C> > ( );")]
        [TestCase("foreach (var t in types) all[0]?.AddComponent(t);", "foreach (var t in types) all[0]?.AddComponentWithUndo(t);")]
        [TestCase("return $\"{go.AddComponent(Type.GetType(\"A, B\", true)).name}\";", "return $\"{go.AddComponentWithUndo(Type.GetType(\"A, B\", true)).name}\";")]
        [TestCase("t.SetParent(to); y();", "t.SetParent(" + Ours + "Moving(to)); y();")]
        [TestCase("Get(a).transform?.SetParent( b ? c : null, false );", "Get(a).transform?.SetParent(" + Ours + "Moving( b ? c : null), false );")]
        [TestCase("t.SetParent(parent: global::X.To, worldPositionStays: false);", "t.SetParent(parent:" + Ours + "Moving( global::X.To), worldPositionStays: false);")]
        [TestCase("t.SetParent(to // (,\n);", "t.SetParent(" + Ours + "Moving(to // (,\n));")]
        [TestCase("a.transform.parent = b.parent = Get(1, x[2]);", "a.transform.parent =" + Ours + "Moving( b.parent =" + Ours + "Moving( Get(1, x[2])));")]
        [TestCase("all.ForEach(t => t.parent = to);", "all.ForEach(t => t.parent =" + Ours + "Moving( to));")]
        public void CallsOfUnitysComeHere(string code, string expected)
        {
            Assert.AreEqual(expected, SnippetCalls.Redirect(code));
        }

        [TestCase("EditorApplication.ExecuteMenuItemOnGameObjects(x); EditorSceneManager.SaveScene(s);")]
        [TestCase("string g = Undo.GetCurrentGroupName(); Undo.undoRedoPerformed += f;")]
        [TestCase("InteractionMode m = InteractionMode.UserAction; PrefabUtility.UnpackPrefabInstanceAndReturnNewOutermostRoots(go, m);")]
        [TestCase("ObjectFactory.AddComponent<Light>(go); UdonSharpUndo.AddComponent(go, typeof(Light)); AddComponent<Light>();")]
        [TestCase("// go.AddComponent<Light>();\ngo.AddComponents<Light>(); go.AddComponent; go.AddComponent();")]
        [TestCase("dynamic all = go; all.AddComponent<Light>();")]
        [TestCase("// EditorSceneManager.SaveOpenScenes();\nDebug.Log(\"EditorSceneManager.SaveOpenScenes()\");")]
        [TestCase("My.EditorSceneManager.SaveOpenScenes(); MyEditorSceneManager.SaveScenes(x);")]
        [TestCase("UdonSharpEditorUtility.DestroyImmediate(x); MyObject.DestroyImmediate(z); MyUndo.RecordObject(y, \"y\");")]
        [TestCase("GameObjectUtility.SetParentAndAlign(a, b); if (t.parent == x) return; Func<Transform, bool> f = t => t.parent != null;")]
        [TestCase("Node n = new Node { parent = x }; parent = y; n.SetParent(); // t.SetParent(x)\nn.parents = x; n.SetParent(\"x\");")]
        public void OthersStay(string code)
        {
            Assert.AreEqual(code, SnippetCalls.Redirect(code));
        }

        [TestCase("class EditorCommand { static class Undo { public static void ClearAll() {} } static object Execute() { Undo.ClearAll(); return 1; } }")]
        [TestCase("using Undo = MyTools.History; Undo.ClearAll();")]
        [TestCase("// requires-using: Undo = MyTools.History\nUndo.ClearAll();")]
        [TestCase("// requires-using: System, Undo = MyTools.History, UnityEngine\r\nUndo.ClearAll();")]
        [TestCase("struct Undo {} Undo.ClearAll();")]
        [TestCase("enum Undo {} Undo.ClearAll();")]
        [TestCase("interface Undo {} Undo.ClearAll();")]
        [TestCase("record Undo(int X); Undo.ClearAll();")]
        [TestCase("delegate void Undo(); Undo.ClearAll();")]
        public void ANameOfTheSnippetsOwnMustNotClearUnitysHistory(string code)
        {
            foreach (bool careful in new[] { false, true })
                Assert.AreEqual(EvalWrap.Apply(code).Source, EvalWrap.Apply(SnippetCalls.Redirect(code, careful)).Source);
        }

        [TestCase("using Undo = MyTools.History; global::UnityEditor.Undo.ClearAll();", "using Undo = MyTools.History; ")]
        [TestCase("using Undo = UnityEditor.Undo; Undo.ClearAll();", "using Undo = UnityEditor.Undo; ")]
        [TestCase("/* class Undo {} */ Undo.ClearAll();", "/* class Undo {} */ ")]
        public void UnitysOwnUndoIsStillTracked(string code, string before)
        {
            Assert.AreEqual(before + Ours + "ClearAll();", SnippetCalls.Redirect(code));
        }

        [TestCase("class Options { public bool Undo; }")]
        [TestCase("class Options { public bool Undo { get; set; } }")]
        [TestCase("void Undo() {}")]
        [TestCase("void Reset(History Undo) {}")]
        [TestCase("void Reset() { var Undo = false; }")]
        [TestCase("items.Select(Undo => Undo);")]
        [TestCase("/*\n// requires-using: Undo = Preview\n*/")]
        [TestCase("var s = @\"example\n// requires-using: Undo = Preview\n\";")]
        [TestCase("// requires-using: Undo = global::UnityEditor.Undo")]
        public void UnrelatedNamesDoNotDisableUndo(string before)
        {
            foreach (bool careful in new[] { false, true })
                Assert.AreEqual(before + "\n" + Ours + "PerformUndo();",
                    SnippetCalls.Redirect(before + "\nUndo.PerformUndo();", careful));
            Assert.IsTrue(SnippetCalls.TakesBack(before + "\nUndo.PerformUndo();"));
        }

        [TestCase("class Undo {} Undo.PerformUndo();", false)]
        [TestCase("using Undo = Tools.History; Undo.PerformRedo();", false)]
        [TestCase("// requires-using: Undo = Tools.History\nUndo.PerformUndo();", false)]
        [TestCase("Tools.Undo.PerformUndo(); // Undo.PerformRedo()", false)]
        [TestCase("class Undo {} Undo.PerformUndo(); global::UnityEditor.Undo.PerformRedo();", true)]
        [TestCase("using Undo = UnityEditor.Undo; Undo.PerformUndo();", true)]
        public void OnlyUnitysUndoTakesBackAStep(string code, bool takesBack)
        {
            Assert.AreEqual(takesBack, SnippetCalls.TakesBack(code));
            Assert.AreEqual(takesBack, SnippetCalls.Redirect(code).Contains(Ours + "Perform"));
        }

        [TestCase("using UObj = UnityEngine.Object; ", "UObj.")]
        [TestCase("using U = global::UnityEngine.Object; ", "U /* receiver */ . ")]
        [TestCase("using static UnityEngine.Object; ", "")]
        public void DeletionThroughAnImportIsStillUndoable(string directive, string receiver)
        {
            const string Call = "DestroyImmediate(GameObject.Find(\"Hat\"));";
            foreach (bool careful in new[] { false, true })
            {
                string source = EvalWrap.Apply(SnippetCalls.Redirect(directive + receiver + Call, careful)).Source;
                StringAssert.Contains(directive.Trim(), source);
                StringAssert.Contains(Ours + Call, source);
            }
        }

        [TestCase("using UObj = Tools.Object; UObj.DestroyImmediate(go);")]
        [TestCase("using UObj = UnityEngine.Object; var UObj = new History(); UObj.DestroyImmediate(go);")]
        [TestCase("#if PREVIEW\nusing U = Preview;\n#else\nusing U = UnityEngine.Object;\n#endif\nU.DestroyImmediate(go);")]
        [TestCase("#if A\n#if B\n#endif\nusing U = UnityEngine.Object;\n#endif\nU.DestroyImmediate(go);")]
        [TestCase("#if A\nusing static UnityEngine.Object;\n#endif\nif (ok) DestroyImmediate(go);")]
        [TestCase("#if A\nusing Object = Preview;\n#else\nusing Object = UnityEngine.Object;\n#endif\nObject.DestroyImmediate(go);")]
        [TestCase("using Object = UnityEngine.Object; foreach (var Object in previews) Object.DestroyImmediate(go);")]
        [TestCase("using U = UnityEngine.Object; UnityEngine.U.DestroyImmediate(go);")]
        [TestCase("using U = UnityEngine.Object; void Show(Preview U) { U.DestroyImmediate(go); }")]
        [TestCase("using U = UnityEngine.Object; foreach (var U in previews) U.DestroyImmediate(go);")]
        [TestCase("using U = UnityEngine.Object; previews.ForEach(U => U.DestroyImmediate(go));")]
        [TestCase("using U = UnityEngine.Object; previews.ForEach((U) => U.DestroyImmediate(go));")]
        [TestCase("using U = UnityEngine.Object; Visit((i, U, x) => U.DestroyImmediate(go));")]
        [TestCase("using U = UnityEngine.Object; class U : Preview {} U.DestroyImmediate(go);")]
        [TestCase("using U = UnityEngine.Object; Preview first = null, U = preview; U.DestroyImmediate(go);")]
        [TestCase("using static UnityEngine.Object; Other . DestroyImmediate(go);")]
        [TestCase("using static UnityEngine.Object; void DestroyImmediate(GameObject go) {} DestroyImmediate(go);")]
        [TestCase("using static UnityEngine.Object; bool DestroyImmediate<T>(T o) => false; DestroyImmediate(go);")]
        [TestCase("using static UnityEngine.Object; Action<GameObject> f = DestroyImmediate;")]
        [TestCase("using static UnityEngine.Object; var preview = new { DestroyImmediate = false };")]
        [TestCase("using UObj = UnityEngine.Object; var s = \"UObj.DestroyImmediate(x)\"; // UObj.DestroyImmediate(x)")]
        [TestCase("using Object = UnityEngine.Object; if (x is Preview Object && ok) Object.DestroyImmediate(go);")]
        [TestCase("using Object = UnityEngine.Object; if (x is not Preview Object) return; Object.DestroyImmediate(go);")]
        [TestCase("using Object = UnityEngine.Object; switch (x) { case Preview Object: Object.DestroyImmediate(go); break; }")]
        [TestCase("using Object = UnityEngine.Object; Find(out var Object); Object.DestroyImmediate(go);")]
        [TestCase("using Object = UnityEngine.Object; class Object<T> {} Object.DestroyImmediate(go);")]
        [TestCase("using U = UnityEngine.Object; foreach (var (i, U) in previews) U.DestroyImmediate(go);")]
        [TestCase("using U = UnityEngine.Object; Preview U; U.DestroyImmediate(go);")]
        public void AnImportDoesNotChangeOtherMethodsOrText(string code)
        {
            foreach (bool careful in new[] { false, true })
                Assert.AreEqual(code, SnippetCalls.Redirect(code, careful));
        }

        [TestCase("#if A\nusing X = Preview;\n#endif\nusing U = UnityEngine.Object;\n", "U.")]
        [TestCase("using Object = Preview; Object.DestroyImmediate(go); ", "UnityEngine.Object.")]
        [TestCase("using static UnityEngine.Object; var preview = new { DestroyImmediate = false }; ", "")]
        [TestCase("using static UnityEngine.Object; new DestroyImmediate(go); ", "")]
        [TestCase("using static UnityEngine.Object; preview . DestroyImmediate(go); ", "")]
        [TestCase("using static UnityEngine.Object; if (preview) return; else ", "")]
        [TestCase("using static UnityEngine.Object; if (preview) return; else\n    ", "")]
        [TestCase("using static UnityEngine.Object;\n#if A\n#endif\n", "")]
        [TestCase("using static UnityEngine.Object; all.ForEach(DestroyImmediate); ", "")]
        [TestCase("using Object = UnityEngine.Object; var hat = go as Object; ", "Object.")]
        [TestCase("using Object = UnityEngine.Object; if (go is Object) ", "Object.")]
        [TestCase("using Object = UnityEngine.Object; if (go is not Object) return; ", "Object.")]
        [TestCase("using Object = UnityEngine.Object; if (go is Object o && o) ", "Object.")]
        [TestCase("using Object = UnityEngine.Object; switch (go) { case Object o: break; } ", "Object.")]
        [TestCase("using Object = UnityEngine.Object; static Object Make() => null; ", "Object.")]
        [TestCase("using Object = UnityEngine.Object; void Clear(params Object[] all) {} ", "Object.")]
        [TestCase("using Object = UnityEngine.Object; Find(out Object o); ", "Object.")]
        [TestCase("using Object = UnityEngine.Object; Func<string, Object, bool> f = null; ", "Object.")]
        [TestCase("using Object = UnityEngine.Object; if (typeof(Object) == t) ", "Object.")]
        [TestCase("using Object = UnityEngine.Object;\n#if A\nObject o = null;\n#endif\n", "Object.")]
        public void OnlyTheCallGoesThroughUndo(string before, string receiver)
        {
            const string call = "DestroyImmediate /* now */ (go);";
            foreach (bool careful in new[] { false, true })
                Assert.AreEqual(before + Ours + call, SnippetCalls.Redirect(before + receiver + call, careful));
        }

        /// <summary>For code that the compiler refuses otherwise.</summary>
        [Test]
        public void WhatIsNotCertainCanStay()
        {
            Assert.AreEqual("my.AddComponent<Light>(); PrefabUtility.RevertPrefabInstance(go, " + Ours + "AutomatedAction); " + Ours + "SaveOpenScenes();",
                SnippetCalls.Redirect("my.AddComponent<Light>(); PrefabUtility.RevertPrefabInstance(go, InteractionMode.AutomatedAction); " +
                    "EditorSceneManager.SaveOpenScenes();", true));
            Assert.AreEqual("node.parent = null;", SnippetCalls.Redirect("node.parent = null;", true));
        }

        [Test]
        public void WhatIsNamedAsAParentCanBeAnything()
        {
            Assert.IsNull(SnippetCalls.Moving(null));
            Assert.AreEqual(3, SnippetCalls.Moving(3));
        }

        [Test]
        public void AClassOfItsOwnFindsTheExtensionMethodsAsWell()
        {
            const string Class = "using UnityEngine;\npublic class EditorCommand { static object Execute() { return GameObject.Find(\"a\")\n.AddComponent<Light>(); } }";
            EvalWrapResult wrap = EvalWrap.Apply(SnippetCalls.Redirect(Class));
            Assert.IsFalse(wrap.Wrapped);
            Assert.AreEqual(1, wrap.LineOffset);
            StringAssert.StartsWith("using UnityMcpSnippet;\nusing UnityEngine;\n", wrap.Source);
            Assert.AreEqual(0, EvalWrap.Apply(Class).LineOffset);
        }
    }

    public sealed class SceneChangesTests
    {
        private string _folderId;
        private string Folder => string.IsNullOrEmpty(_folderId) ? null : AssetDatabase.GUIDToAssetPath(_folderId);
        private string ScenePath => Folder + "/Scene.unity";
        private string PrefabPath => Folder + "/Avatar.prefab";

        // Any script with a value will do; a reference to its assembly is not worth it.
        private static readonly Type Script = Type.GetType("UnityEngine.EventSystems.EventSystem, UnityEngine.UI");
        private static readonly PropertyInfo Value = Script != null ? Script.GetProperty("pixelDragThreshold") : null;

        private Transform _hair;

        /// <summary>A saved scene with the instance of a prefab, whose child "Hair" has a script.</summary>
        [SetUp]
        public void Prepare()
        {
            if (Value == null) Assert.Ignore("needs com.unity.ugui");
            // Unity picks a different name if this folder already exists.
            _folderId = AssetDatabase.CreateFolder("Assets", "UnityMcpSceneChangesTest");
            Assert.IsFalse(string.IsNullOrEmpty(Folder));
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject avatar = new GameObject("Avatar");
            GameObject hair = new GameObject("Hair", typeof(Light));
            hair.transform.SetParent(avatar.transform, false);
            hair.AddComponent(Script);
            PrefabUtility.SaveAsPrefabAssetAndConnect(avatar, PrefabPath, InteractionMode.AutomatedAction);
            EditorSceneManager.SaveScene(scene, ScenePath);
            _hair = avatar.transform.GetChild(0);
        }

        [TearDown]
        public void CleanUp()
        {
            if (string.IsNullOrEmpty(Folder) || !AssetDatabase.IsValidFolder(Folder)) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(Folder);
            _folderId = null;
        }

        private static void Run(Action snippet, string code = "")
        {
            Undo.IncrementCurrentGroup();
            SceneChanges changes = SceneChanges.Watch(code);
            try { snippet(); }
            catch (OperationCanceledException) { } // what the snippet throws is not the matter here
            finally { changes.Keep(); } // else it would go on watching the other tests
        }

        private int CurrentValue()
        {
            return (int)Value.GetValue(_hair.GetComponent(Script));
        }

        private void Change(int value)
        {
            Value.SetValue(_hair.GetComponent(Script), value);
        }

        private static bool IsDirty()
        {
            return SceneManager.GetActiveScene().isDirty;
        }

        [Test]
        public void PlainChangesCount([Values("value", "place", "new object", "gone", "order", "fog")] string change,
            [Values(false, true)] bool comparedEarly)
        {
            Run(() =>
            {
                // As Unity does at the end of a frame, and at the beginning of most methods of Undo.
                if (comparedEarly) Undo.FlushUndoRecordObjects();
                if (change == "value") Change(77);
                else if (change == "place") _hair.localPosition = Vector3.up;
                else if (change == "new object") new GameObject("New").transform.SetParent(_hair, false);
                else if (change == "gone") Object.DestroyImmediate(_hair.GetComponent<Light>());
                else if (change == "order") new GameObject("New").transform.SetAsFirstSibling();
                else RenderSettings.fog = !RenderSettings.fog;
            });
            Assert.IsTrue(IsDirty());
        }

        [Test]
        public void NothingAndWhatIsPutBackDoNot(
            [Values("nothing", "put back", "hidden", "hidden, with something in it", "a tool's hidden root")] string change,
            [Values(false, true)] bool inALargeScene)
        {
            GameObject hidden = null;
            int most = SceneChanges.MostObjects;
            if (inALargeScene) SceneChanges.MostObjects = 0;
            Run(() =>
            {
                if (change == "put back")
                {
                    _hair.localPosition = Vector3.up;
                    _hair.gameObject.SetActive(false);
                    _hair.gameObject.SetActive(true);
                    _hair.localPosition = Vector3.zero;
                }
                if (change.StartsWith("hidden")) hidden = new GameObject("Helper") { hideFlags = HideFlags.HideAndDontSave };
                if (change.EndsWith("in it")) new GameObject("In it").transform.SetParent(hidden.transform, false);
                if (change.EndsWith("root")) hidden = new GameObject("Tool") { hideFlags = HideFlags.HideInHierarchy };
            });
            SceneChanges.MostObjects = most;
            if (hidden != null) Object.DestroyImmediate(hidden);
            Assert.IsFalse(IsDirty());
        }

        /// <summary>Not shown in the Hierarchy, but saved with the scene: the camera of Cinemachine, the storage of Bakery.</summary>
        [Test]
        public void WhatIsHiddenAndSavedCounts([Values(false, true)] bool isRoot)
        {
            GameObject hidden = new GameObject("Hidden", typeof(Light)) { hideFlags = HideFlags.HideInHierarchy };
            if (!isRoot) hidden.transform.SetParent(_hair, false);
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Run(() => hidden.GetComponent<Light>().intensity = 7f);
            Assert.IsTrue(IsDirty());
        }

        /// <summary>A material without a file is saved with the scene, and Unity does not count its changes for that.</summary>
        [Test]
        public void MaterialsAndMeshesOfTheSceneCount([Values("material", "mesh", "another mesh")] string what)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Material material = new Material(cube.GetComponent<Renderer>().sharedMaterial);
            Mesh mesh = Object.Instantiate(cube.GetComponent<MeshFilter>().sharedMesh);
            cube.GetComponent<Renderer>().sharedMaterial = material;
            cube.GetComponent<MeshFilter>().sharedMesh = mesh;
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Color was = material.color;
            Run(() =>
            {
                if (what == "material") material.color = Color.red;
                else if (what == "mesh") mesh.vertices = new Vector3[mesh.vertexCount];
                else
                {
                    Undo.FlushUndoRecordObjects();
                    cube.GetComponent<MeshFilter>().sharedMesh = Object.Instantiate(mesh);
                }
            });
            Assert.IsTrue(IsDirty());
            Undo.PerformUndo();
            Assert.AreEqual(was, material.color);
            Assert.IsTrue(cube != null);
        }

        [Test]
        public void ValuesInThePrefabsInstanceAreSaved([Values(false, true)] bool comparedEarly, [Values(false, true)] bool inTheSameCall)
        {
            Run(() =>
            {
                if (comparedEarly) Undo.FlushUndoRecordObjects();
                Change(77);
                if (inTheSameCall) SnippetCalls.SaveOpenScenes();
            });
            if (!inTheSameCall) EditorSceneManager.SaveOpenScenes();
            Assert.IsFalse(IsDirty());
            EditorSceneManager.OpenScene(ScenePath);
            _hair = GameObject.Find("Avatar").transform.GetChild(0);
            Assert.AreEqual(77, CurrentValue());
        }

        [Test]
        public void ReferencesInThePrefabsInstanceAreSaved(
            [Values("", "Group", "Group, Record", "Ctrl+Z", "Ctrl+Z, Ctrl+Y")] string how)
        {
            PropertyInfo reference = Script.GetProperty("firstSelectedGameObject");
            Object hair = _hair.GetComponent(Script);
            Run(() =>
            {
                if (how.StartsWith("Group")) Undo.IncrementCurrentGroup();
                if (how.EndsWith("Record")) Undo.RecordObject(hair, "Reference");
                reference.SetValue(hair, _hair.parent.gameObject);
            });
            if (how.Contains("Ctrl+Z")) Undo.PerformUndo();
            if (how.Contains("Ctrl+Y")) Undo.PerformRedo();
            EditorSceneManager.SaveOpenScenes();
            EditorSceneManager.OpenScene(ScenePath);
            GameObject avatar = GameObject.Find("Avatar");
            Object saved = (Object)reference.GetValue(avatar.transform.GetChild(0).GetComponent(Script));
            Assert.AreEqual(how == "Ctrl+Z" ? null : avatar, saved);
        }

        [Test]
        public void WhatIsMovedWithUndoIsWhereItWasAfterCtrlZAndCtrlY()
        {
            Transform to = new GameObject("To").transform;
            Transform own = new GameObject("Own").transform;
            to.position = Vector3.one * 3f;
            own.position = new Vector3(1f, 2f, 0f);
            Undo.IncrementCurrentGroup();
            SceneChanges changes = SceneChanges.Watch("Undo.SetTransformParent(own, to, \"Move\");");
            Undo.SetTransformParent(own, to, "Move");
            Undo.RecordObject(own, "Move");
            own.localPosition = Vector3.zero;
            changes.Keep();
            Undo.PerformUndo();
            Assert.IsNull(own.parent);
            Assert.AreEqual(new Vector3(1f, 2f, 0f), own.localPosition);
            Undo.PerformRedo();
            Assert.AreEqual(to, own.parent);
            Assert.AreEqual(Vector3.zero, own.localPosition);
        }

        [Test]
        public void WhatIsChangedAfterASaveIsSavedByTheNext()
        {
            Run(() =>
            {
                Change(20);
                SnippetCalls.SaveOpenScenes();
                Change(77);
                SnippetCalls.SaveOpenScenes();
            });
            EditorSceneManager.OpenScene(ScenePath);
            _hair = GameObject.Find("Avatar").transform.GetChild(0);
            Assert.AreEqual(77, CurrentValue());
        }

        [Test]
        public void ASnippetThatFailsBeforeItSavesHasNotSaved()
        {
            string before = File.ReadAllText(ScenePath);
            Run(() =>
            {
                Change(77);
                if (CurrentValue() == 77) throw new OperationCanceledException();
                SnippetCalls.SaveOpenScenes();
            });
            Assert.IsTrue(IsDirty());
            Assert.AreEqual(before, File.ReadAllText(ScenePath));
        }

        [Test]
        public void ASceneWithoutAFileIsAnErrorInsteadOfADialog()
        {
            Run(() =>
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("New");
                Assert.Throws<InvalidOperationException>(() => SnippetCalls.SaveOpenScenes());
            });
        }

        [Test]
        public void OneStepOfUndoTakesBackOneCall()
        {
            Run(() => Change(20));
            Run(() =>
            {
                Change(77);
                _hair.localPosition = Vector3.up;
                new GameObject("New").transform.SetParent(_hair, false);
            });
            Assert.AreEqual("AI edit", Undo.GetCurrentGroupName());
            Undo.PerformUndo();
            Assert.AreEqual(20, CurrentValue());
            Assert.AreEqual(Vector3.zero, _hair.localPosition);
            Assert.AreEqual(0, _hair.childCount);
            Undo.PerformUndo();
            Assert.AreNotEqual(20, CurrentValue());
        }

        private string Look(GameObject panel)
        {
            GameObject go = _hair.gameObject;
            return string.Join(" ", go.name, go.tag, go.layer, go.activeSelf, GameObjectUtility.GetStaticEditorFlags(go),
                _hair.localPosition, _hair.localRotation, _hair.localScale, ((RectTransform)panel.transform).sizeDelta,
                panel.activeSelf, CurrentValue(), go.GetComponent<Light>().intensity, RenderSettings.fog);
        }

        /// <summary>Undo compares only a part of a large scene, and nothing more after a while in a long snippet.</summary>
        [Test]
        public void WhatUnityDoesNotCompareIsTakenBackAsWell(
            [Values("name", "tag", "layer", "active", "static", "place", "turned", "size", "script", "light", "fog", "all")] string change,
            [Values(false, true)] bool inALongSnippet)
        {
            GameObject panel = new GameObject("Panel", typeof(RectTransform));
            for (int i = 0; i < 5; i++) new GameObject("Mesh" + i, typeof(MeshFilter));
            Run(() => new GameObject("Before"));
            string before = Look(panel);
            int mostObjects = SceneChanges.MostObjects;
            long mostMilliseconds = SceneChanges.MostMilliseconds;
            try
            {
                SceneChanges.MostObjects = 4; // the script, the lighting (2), the light
                if (inALongSnippet) SceneChanges.MostMilliseconds = 0;
                Run(() =>
                {
                    if (inALongSnippet) SnippetCalls.IncrementCurrentGroup();
                    bool all = change == "all";
                    if (all || change == "name") _hair.name = "Bangs";
                    if (all || change == "tag") _hair.tag = "EditorOnly";
                    if (all || change == "layer") _hair.gameObject.layer = 2;
                    if (all || change == "active") _hair.gameObject.SetActive(false);
                    if (all || change == "active") panel.SetActive(false);
                    if (all || change == "static") _hair.gameObject.isStatic = true;
                    if (all || change == "place") _hair.localPosition = Vector3.up;
                    if (all || change == "turned") _hair.localEulerAngles = Vector3.up * 90f;
                    if (all || change == "size") ((RectTransform)panel.transform).sizeDelta = Vector2.one;
                    // In a long snippet, the values of components are kept only.
                    if (change == "script" || all && !inALongSnippet) Change(77);
                    if (change == "light" || all && !inALongSnippet) _hair.GetComponent<Light>().intensity = 7f;
                    if (change == "fog" || all && !inALongSnippet) RenderSettings.fog = !RenderSettings.fog;
                });
            }
            finally
            {
                SceneChanges.MostObjects = mostObjects;
                SceneChanges.MostMilliseconds = mostMilliseconds;
            }
            string after = Look(panel);
            Assert.AreNotEqual(before, after);
            Assert.IsTrue(IsDirty());
            if (inALongSnippet && (change == "script" || change == "light" || change == "fog")) return;
            Undo.PerformUndo();
            Assert.AreEqual(before, Look(panel));
            Assert.IsNotNull(GameObject.Find("Before"));
            Undo.PerformRedo();
            Assert.AreEqual(after, Look(panel));
        }

        [Test]
        public void CtrlZDoesNotTakeBackTheStepBeforeWhenItCannotTakeBackTheLast(
            [Values("mesh", "order", "component of another tool", "another scene")] string change)
        {
            for (int i = 0; i < 5; i++) new GameObject("Mesh" + i, typeof(MeshFilter));
            MeshFilter filter = GameObject.Find("Mesh0").GetComponent<MeshFilter>();
            Mesh mesh = new Mesh();
            Scene other = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            Run(() => new GameObject("Before"));
            int most = SceneChanges.MostObjects;
            try
            {
                SceneChanges.MostObjects = 4;
                Run(() =>
                {
                    if (change == "mesh") filter.sharedMesh = mesh;
                    else if (change == "order") filter.transform.SetAsLastSibling();
                    else if (change == "another scene") SceneManager.MoveGameObjectToScene(filter.gameObject, other);
                    else filter.gameObject.AddComponent<Camera>();
                });
            }
            finally
            {
                SceneChanges.MostObjects = most;
            }
            Undo.PerformUndo();
            Assert.AreEqual(change == "mesh" ? mesh : null, filter.sharedMesh);
            Assert.AreEqual(change == "component of another tool", filter.GetComponent<Camera>() != null);
            Assert.IsNotNull(GameObject.Find("Before"));
            Undo.PerformUndo();
            Assert.IsNull(GameObject.Find("Before"));
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void AddedComponentsAreGoneAfterCtrlZAndThereAfterCtrlY(
            [Values("one", "two", "with another", "replaced", "in the instance", "by type", "on a new object")] string what,
            [Values(false, true)] bool inALongSnippet)
        {
            GameObject go = what == "in the instance" ? _hair.gameObject : new GameObject("Plain", typeof(Light));
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            string before = Places();
            long most = SceneChanges.MostMilliseconds;
            if (inALongSnippet) SceneChanges.MostMilliseconds = 0;
            Run(() =>
            {
                if (inALongSnippet) SnippetCalls.IncrementCurrentGroup();
                if (what == "replaced") SnippetCalls.DestroyImmediate(go.GetComponent<Light>());
                if (what == "on a new object") go = new GameObject("New");
                if (what == "with another") go.AddComponentWithUndo<FixedJoint>().breakForce = 7f;
                else if (what == "by type") Assert.IsInstanceOf<Camera>(go.AddComponentWithUndo(typeof(Camera)));
                else go.AddComponentWithUndo<Camera>().depth = 7f;
                if (what == "two") go.AddComponentWithUndo<Rigidbody>();
            });
            SceneChanges.MostMilliseconds = most;
            string after = Places();
            Assert.AreNotEqual(before, after);
            for (int i = 0; i < 2; i++)
            {
                Undo.PerformUndo();
                Assert.AreEqual(before, Places());
                Undo.PerformRedo();
                Assert.AreEqual(after, Places());
            }
            if (what == "with another") Assert.AreEqual(7f, go.GetComponent<FixedJoint>().breakForce);
            Assert.IsTrue(IsDirty());
        }

        [Test]
        public void WhatIsNoOlderObjectOfTheSceneGetsItsComponentWithoutUndo([Values("nobody watches", "hidden", "prefab")] string where)
        {
            GameObject go = where == "prefab" ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("Plain");
            if (where == "hidden") go.hideFlags = HideFlags.HideAndDontSave;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            if (where == "nobody watches") Assert.IsNotNull(go.AddComponentWithUndo<Camera>());
            else Run(() => Assert.IsNotNull(go.AddComponentWithUndo<Camera>()));
            Undo.RevertAllDownToGroup(group);
            Assert.IsNotNull(go.GetComponent<Camera>());
            Assert.Throws<ArgumentNullException>(() => SnippetCalls.AddComponent(go, null));
            if (where == "prefab") PrefabUtility.UnloadPrefabContents(go);
            else Object.DestroyImmediate(go);
        }

        [Test]
        public void WhatHasChangedPlacesKeepsTheOrderOfTheSnippet()
        {
            Transform top = new GameObject("Top").transform;
            foreach (string name in new[] { "A", "B", "C" }) new GameObject(name).transform.SetParent(top, false);
            Transform child = new GameObject("Child").transform;
            child.SetParent(top.GetChild(0), false);
            string before = Places(), after = null;
            Run(() =>
            {
                child.SetParent(top, false);
                top.GetChild(0).SetParent(child, false);
                child.SetSiblingIndex(1);
                after = Places();
            });
            Assert.AreEqual(after, Places());
            Undo.PerformUndo();
            Assert.AreEqual(before, Places());
            Undo.PerformRedo();
            Assert.AreEqual(after, Places());
        }

        /// <summary>For a program, neither does the scene count as changed nor is there a step.</summary>
        [Test]
        public void WhatIsDoneToAnInstanceForAProgramIsSavedAndTakenBack(
            [Values("unpack", "revert", "revert with more in it", "save", "save new", "by a tool")] string what)
        {
            GameObject avatar = _hair.root.gameObject;
            GameObject other = new GameObject("Other");
            if (what == "revert") Undo.AddComponent<Camera>(avatar);
            if (what == "revert with more in it") Undo.SetTransformParent(other.transform, _hair, "Older");
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            string before = Places();
            GameObject changed = what.StartsWith("save") ? other : avatar;
            int wasIn = InstanceOf(changed);
            Run(() =>
            {
                if (what == "unpack") SnippetCalls.UnpackPrefabInstance(avatar, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                else if (what == "by a tool") PrefabUtility.UnpackPrefabInstance(avatar, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                else if (what.StartsWith("revert")) SnippetCalls.RevertPrefabInstance(avatar, InteractionMode.AutomatedAction);
                else
                {
                    if (what == "save new") (changed = new GameObject("New")).transform.position = Vector3.up;
                    if (what == "save new") other.transform.SetParent(changed.transform, true);
                    SnippetCalls.SaveAsPrefabAssetAndConnect(changed, Folder + "/Saved.prefab", InteractionMode.AutomatedAction);
                }
            });
            Assert.IsTrue(IsDirty());
            string after = Places();
            Assert.AreEqual(what.StartsWith("revert"), InstanceOf(changed) == wasIn);
            Undo.PerformUndo();
            if (what == "by a tool") return; // kept, and a step of its own
            Assert.AreEqual(before, Places());
            Assert.AreEqual(wasIn != 0, InstanceOf(what.StartsWith("save") ? other : avatar) != 0);
            Undo.PerformRedo();
            Assert.AreEqual(after, Places());
            if (what != "revert with more in it") return;
            Undo.PerformUndo();
            Undo.PerformUndo();
            Assert.IsNull(other.transform.parent);
            Undo.PerformRedo();
            Assert.AreEqual(before, Places());
        }

        [TestCase(InteractionMode.AutomatedAction)]
        [TestCase(InteractionMode.UserAction)]
        public void AnInvalidRevertDoesNotStartAnUndoStep(InteractionMode action)
        {
            Light inherited = _hair.GetComponent<Light>();
            Assert.IsFalse(PrefabUtility.IsAddedComponentOverride(inherited));
            Assert.IsFalse(IsDirty());
            Run(() =>
            {
                int group = Undo.GetCurrentGroup();
                var error = Assert.Throws<ArgumentException>(() => SnippetCalls.RevertAddedComponent(inherited, action));
                Assert.AreEqual("component", error.ParamName);
                error = Assert.Throws<ArgumentException>(() => SnippetCalls.RevertAddedGameObject(_hair.gameObject, action));
                Assert.AreEqual("gameObject", error.ParamName);
                Assert.AreEqual(group, Undo.GetCurrentGroup());
            });
            Assert.IsFalse(IsDirty());
        }

        [Test]
        public void RevertingAnAddedComponentKeepsItsValuesForUndo()
        {
            GameObject avatar = _hair.root.gameObject;
            BoxCollider added = avatar.AddComponent<BoxCollider>();
            Vector3 size = new Vector3(2, 3, 4);
            added.size = size;
            Assert.IsTrue(EditorSceneManager.SaveScene(SceneManager.GetActiveScene()));
            Assert.IsTrue(PrefabUtility.IsAddedComponentOverride(added));
            Run(() => SnippetCalls.RevertAddedComponent(added, InteractionMode.AutomatedAction));
            Assert.IsTrue(avatar.GetComponent<BoxCollider>() == null);
            Assert.IsTrue(IsDirty());
            Undo.PerformUndo();
            BoxCollider restored = avatar.GetComponent<BoxCollider>();
            Assert.IsTrue(PrefabUtility.IsAddedComponentOverride(restored));
            Assert.AreEqual(size, restored.size);
            Undo.PerformRedo();
            Assert.IsTrue(avatar.GetComponent<BoxCollider>() == null);
        }

        [UnityTest]
        public System.Collections.IEnumerator RevertingAnAddedChildKeepsItsHierarchyForUndo()
        {
            EvalService.Init();
            GameObject hat = new GameObject("Hat");
            hat.transform.SetParent(_hair, false);
            new GameObject("Pin").transform.SetParent(hat.transform, false);
            hat.transform.localPosition = Vector3.up;
            Assert.IsTrue(EditorSceneManager.SaveScene(SceneManager.GetActiveScene()));
            Assert.IsTrue(PrefabUtility.IsAddedGameObjectOverride(hat));
            const string code = "PrefabUtility.RevertAddedGameObject(gameObject: GameObject.Find(\"Hat\"), " +
                "action: InteractionMode.AutomatedAction);";
            using (var limit = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(30)))
            {
                var run = EvalService.RunAsync(code, false, limit.Token, null);
                while (!run.IsCompleted) yield return null;
                run.GetAwaiter().GetResult();
            }
            Assert.IsTrue(_hair.Find("Hat") == null);
            Assert.IsTrue(IsDirty());
            Undo.PerformUndo();
            Assert.IsTrue(_hair.Find("Hat/Pin") != null);
            Assert.AreEqual(Vector3.up, _hair.Find("Hat").localPosition);
            Undo.PerformRedo();
            Assert.IsTrue(_hair.Find("Hat") == null);
        }

        private static int InstanceOf(GameObject go)
        {
            Object instance = PrefabUtility.GetPrefabInstanceHandle(go);
            return instance != null ? instance.GetInstanceID() : 0;
        }

        /// <summary>Code like "take the last step back, and do this in its place".</summary>
        [Test]
        public void WhatComesAfterPerformUndoIsAStepLikeAnyOther([Values(false, true)] bool changedBefore)
        {
            Run(() => Change(20));
            Run(() => _hair.localPosition = Vector3.up);
            Run(() =>
            {
                if (changedBefore) _hair.name = "Bangs";
                SnippetCalls.PerformUndo();
                Assert.AreEqual(Vector3.zero, _hair.localPosition);
                Change(77);
                new GameObject("New").transform.SetParent(_hair, false);
            }, "Undo.PerformUndo();");
            Assert.AreEqual(changedBefore ? "Bangs" : "Hair", _hair.name);
            Assert.AreEqual(1, _hair.childCount);
            Assert.IsTrue(IsDirty());
            Undo.PerformUndo();
            // With a change of its own before, the code can be a test of what Ctrl+Z does: Undo hears nothing.
            Assert.AreEqual(changedBefore ? 1 : 0, _hair.childCount);
            if (!changedBefore) Assert.AreEqual(20, CurrentValue());
            if (!changedBefore) Undo.PerformUndo();
            Assert.AreNotEqual(20, CurrentValue());
        }

        /// <summary>The code of a tool puts a step together, the snippet looks at what Ctrl+Z makes of it.</summary>
        [Test]
        public void ATestOfUndoSeesWhatUnityDoes()
        {
            Run(() => Change(20));
            Run(() =>
            {
                Transform t = new GameObject("Test").transform;
                Undo.RecordObject(t, "Of the tool");
                t.localPosition = Vector3.up;
                Undo.FlushUndoRecordObjects();
                SnippetCalls.PerformUndo();
                Assert.IsTrue(t != null);
                Assert.AreEqual(Vector3.zero, t.localPosition);
                SnippetCalls.DestroyImmediate(t.gameObject);
            }, "Undo.PerformUndo();");
            Undo.PerformUndo();
            Assert.AreNotEqual(20, CurrentValue()); // nothing is left of it, not even a step
        }

        /// <summary>Code that takes everything back only when something goes wrong.</summary>
        [Test]
        public void WhatIsThereForAFailureChangesNothing(
            [Values("Undo.RevertAllDownToGroup(g);", "Undo.RevertAllInCurrentGroup();", "Undo.PerformUndo();")] string code)
        {
            Run(() => Change(20));
            Run(() => Change(77), code);
            Undo.PerformUndo();
            Assert.AreEqual(code.Contains("Perform") ? 77 : 20, CurrentValue());
            Undo.PerformUndo();
            Assert.AreNotEqual(77, CurrentValue());
        }

        /// <summary>Then the code destroys and moves plainly, see SceneChanges._takesBack.</summary>
        [Test]
        public void ATakeBackThatNeverComesDoesNotBreakTheStepsBefore([Values("destroys", "moves", "moves with Undo")] string what)
        {
            Transform parent = new GameObject("Parent").transform;
            Transform stays = new GameObject("Stays").transform;
            Transform other = new GameObject("Other").transform;
            other.SetParent(parent, false);
            Undo.IncrementCurrentGroup();
            Undo.SetTransformParent(stays, parent, "Older");
            string before = Places();
            Run(() =>
            {
                if (what == "destroys") SnippetCalls.DestroyImmediate(other.gameObject);
                else if (what == "moves") other.SetParent(_hair, false);
                else SnippetCalls.SetTransformParent(other, _hair, "Move");
            }, "Undo.PerformUndo();");
            string after = Places();
            Undo.PerformUndo();
            Assert.AreEqual(what == "moves with Undo" ? before : after, Places());
            Undo.PerformUndo();
            if (what == "moves with Undo") Assert.IsNull(stays.parent);
            for (int i = 0; i < 3; i++) Undo.PerformRedo();
            Assert.AreEqual(after, Places());
        }

        [Test]
        public void WhatAToolTakesBackCanBeBroughtBack([Values("", "Undo.PerformUndo();")] string code)
        {
            Transform parent = new GameObject("Parent").transform;
            Transform other = new GameObject("Other").transform;
            Undo.IncrementCurrentGroup();
            Undo.SetTransformParent(other, parent, "Older");
            string before = Places();
            Run(Undo.PerformUndo, code);
            Assert.IsNull(other.parent);
            Undo.PerformRedo();
            Assert.AreEqual(before, Places());
        }

        [Test]
        public void OnlyWhatComesAfterGetCurrentGroupIsRevertedToIt([Values(false, true)] bool inALongSnippet)
        {
            long most = SceneChanges.MostMilliseconds;
            if (inALongSnippet) SceneChanges.MostMilliseconds = 0;
            Run(() =>
            {
                if (inALongSnippet) SnippetCalls.IncrementCurrentGroup();
                Transform before = new GameObject("Before").transform;
                int group = SnippetCalls.GetCurrentGroup();
                Assert.AreEqual(group, SnippetCalls.GetCurrentGroup());
                new GameObject("After").transform.SetParent(before, false);
                _hair.gameObject.AddComponentWithUndo<Camera>();
                SnippetCalls.RevertAllDownToGroup(group);
                Assert.IsTrue(before != null);
                Assert.AreEqual(0, before.childCount);
                Assert.IsTrue(_hair.GetComponent<Camera>() == null);
                before.name = "Still there";
            });
            SceneChanges.MostMilliseconds = most;
            Assert.IsNotNull(GameObject.Find("Still there"));
            Undo.PerformUndo();
            Assert.AreEqual(1, SceneManager.GetActiveScene().rootCount);
        }

        [Test]
        public void WhatTheSnippetTakesBackItselfIsItsWholeStep(
            [Values("undo", "undo and redo", "revert", "revert to a group", "revert its last group")] string how)
        {
            Run(() => Change(20));
            Run(() =>
            {
                SnippetCalls.PerformUndo();
                SnippetCalls.PerformRedo();
                Assert.AreEqual(20, CurrentValue());
                int group = SnippetCalls.GetCurrentGroup();
                if (how.EndsWith("last group")) _hair.localPosition = Vector3.up;
                if (how.EndsWith("last group")) SnippetCalls.IncrementCurrentGroup();
                new GameObject("New");
                SnippetCalls.SetTransformParent(new GameObject("Another").transform, _hair, "Move");
                _hair.name = "Bangs";
                if (how.StartsWith("undo")) SnippetCalls.PerformUndo();
                else if (how == "revert to a group") SnippetCalls.RevertAllDownToGroup(group);
                else SnippetCalls.RevertAllInCurrentGroup();
                Assert.AreEqual("Hair 0 1", _hair.name + " " + _hair.childCount + " " + SceneManager.GetActiveScene().rootCount);
                if (how.EndsWith("redo")) SnippetCalls.PerformRedo();
            }, "Undo.PerformUndo();");
            Assert.AreEqual(how.EndsWith("redo") ? "Bangs" : "Hair", _hair.name);
            Assert.AreEqual(how.EndsWith("last group") ? Vector3.up : Vector3.zero, _hair.localPosition);
            Assert.AreEqual(20, CurrentValue());
        }

        /// <summary>Compiled code destroys without Undo. An older step around it would lose objects then, or Unity crashes.</summary>
        [Test]
        public void WhatAToolDestroysDoesNotBreakTheStepsBefore([Values("tool", "after an await", "tool after an await")] string by)
        {
            Transform parent = new GameObject("Parent").transform;
            Transform stays = new GameObject("Stays").transform;
            GameObject goes = new GameObject("Goes");
            goes.transform.SetParent(parent, false);
            Undo.IncrementCurrentGroup();
            Undo.SetTransformParent(stays, parent, "Older");
            Undo.IncrementCurrentGroup();
            SceneChanges changes = SceneChanges.Watch("");
            if (by.EndsWith("await")) changes.Wait();
            if (by.EndsWith("tool after an await")) Undo.FlushUndoRecordObjects(); // as at the end of a frame
            if (by.StartsWith("tool")) Object.DestroyImmediate(goes);
            else SnippetCalls.DestroyImmediate(goes);
            changes.Keep();
            for (int i = 0; i < 3; i++) Undo.PerformUndo();
            for (int i = 0; i < 3; i++) Undo.PerformRedo();
            Assert.IsTrue(stays != null && parent != null);
            Assert.AreEqual(parent, stays.parent);
            Assert.AreEqual(1, parent.childCount);
        }

        /// <summary>From then on everything is as in Unity, but what changes is kept all the same.</summary>
        [Test]
        public void WhenLookingForChangesTakesTooLongItSaysSoOnceAndKeepsThem()
        {
            Transform parent = new GameObject("Parent").transform;
            GameObject goes = new GameObject("Goes");
            Run(() => goes.transform.SetParent(parent, false));
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            long most = SceneChanges.MostMilliseconds, last = SceneChanges.LastMilliseconds;
            LogAssert.Expect(LogType.Warning, new Regex("too long"));
            try
            {
                SceneChanges.MostMilliseconds = SceneChanges.LastMilliseconds = 0;
                Run(() =>
                {
                    _hair.name = "Bangs";
                    SnippetCalls.IncrementCurrentGroup(); // the time is over
                    SnippetCalls.IncrementCurrentGroup();
                    SnippetCalls.DestroyImmediate(goes);
                    parent.gameObject.AddComponentWithUndo<Camera>();
                    Change(77);
                });
            }
            finally
            {
                SceneChanges.MostMilliseconds = most;
                SceneChanges.LastMilliseconds = last;
            }
            LogAssert.NoUnexpectedReceived();
            Assert.IsTrue(IsDirty());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            EditorSceneManager.OpenScene(ScenePath);
            _hair = GameObject.Find("Avatar").transform.GetChild(0);
            Assert.AreEqual("Bangs 77", _hair.name + " " + CurrentValue());
            Assert.IsNotNull(GameObject.Find("Parent").GetComponent<Camera>());
            Assert.AreEqual(0, GameObject.Find("Parent").transform.childCount);
        }

        /// <summary>While a snippet waits, the user goes on, and so do other snippets.</summary>
        [Test]
        public void WhatOthersDoWhileASnippetWaitsStaysTheirStep(
            [Values("", "Undo.PerformUndo();")] string code, [Values(false, true)] bool takenBackMeanwhile)
        {
            Transform to = new GameObject("To").transform;
            Transform moved = new GameObject("Moved").transform;
            Undo.IncrementCurrentGroup();
            SceneChanges waiting = SceneChanges.Watch(code);
            waiting.Wait();
            Run(() =>
            {
                moved.SetParent(to, false);
                new GameObject("New").transform.SetParent(to, false);
            });
            Assert.AreEqual(2, to.childCount);
            if (takenBackMeanwhile) Undo.PerformUndo();
            waiting.Keep();
            if (!takenBackMeanwhile) Undo.PerformUndo();
            Assert.AreEqual(0, to.childCount);
            Assert.IsNull(moved.parent);
            Undo.PerformRedo();
            Assert.AreEqual(to, moved.parent);
            Assert.AreEqual(2, to.childCount);
        }

        /// <summary>To save, the waiting one looks for what it has changed as well, and what the other has done is not that.</summary>
        [Test]
        public void ASaveWhileAnotherSnippetWaitsKeepsTheStepsBefore(
            [Values("destroys", "moves", "moves with Undo", "a tool destroys", "a tool moves")] string what)
        {
            Transform parent = new GameObject("Parent").transform;
            Transform other = new GameObject("Other").transform;
            string first = Places();
            Undo.IncrementCurrentGroup();
            Undo.SetTransformParent(other, parent, "Older");
            string before = Places();
            Undo.IncrementCurrentGroup();
            SceneChanges waiting = SceneChanges.Watch("");
            waiting.Wait();
            Run(() =>
            {
                if (what == "destroys") SnippetCalls.DestroyImmediate(other.gameObject);
                else if (what == "moves") other.SetParent(_hair, false);
                else if (what == "moves with Undo") SnippetCalls.SetTransformParent(other, _hair, "Move");
                else if (what == "a tool destroys") Undo.DestroyObjectImmediate(other.gameObject);
                else Undo.SetTransformParent(other, _hair, "Move");
                SnippetCalls.SaveOpenScenes();
            });
            string after = Places();
            waiting.Keep();
            Undo.PerformUndo();
            Assert.AreEqual(before, Places());
            Undo.PerformUndo();
            Assert.AreEqual(first, Places());
            Undo.PerformRedo();
            Undo.PerformRedo();
            Assert.AreEqual(after, Places());
        }

        [Test]
        public void TheStepHasTheNameThatTheSnippetGivesIt(
            [Values("RecordObject", "RegisterCreatedObjectUndo", "SetTransformParent", "SetCurrentGroupName")] string by)
        {
            Run(() =>
            {
                _hair.localPosition = Vector3.up;
                if (by == "RecordObject") SnippetCalls.RecordObject(_hair, "Dress up");
                else if (by == "RegisterCreatedObjectUndo") SnippetCalls.RegisterCreatedObjectUndo(new GameObject("New"), "Dress up");
                else if (by == "SetTransformParent") SnippetCalls.SetTransformParent(new GameObject("New").transform, _hair, "Dress up");
                else
                {
                    SnippetCalls.RecordObject(_hair, "Another name");
                    SnippetCalls.SetCurrentGroupName("Dress up");
                }
                _hair.name = "Bangs";
                new GameObject("Another");
            });
            Assert.AreEqual("Dress up", Undo.GetCurrentGroupName());
            Undo.PerformUndo();
            Assert.AreEqual("Hair", _hair.name);
            Assert.AreEqual(Vector3.zero, _hair.localPosition);
            Assert.AreEqual(1, SceneManager.GetActiveScene().rootCount);
        }

        /// <summary>
        /// Most methods of Undo take down what is around an object. Told only after that of what the
        /// code has put there, Undo loses objects, or Unity crashes.
        /// </summary>
        [Test]
        public void UndoIsToldFirstOfWhatTheSnippetHasPutSomewhere(
            [Values("made", "put in", "taken out", "destroyed")] string change,
            [Values("AddComponent", "DestroyObjectImmediate", "RegisterCompleteObjectUndo", "RegisterFullObjectHierarchyUndo", "SetTransformParent")] string call,
            [Values(false, true)] bool inALongSnippet)
        {
            Transform old = new GameObject("Old", typeof(Light)).transform;
            Transform now = new GameObject("Now", typeof(Light)).transform;
            Transform moved = new GameObject("Moved").transform;
            Transform another = new GameObject("Another").transform;
            Transform at = change == "taken out" || change == "destroyed" ? old : now;
            moved.SetParent(old, false);
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            string before = Places();
            string after = null;
            long most = SceneChanges.MostMilliseconds;
            try
            {
                if (inALongSnippet) SceneChanges.MostMilliseconds = 0;
                Run(() =>
                {
                    SnippetCalls.IncrementCurrentGroup();
                    if (change == "made") new GameObject("New").transform.SetParent(now, false);
                    else if (change == "put in") moved.SetParent(now, false);
                    else if (change == "taken out") moved.SetParent(null, false);
                    else SnippetCalls.DestroyImmediate(moved.gameObject);
                    if (call == "AddComponent") SnippetCalls.AddComponent<Camera>(at.gameObject);
                    else if (call == "DestroyObjectImmediate") SnippetCalls.DestroyObjectImmediate(at.GetComponent<Light>());
                    else if (call == "RegisterCompleteObjectUndo") SnippetCalls.RegisterCompleteObjectUndo(at.gameObject, "Object");
                    else if (call == "RegisterFullObjectHierarchyUndo") SnippetCalls.RegisterFullObjectHierarchyUndo(at.gameObject, "Hierarchy");
                    else SnippetCalls.SetTransformParent(another, at, "Move");
                    after = Places();
                });
            }
            finally
            {
                SceneChanges.MostMilliseconds = most;
            }
            Assert.AreEqual(after, Places());
            for (int i = 0; i < 2; i++)
            {
                Undo.PerformUndo();
                Assert.AreEqual(before, Places());
                Undo.PerformRedo();
                Assert.AreEqual(after, Places());
            }
        }

        /// <summary>Unity saves it only then.</summary>
        [Test]
        public void AnAssetThatTheSnippetHasRecordedCountsAsChanged([Values("at once", "after something else", "after a save")] string when)
        {
            AnimationClip clip = new AnimationClip { frameRate = 60 };
            AssetDatabase.CreateAsset(clip, Folder + "/Clip.anim");
            AssetDatabase.SaveAssetIfDirty(clip);
            Run(() =>
            {
                SnippetCalls.RecordObject(clip, "Rate");
                if (when == "after something else") SnippetCalls.DestroyImmediate(_hair.GetComponent<Light>());
                if (when == "after a save") SnippetCalls.SaveOpenScenes();
                clip.frameRate = 12;
            });
            Assert.IsTrue(EditorUtility.IsDirty(clip));
            Undo.PerformUndo();
            Assert.AreEqual(60f, clip.frameRate);
        }

        [Test]
        public void GroupsOfTheSnippetBecomeOneStep()
        {
            Run(() =>
            {
                _hair.name = "Bangs";
                Undo.IncrementCurrentGroup();
                Undo.RecordObject(_hair, "Move");
                _hair.localPosition = Vector3.up;
            });
            Undo.PerformUndo();
            Assert.AreEqual("Hair", _hair.name);
            Assert.AreEqual(Vector3.zero, _hair.localPosition);
        }

        [Test]
        public void WhatIsPutIntoANewObjectLaterIsNotDestroyedWithIt([Values(false, true)] bool inTheSameCall)
        {
            Transform avatar = _hair.parent;
            GameObject made = null;
            Run(() =>
            {
                made = new GameObject("New");
                SnippetCalls.SaveOpenScenes();
                if (inTheSameCall) avatar.SetParent(made.transform);
            });
            if (!inTheSameCall) Run(() => avatar.SetParent(made.transform));
            Undo.PerformUndo();
            Undo.PerformUndo();
            Assert.IsTrue(avatar != null);
        }

        [Test]
        public void WhatHasMovedIsNeitherDestroyedNorPutElsewhere(
            [Values("below old", "below new", "to another scene", "out of what is gone")] string where,
            [Values(false, true)] bool comparedEarly)
        {
            PrefabUtility.UnpackPrefabInstance(_hair.root.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            _hair.root.position = Vector3.right * 3;
            _hair.position = new Vector3(1, 2, 0);
            GameObject other = new GameObject("Other");
            other.transform.position = Vector3.right * 5;
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Run(() =>
            {
                if (where == "below new") other = new GameObject("New");
                if (where == "out of what is gone")
                {
                    GameObject avatar = _hair.parent.gameObject;
                    _hair.SetParent(null, true);
                    SnippetCalls.DestroyImmediate(avatar);
                }
                else if (where == "to another scene")
                {
                    _hair.SetParent(null, true);
                    SceneManager.MoveGameObjectToScene(_hair.gameObject,
                        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive));
                }
                else _hair.SetParent(other.transform, true);
                if (comparedEarly) Undo.IncrementCurrentGroup();
            });
            Undo.PerformUndo();
            Assert.IsTrue(_hair != null);
            Assert.AreEqual(1f, _hair.position.x, 0.0001f);
        }

        [UnityTest]
        public System.Collections.IEnumerator APrivateUndoLeavesBothStepsIntact()
        {
            EvalService.Init();
            new GameObject("Hat");
            Run(() => _hair.localPosition = Vector3.up);
            const string code = "class EditorCommand { static class Undo { public static void PerformUndo() {} } " +
                "public static void Execute() { Undo.PerformUndo(); " +
                "UnityEngine.Object.DestroyImmediate(UnityEngine.GameObject.Find(\"Hat\")); } }";
            using (var limit = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(30)))
            {
                var run = EvalService.RunAsync(code, false, limit.Token, null);
                while (!run.IsCompleted) yield return null;
                run.GetAwaiter().GetResult();
            }
            Assert.IsTrue(GameObject.Find("Hat") == null);
            Undo.PerformUndo();
            Assert.IsTrue(GameObject.Find("Hat") != null);
            Assert.AreEqual(Vector3.up, _hair.localPosition);
            Undo.PerformUndo();
            Assert.AreEqual(Vector3.zero, _hair.localPosition);
        }

        [UnityTest]
        public System.Collections.IEnumerator APreviewDoesNotDeleteTheObject()
        {
            EvalService.Init();
            var hat = new GameObject("Hat");
            const string code = "#if false\nusing U = UnityEngine.Object;\n#else\nusing U = Preview;\n#endif\n" +
                "class Preview { public static void DestroyImmediate(UnityEngine.GameObject go) { go.name = \"Kept\"; } }\n" +
                "class EditorCommand { public static void Execute() { U.DestroyImmediate(UnityEngine.GameObject.Find(\"Hat\")); } }";
            using (var limit = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(30)))
            {
                var run = EvalService.RunAsync(code, false, limit.Token, null);
                while (!run.IsCompleted) yield return null;
                run.GetAwaiter().GetResult();
            }
            Assert.IsTrue(hat != null);
            Assert.AreEqual("Kept", hat.name);
        }

        [UnityTest]
        public System.Collections.IEnumerator DeletionFromSourceCanBeUndone()
        {
            EvalService.Init();
            new GameObject("Hat").transform.position = Vector3.up;
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            foreach (string start in new[] { "using UObj = UnityEngine.Object; UObj.", "using static UnityEngine.Object; " })
            {
                using (var limit = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(30)))
                {
                    var run = EvalService.RunAsync(start + "DestroyImmediate(GameObject.Find(\"Hat\"));", false, limit.Token, null);
                    while (!run.IsCompleted) yield return null;
                    run.GetAwaiter().GetResult();
                }
                Assert.IsTrue(GameObject.Find("Hat") == null);
                Undo.PerformUndo();
                Assert.AreEqual(Vector3.up, GameObject.Find("Hat").transform.position);
                Undo.PerformRedo();
                Assert.IsTrue(GameObject.Find("Hat") == null);
                Undo.PerformUndo();
            }
        }

        [Test]
        public void WhatIsDestroyedComesBackWithCtrlZ([Values("object", "component", "instance")] string what)
        {
            Transform avatar = _hair.parent;
            int was = 0;
            Run(() =>
            {
                was = CurrentValue();
                avatar.position = Vector3.up;
            });
            GameObject other = new GameObject("Other");
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Object gone = what == "object" ? _hair.gameObject : what == "component" ? _hair.GetComponent<Light>() : (Object)avatar.gameObject;
            Run(() =>
            {
                other.transform.position = Vector3.right;
                SnippetCalls.DestroyImmediate(gone);
                Assert.IsTrue(gone == null);
                other.transform.position = Vector3.right * 2;
                other.name = "Another";
            });
            Undo.PerformUndo();
            Assert.IsTrue(gone != null && _hair.parent == avatar && _hair.GetComponent<Light>() != null);
            Assert.AreEqual(was, CurrentValue());
            Assert.AreEqual(Vector3.zero, other.transform.position);
            Assert.AreEqual("Other", other.name);
            Undo.PerformRedo();
            Assert.IsTrue(gone == null);
            Assert.AreEqual(Vector3.right * 2, other.transform.position);
            Assert.AreEqual("Another", other.name);
        }

        [Test]
        public void WhatTheSnippetHasMadeAndDestroyedDoesNotComeBack()
        {
            Run(() =>
            {
                GameObject helper = new GameObject("Helper");
                helper.transform.SetParent(_hair, false);
                _hair.localPosition = Vector3.up;
                SnippetCalls.DestroyImmediate(helper);
            });
            Undo.PerformUndo();
            Assert.AreEqual(0, _hair.childCount);
            Assert.AreEqual(Vector3.zero, _hair.localPosition);
        }

        /// <summary>Without SceneMoves, "Moved" is lost, or Unity crashes.</summary>
        [Test]
        public void WhatHasMovedAndTheStepBeforeAreTakenBackAndComeBack(
            [Values("in the new parent", "in the old parent")] string where,
            [Values("component added", "component destroyed", "put in", "destroyed")] string step)
        {
            Transform old = new GameObject("Old", typeof(Light)).transform;
            Transform now = new GameObject("Now", typeof(Light)).transform;
            Transform moved = new GameObject("Moved").transform;
            new GameObject("Child").transform.SetParent(old, false);
            new GameObject("Child").transform.SetParent(now, false);
            moved.SetParent(old, false);
            GameObject at = where == "in the new parent" ? now.gameObject : old.gameObject;
            Undo.IncrementCurrentGroup();
            if (step == "component added") Undo.AddComponent<Camera>(at);
            else if (step == "component destroyed") Undo.DestroyObjectImmediate(at.GetComponent<Light>());
            else if (step == "put in") Undo.SetTransformParent(new GameObject("Put in").transform, at.transform, "Put in");
            else Undo.DestroyObjectImmediate(at.transform.Find("Child").gameObject);
            Run(() => moved.SetParent(now, false));
            int children = now.childCount;
            Undo.PerformUndo();
            Assert.IsTrue(moved != null && moved.parent == old && moved == old.Find("Moved"));
            Assert.AreEqual(children - 1, now.childCount);
            Undo.PerformUndo();
            Assert.IsTrue(moved != null && moved.parent == old && moved == old.Find("Moved"));
            Undo.PerformRedo();
            Undo.PerformRedo();
            Assert.IsTrue(moved != null && moved.parent == now && moved == now.Find("Moved"));
            Assert.AreEqual(children, now.childCount);
            Assert.IsNull(old.Find("Moved"));
        }

        [Test]
        public void WhatGoesIntoANewParentWithUndoIsThereAfterCtrlZAndCtrlY(
            [Values("tool", "snippet", "snippet, created last")] string by, [Values(false, true)] bool anotherWithout)
        {
            Transform avatar = _hair.parent;
            Transform another = new GameObject("Another").transform;
            Run(() =>
            {
                GameObject made = new GameObject("New");
                if (by == "tool")
                {
                    Undo.RegisterCreatedObjectUndo(made, "Group");
                    Undo.SetTransformParent(avatar, made.transform, "Group");
                }
                else
                {
                    if (by == "snippet") SnippetCalls.RegisterCreatedObjectUndo(made, "Group");
                    SnippetCalls.SetTransformParent(avatar, made.transform, "Group");
                    SnippetCalls.RegisterCreatedObjectUndo(made, "Group");
                }
                if (anotherWithout) another.SetParent(made.transform, true);
            });
            for (int i = 0; i < 2; i++)
            {
                Undo.PerformUndo();
                Assert.IsTrue(avatar != null && avatar.parent == null && another != null && another.parent == null);
                Assert.IsNull(GameObject.Find("New"));
                Undo.PerformRedo();
                GameObject again = GameObject.Find("New");
                Assert.IsTrue(again != null && avatar != null && avatar.parent == again.transform);
                Assert.AreEqual(anotherWithout ? 2 : 1, again.transform.childCount);
            }
        }

        /// <summary>
        /// For Ctrl+Y, Undo takes down what a new object is like only at the next of its calls. What comes
        /// after that is lost with Ctrl+Y when Undo does not hear of it, or hears of it twice.
        /// </summary>
        [Test]
        public void WhatIsMadeInALoopComesBackWithEverythingInIt(
            [Values("registered first", "registered last", "component after the next one", "child", "child goes elsewhere",
                "into the one before", "older one goes in", "older one goes in and gets a component", "not registered",
                "into one that is not registered", "component, then its child goes elsewhere", "recorded, then a child is taken out")] string way,
            [Values(false, true)] bool inALongSnippet)
        {
            Transform to = new GameObject("To").transform;
            List<Transform> older = new List<Transform>();
            for (int i = 0; i < 4; i++)
            {
                older.Add(new GameObject("Older" + i).transform);
                new GameObject("Child" + i).transform.SetParent(older[i], false);
            }
            string before = Places(), after = null;
            long most = SceneChanges.MostMilliseconds;
            try
            {
                if (inALongSnippet) SceneChanges.MostMilliseconds = 0;
                Run(() =>
                {
                    List<Transform> all = new List<Transform>();
                    for (int i = 0; i < 4; i++)
                    {
                        Transform at = older[i], child = at.GetChild(0);
                        Transform made = way.StartsWith("component,") || way.StartsWith("recorded,") ? null : new GameObject("New" + i).transform;
                        if (way == "child goes elsewhere") (child = new GameObject("Its" + i).transform).SetParent(made, false);
                        if (way == "registered last")
                        {
                            made.SetParent(to, false);
                            made.gameObject.AddComponentWithUndo<Light>();
                        }
                        if (made != null && way != "not registered") SnippetCalls.RegisterCreatedObjectUndo(made.gameObject, "Make");
                        if (way == "registered first")
                        {
                            made.SetParent(to, false);
                            made.localPosition = Vector3.one * i;
                            made.gameObject.AddComponentWithUndo<Light>();
                        }
                        else if (way == "component after the next one" && i > 0) all[i - 1].gameObject.AddComponentWithUndo<Light>();
                        else if (way == "child") new GameObject("Its" + i, typeof(Light)).transform.SetParent(made, false);
                        else if (way == "child goes elsewhere") child.SetParent(to, false);
                        else if (way == "into the one before" && i > 0) made.SetParent(all[i - 1], false);
                        else if (way.StartsWith("older one")) child.SetParent(made, false);
                        else if (way == "not registered") made.SetParent(at, false);
                        else if (way == "into one that is not registered") made.SetParent(new GameObject("Group" + i).transform, false);
                        else if (way.StartsWith("component,")) at.gameObject.AddComponentWithUndo<Light>();
                        else if (way.StartsWith("recorded,")) SnippetCalls.RegisterCompleteObjectUndo(at, "Record");
                        if (way.EndsWith("gets a component")) child.gameObject.AddComponentWithUndo<Light>();
                        if (way.StartsWith("component,")) child.SetParent(to, false);
                        if (way.StartsWith("recorded,")) SnippetCalls.SetTransformParent(child, to, "Move");
                        all.Add(made);
                    }
                });
                after = Places();
            }
            finally
            {
                SceneChanges.MostMilliseconds = most;
            }
            for (int i = 0; i < 2; i++)
            {
                Undo.PerformUndo();
                Assert.AreEqual(before, Places());
                Undo.PerformRedo();
                Assert.AreEqual(Sorted(after), Sorted(Places()));
            }
        }

        /// <summary>Undo knows of it already. Told once more, it loses objects.</summary>
        [Test]
        public void WhatAToolHasMovedWithUndoIsNotToldAgain(
            [Values("another", "component", "destroys", "by its menu command")] string then, [Values(false, true)] bool inALongSnippet)
        {
            Transform old = new GameObject("Old").transform;
            Transform now = new GameObject("Now").transform;
            Transform moved = new GameObject("Moved").transform;
            Transform stays = new GameObject("Stays").transform;
            moved.SetParent(old, false);
            stays.SetParent(old, false);
            string before = Places(), after = null;
            long most = SceneChanges.MostMilliseconds;
            try
            {
                if (inALongSnippet) SceneChanges.MostMilliseconds = 0;
                Run(() =>
                {
                    SnippetCalls.AddComponent<Light>(_hair.root.gameObject);
                    if (then == "by its menu command")
                    {
                        Selection.activeTransform = moved;
                        SnippetCalls.ExecuteMenuItem("GameObject/Clear Parent");
                        Assert.IsNull(moved.parent);
                    }
                    else Undo.SetTransformParent(moved, now, "Tool");
                    if (then == "another") Undo.SetTransformParent(old, now, "Tool");
                    else if (then == "component") Undo.AddComponent<Light>(old.gameObject);
                    else Undo.DestroyObjectImmediate(stays.gameObject);
                });
                after = Places();
            }
            finally
            {
                SceneChanges.MostMilliseconds = most;
            }
            for (int i = 0; i < 2; i++)
            {
                Undo.PerformUndo();
                Assert.AreEqual(Sorted(before), Sorted(Places()));
                Undo.PerformRedo();
                Assert.AreEqual(Sorted(after), Sorted(Places()));
            }
        }

        /// <summary>
        /// A method that takes down the children of a parent does not find what the code has taken out
        /// before. Told only after that, Undo loses it.
        /// </summary>
        [Test]
        public void UndoIsToldOfWhatHasMovedBeforeAToolCallsIt(
            [Values("where it was", "where it is", "itself", "destroys", "moves another", "does nothing")] string tool,
            [Values(false, true)] bool inALongSnippet)
        {
            Transform old = new GameObject("Old").transform;
            Transform now = new GameObject("Now").transform;
            Transform moved = new GameObject("Moved").transform;
            Transform stays = new GameObject("Stays").transform;
            Transform another = new GameObject("Another").transform;
            moved.SetParent(old, false);
            stays.SetParent(old, false);
            string before = Places(), after = null;
            long most = SceneChanges.MostMilliseconds;
            try
            {
                if (inALongSnippet) SceneChanges.MostMilliseconds = 0;
                Run(() =>
                {
                    if (inALongSnippet) SnippetCalls.IncrementCurrentGroup();
                    moved.SetParent(now, false);
                    moved.localPosition = Vector3.up;
                    if (tool == "where it was") Undo.AddComponent<Light>(old.gameObject);
                    else if (tool == "where it is") Undo.AddComponent<Light>(now.gameObject);
                    else if (tool == "itself") Undo.AddComponent<Light>(moved.gameObject);
                    else if (tool == "destroys") Undo.DestroyObjectImmediate(stays.gameObject);
                    else if (tool == "moves another") Undo.SetTransformParent(another, _hair, "Tool");
                    else Undo.FlushUndoRecordObjects();
                    after = Places();
                });
            }
            finally
            {
                SceneChanges.MostMilliseconds = most;
            }
            Assert.AreEqual(after, Places());
            for (int i = 0; i < 2; i++)
            {
                Undo.PerformUndo();
                Assert.AreEqual(before, Places());
                Undo.PerformRedo();
                Assert.AreEqual(after, Places());
            }
        }

        /// <summary>Undo takes down the instance of a prefab as a whole, also for one object in it.</summary>
        [Test]
        public void UndoIsToldFirstOfWhatHasBeenPutAnywhereInTheInstance(
            [Values("put in", "taken out", "made")] string change, [Values("root", "child", "added")] string of, [Values(false, true)] bool inALongSnippet)
        {
            Transform parent = of == "root" ? _hair : _hair.root;
            Assert.AreNotEqual(_hair, _hair.root);
            Transform another = new GameObject("Another").transform;
            Transform added = new GameObject("Added").transform;
            added.SetParent(parent, false);
            GameObject at = of == "root" ? _hair.root.gameObject : of == "child" ? _hair.gameObject : new GameObject("At");
            if (of == "added") at.transform.SetParent(_hair, false);
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            string before = Places(), after = null;
            long most = SceneChanges.MostMilliseconds;
            try
            {
                if (inALongSnippet) SceneChanges.MostMilliseconds = 0;
                Run(() =>
                {
                    SnippetCalls.IncrementCurrentGroup();
                    if (change == "put in") another.SetParent(parent, false);
                    else if (change == "taken out") added.SetParent(null, false);
                    else new GameObject("New").transform.SetParent(parent, false);
                    SnippetCalls.AddComponent<Camera>(at);
                    after = Places();
                });
            }
            finally
            {
                SceneChanges.MostMilliseconds = most;
            }
            Assert.AreEqual(after, Places());
            for (int i = 0; i < 2; i++)
            {
                Undo.PerformUndo();
                Assert.AreEqual(before, Places());
                Undo.PerformRedo();
                Assert.AreEqual(after, Places());
            }
        }

        /// <summary>With Unity alone, Ctrl+Y leaves it outside when something has been done to the instance before.</summary>
        [Test]
        public void ANewObjectThatGoesIntoAnInstanceIsThereAfterCtrlY(
            [Values("registered first", "registered last", "comes out again", "into something that is in it")] string way, [Values(false, true)] bool inALongSnippet)
        {
            Transform added = new GameObject("Added").transform;
            added.SetParent(_hair, false);
            string before = Places(), after = null;
            long most = SceneChanges.MostMilliseconds;
            try
            {
                if (inALongSnippet) SceneChanges.MostMilliseconds = 0;
                Run(() =>
                {
                    SnippetCalls.AddComponent<Camera>(_hair.root.gameObject);
                    Transform made = new GameObject("New").transform;
                    if (way == "registered last" || way == "comes out again") made.SetParent(_hair, false);
                    SnippetCalls.RegisterCreatedObjectUndo(made.gameObject, "Make");
                    if (way == "registered first") made.SetParent(_hair, false);
                    if (way == "comes out again") made.SetParent(null, false);
                    if (way == "into something that is in it") made.SetParent(added, false);
                    made.gameObject.AddComponentWithUndo<Light>();
                    after = Places();
                });
            }
            finally
            {
                SceneChanges.MostMilliseconds = most;
            }
            Assert.AreEqual(after, Places());
            for (int i = 0; i < 2; i++)
            {
                Undo.PerformUndo();
                Assert.AreEqual(before, Places());
                Undo.PerformRedo();
                Assert.AreEqual(after, Places());
            }
        }

        /// <summary>To move something is to take down what is in the two parents.</summary>
        [Test]
        public void ANewObjectIsToldBeforeWhatHasMovedBesideIt(
            [Values("to it", "away from it", "into it")] string moves, [Values(false, true)] bool inALongSnippet)
        {
            Transform parent = new GameObject("Parent").transform;
            Transform other = new GameObject("Other").transform;
            Transform moved = new GameObject("Moved").transform;
            moved.SetParent(moves == "away from it" ? parent : other, false);
            string before = Places(), after = null;
            long most = SceneChanges.MostMilliseconds;
            try
            {
                if (inALongSnippet) SceneChanges.MostMilliseconds = 0;
                Run(() =>
                {
                    SnippetCalls.IncrementCurrentGroup();
                    Transform made = new GameObject("New").transform;
                    made.SetParent(parent, false);
                    moved.SetParent(moves == "to it" ? parent : moves == "into it" ? made : other, false);
                    SnippetCalls.RegisterCreatedObjectUndo(made.gameObject, "Make");
                    made.gameObject.AddComponentWithUndo<Light>();
                    after = Places();
                });
            }
            finally
            {
                SceneChanges.MostMilliseconds = most;
            }
            Assert.AreEqual(after, Places());
            for (int i = 0; i < 2; i++)
            {
                Undo.PerformUndo();
                Assert.AreEqual(before, Places());
                Undo.PerformRedo();
                Assert.AreEqual(after, Places());
            }
        }

        /// <summary>Not only the first time that a tool calls it.</summary>
        [Test]
        public void UndoIsToldEachTimeOfWhatHasMovedBeforeAToolCallsIt(
            [Values("adds to it", "adds to the parent", "destroys one beside it")] string tool, [Values(false, true)] bool inALongSnippet)
        {
            Transform to = new GameObject("To").transform;
            Transform[] all = Enumerable.Range(0, 4).Select(i => new GameObject("A" + i).transform).ToArray();
            Transform[] others = Enumerable.Range(0, 4).Select(i => new GameObject("B" + i).transform).ToArray();
            foreach (Transform other in others) other.SetParent(to, false);
            string before = Places(), after = null;
            long most = SceneChanges.MostMilliseconds;
            try
            {
                if (inALongSnippet) SceneChanges.MostMilliseconds = 0;
                Run(() =>
                {
                    for (int i = 0; i < all.Length; i++)
                    {
                        all[i].SetParent(SnippetCalls.Moving(to), false);
                        if (tool == "adds to it") Undo.AddComponent<Light>(all[i].gameObject);
                        if (tool == "adds to the parent") Undo.AddComponent<BoxCollider>(to.gameObject);
                        if (tool == "destroys one beside it") Undo.DestroyObjectImmediate(others[i].gameObject);
                    }
                    after = Places();
                });
            }
            finally
            {
                SceneChanges.MostMilliseconds = most;
            }
            Assert.AreEqual(after, Places());
            for (int i = 0; i < 2; i++)
            {
                Undo.PerformUndo();
                Assert.AreEqual(Sorted(before), Sorted(Places()));
                Undo.PerformRedo();
                Assert.AreEqual(Sorted(after), Sorted(Places()));
            }
        }

        /// <summary>For what can have another place among the roots after Ctrl+Y.</summary>
        private static string Sorted(string places)
        {
            string[] lines = places.Split('\n');
            Array.Sort(lines, StringComparer.Ordinal);
            return string.Join("\n", lines);
        }

        [Test]
        public void NewObjectsKeepTheirOrderAfterCtrlY([Values(false, true)] bool inAParent)
        {
            string after = null;
            Run(() =>
            {
                for (int i = 0; i < 4; i++) new GameObject("New" + i).transform.SetParent(inAParent ? _hair : null, false);
                SnippetCalls.AddComponent<Camera>(_hair.gameObject);
                after = Places();
            });
            for (int i = 0; i < 2; i++)
            {
                Undo.PerformUndo();
                Undo.PerformRedo();
                Assert.AreEqual(after, Places());
            }
        }

        /// <summary>The parent, the order and the numbers, for objects that go into each other.</summary>
        [Test]
        public void WhatHasMovedGoesBackToItsPlace([Values(false, true)] bool anotherIsDestroyed)
        {
            Transform[] all = new Transform[6];
            for (int i = 0; i < all.Length; i++)
            {
                all[i] = new GameObject("T" + i, i == 5 ? typeof(RectTransform) : typeof(Light)).transform;
                if (i > 0) all[i].SetParent(all[i == 4 ? 3 : 0], false);
                all[i].localPosition = new Vector3(i, 1, 0);
                all[i].localScale = Vector3.one * (i + 1);
            }
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            string before = Places();
            string made = null;
            Run(() =>
            {
                all[2].SetParent(null, true);
                all[0].SetParent(all[2], true); // its former child
                all[4].SetParent(all[1], true);
                if (anotherIsDestroyed) SnippetCalls.DestroyImmediate(all[3].gameObject);
                all[5].SetParent(new GameObject("New").transform, true);
                all[5].parent.SetParent(all[0], true);
                all[5].parent.SetAsFirstSibling();
                all[5].localPosition = Vector3.up * 9;
                new GameObject("Last").transform.SetParent(all[1], true);
                all[4].SetAsLastSibling();
                made = Places();
            });
            Assert.AreEqual(made, Places());
            Assert.AreNotEqual(before, made);
            for (int i = 0; i < 2; i++)
            {
                Undo.PerformUndo();
                Assert.AreEqual(before, Places());
                Undo.PerformRedo();
                Assert.AreEqual(made, Places());
            }
        }

        private static string Places()
        {
            StringBuilder text = new StringBuilder();
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if ((t.hideFlags & HideFlags.HideInHierarchy) != 0) continue;
                    text.Append(t.parent != null ? t.parent.name : "").Append('/').Append(t.name).Append(t.localPosition.ToString("F3"))
                        .Append(t.localRotation.ToString("F3")).Append(t.localScale.ToString("F3"))
                        .Append(string.Join(",", Array.ConvertAll(t.GetComponents<Component>(), c => c.GetType().Name))).Append('\n');
                }
            }
            return text.ToString();
        }

        [Test]
        public void WhatComesWithThePrefabsFileIsNoStep([Values(false, true)] bool inALargeScene)
        {
            Run(() => _hair.localPosition = Vector3.up);
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            int most = SceneChanges.MostObjects;
            if (inALargeScene) SceneChanges.MostObjects = 0;
            Run(() =>
            {
                GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
                root.transform.GetChild(0).GetComponent<Light>().intensity = 3;
                new GameObject("New").transform.SetParent(root.transform, false);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                PrefabUtility.UnloadPrefabContents(root);
            });
            SceneChanges.MostObjects = most;
            Assert.IsFalse(IsDirty());
            Undo.PerformUndo();
            Assert.AreEqual(Vector3.zero, _hair.localPosition);
            Assert.AreEqual(3f, _hair.GetComponent<Light>().intensity);
            Assert.AreEqual(2, _hair.parent.childCount);
        }
    }
}
