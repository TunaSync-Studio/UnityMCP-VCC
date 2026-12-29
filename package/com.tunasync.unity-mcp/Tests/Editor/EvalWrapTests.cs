using NUnit.Framework;
using System;
using System.Threading.Tasks;

namespace TunaSync.UnityMCP.Editor.Tests
{
    public sealed class EvalWrapTests
    {
        private static class EntryPoints
        {
            public static async void AsyncVoid() { await Task.Yield(); }
            public static void PlainVoid() { }
            public static async Task Wait() { await Task.Yield(); }
            public static async Task<object> Answer() { await Task.Yield(); return 42; }
        }

        [Test]
        public void RejectAsyncVoidBeforeInvokingTheSnippet()
        {
            Type type = typeof(EntryPoints);
            var error = Assert.Throws<McpHandlerException>(() => EvalService.CheckReturnType(type.GetMethod("AsyncVoid")));
            Assert.AreEqual(ErrorCodes.EvalRuntimeError, error.Error.Code);
            StringAssert.Contains("async void", error.Message);
            StringAssert.Contains("Task", error.Message);
            foreach (string name in new[] { "PlainVoid", "Wait", "Answer" })
                EvalService.CheckReturnType(type.GetMethod(name));
        }

        private static string Body(EvalWrapResult wrap)
        {
            string[] lines = wrap.Source.Split('\n');
            return string.Join("\n", lines, wrap.LineOffset, lines.Length - wrap.LineOffset);
        }

        private static string Header(EvalWrapResult wrap)
        {
            return string.Join("\n", wrap.Source.Split('\n'), 0, wrap.LineOffset);
        }

        [Test]
        public void SourceWithItsOwnClassIsLeftAlone()
        {
            const string code = "using System;\nclass EditorCommand { static object Execute() { return 1; } }";
            EvalWrapResult wrap = EvalWrap.Apply(code);
            Assert.IsFalse(wrap.Wrapped);
            Assert.AreEqual(code, wrap.Source);
        }

        [Test]
        public void AClassOfItsOwnNeedsNoDirectiveForItsArgs()
        {
            const string code = "class EditorCommand { static object Execute(JObject args) { return args.Count; } }";
            EvalWrapResult own = EvalWrap.Apply(code);
            Assert.AreEqual("using Newtonsoft.Json.Linq;\n" + code, own.Source);
            Assert.AreEqual(1, own.LineOffset);
            Assert.IsFalse(own.Wrapped);
            Assert.AreEqual(own.Source, EvalWrap.Apply(own.Source).Source);
        }

        [Test]
        public void SeveralDirectivesOnOneLineAreHoisted()
        {
            EvalWrapResult wrap = EvalWrap.Apply("using System.Diagnostics; using static UnityEngine.Mathf;  return PI;");
            StringAssert.Contains("using System.Diagnostics;\nusing static UnityEngine.Mathf;", Header(wrap));
            string line = Body(wrap).Split('\n')[0];
            Assert.AreEqual("return PI;", line.Trim());
            Assert.AreEqual(59, line.IndexOf("return", System.StringComparison.Ordinal), "the column must not move");
        }

        [Test]
        public void AliasesGenericsAndTrailingCommentsAreHoisted()
        {
            EvalWrapResult wrap = EvalWrap.Apply(
                "using Debug = System.Diagnostics.Debug;\n" +
                "using Map = System.Collections.Generic.Dictionary<string, int>;\n" +
                "using System.Net; // sockets\n" +
                "return new Map().Count;");
            string header = Header(wrap);
            StringAssert.Contains("using Debug = System.Diagnostics.Debug;", header);
            StringAssert.DoesNotContain("using Debug = UnityEngine.Debug;", header);
            StringAssert.Contains("using Object = UnityEngine.Object;", header);
            StringAssert.Contains("using Map = System.Collections.Generic.Dictionary<string, int>;", header);
            StringAssert.Contains("using System.Net;", header);
            StringAssert.StartsWith("return new Map().Count;", Body(wrap).Split('\n')[3]);
        }

        // Outside of any namespace an alias collides with a class of that name in the project.
        [TestCase("return Random.value;", "using Random = UnityEngine.Random;")]
        [TestCase("using Random = System.Random;\nreturn new Random();", "using Random = System.Random;")]
        [TestCase("// requires-using: Random = System.Random\nreturn new Random();", "using Random = System.Random;")]
        public void AliasesStandInsideTheNamespaceAndOnce(string code, string random)
        {
            string header = Header(EvalWrap.Apply(code));
            string inside = header.Substring(header.IndexOf("namespace UnityMcpSnippet\n{\n", System.StringComparison.Ordinal));
            StringAssert.Contains(random, inside);
            StringAssert.Contains("using Debug = UnityEngine.Debug;", inside);
            Assert.AreEqual(header.IndexOf(" Random = ", System.StringComparison.Ordinal),
                header.LastIndexOf(" Random = ", System.StringComparison.Ordinal));
        }

        [Test]
        public void AnAliasInBothBranchesLeavesNoRoomForOurs()
        {
            string header = Header(EvalWrap.Apply(
                "#if A\nusing Random = Sdk.Random;\n#else\nusing Random = System.Random;\n#endif\nreturn 1;"));
            StringAssert.Contains("#if !((A)) && !((!(A)))\nusing Random = UnityEngine.Random;\n#endif", header);
        }

        [Test]
        public void TheTaskOfVersionControlIsNotTwoThings()
        {
            StringAssert.Contains("using System.Threading.Tasks;", Header(EvalWrap.Apply("return 1;")));
            StringAssert.DoesNotContain("using System.Threading.Tasks;",
                Header(EvalWrap.Apply("using UnityEditor.VersionControl;\nTask t = null; return t;")));
        }

        [Test]
        public void UsingStatementsStayInTheBody()
        {
            EvalWrapResult wrap = EvalWrap.Apply(
                "using (var a = new System.IO.MemoryStream()) { }\nusing var b = new System.IO.MemoryStream();");
            StringAssert.Contains("using (var a", Body(wrap));
            StringAssert.Contains("using var b", Body(wrap));
        }

        [TestCase("var t = @\"using System;\nusing VRC.Udon;\nclass X { }\";")]
        [TestCase("var t = $@\"// {name}\nusing VRC.Udon;\nclass {(ok ? \"A\" : \"B\")} {{\nusing VRC.Udon;\n}}\";")]
        [TestCase("var t = \"\"\"\nusing VRC.Udon;\n\"\"\";")]
        [TestCase("/* example:\nusing VRC.Udon;\n*/ return 1;")]
        [TestCase("var q = '\"'; var s = \"a\\\"b\"; var t = @\"say \"\"hi\"\"\nusing VRC.Udon;\n\";")]
        [TestCase("var t = @\"\"\"guid\"\"\nusing VRC.Udon;\n\";")]
        [TestCase("var t = $@\"\"\"{1}\"\"\nusing VRC.Udon;\n\";")]
        public void LinesInsideStringsAndCommentsAreNotTouched(string code)
        {
            EvalWrapResult wrap = EvalWrap.Apply(code);
            StringAssert.DoesNotContain("using VRC.Udon;", Header(wrap));
            StringAssert.Contains(code, Body(wrap));
        }

        [TestCase("var c = '\"';\nusing System.Net;\nreturn c;")]
        [TestCase("var s = $\"{{{1 + 1}}}\"; // it's \"open\nusing System.Net;\nreturn s;")]
        [TestCase("var s = @\"C:\\\";\nusing System.Net;\nreturn s;")]
        [TestCase("var s = $\"{(true ? \"a\" : \"b\")}\";\nusing System.Net;\nreturn s;")]
        [TestCase("/* a */ var s = \"/*\";\nusing System.Net;\nreturn s;")]
        [TestCase("var s = @\"\"\"guid\"\": \";\nusing System.Net;\nreturn s;")]
        [TestCase("var s = \"\"\"a \"b\" c\"\"\";\nusing System.Net;\nreturn s;")]
        public void DirectivesAfterStringsAreStillFound(string code)
        {
            EvalWrapResult wrap = EvalWrap.Apply(code);
            StringAssert.Contains("using System.Net;", Header(wrap));
            StringAssert.DoesNotContain("using System.Net;", Body(wrap));
        }

        [TestCase("return args[\"name\"];", true)]
        [TestCase("return args?[\"name\"];", true)]
        [TestCase("var x = args[\"a\"];\nreturn args;", true)]
        [TestCase("var args = new string[1]; return args[0];", false)]
        [TestCase("foreach (var args in list) Debug.Log(args[0]);", false)]
        [TestCase("return o is string[] args && args[0] == \"x\";", false)]
        [TestCase("return list.Select(args => args[0]);", false)]
        [TestCase("return \"see args[0]\"; // args.x", false)]
        [TestCase("var s = @\"\"\"a\"\"\"; return args[s];", true)]
        public void ArgsIsAParameterOnlyWhenTheSnippetDoesNotBindIt(string code, bool takes)
        {
            Assert.AreEqual(takes, EvalWrap.Apply(code).TakesArgs);
            StringAssert.Contains(takes ? " object Execute(Newtonsoft.Json.Linq.JObject args)\n" : " object Execute()\n",
                Header(EvalWrap.Apply(code)));
        }

        [Test]
        public void TheCompilerCorrectsTheGuessAboutArgsOnce()
        {
            const string code = "Use(args);";
            EvalWrapResult guess = EvalWrap.Apply(code);
            Assert.IsFalse(guess.TakesArgs);
            Diagnostic[] unknown = { Error("CS0103", "The name 'args' does not exist in the current context") };
            Diagnostic[] twice = { Error("CS0136", "A local or parameter named 'args' cannot be declared in this scope") };

            EvalWrapResult other = EvalService.WrapAgain(code, guess, unknown);
            Assert.IsTrue(other.TakesArgs);
            Assert.IsNull(EvalService.WrapAgain(code, other, twice), "back and forth without end");
            Assert.IsNull(EvalService.WrapAgain(code, guess,
                new[] { Error("CS0103", "The name 'arg' does not exist in the current context") }));
        }

        [TestCase("await Task.Delay(1); return 1;", true)]
        [TestCase("Func<Task> f = async () => await Task.Delay(1); return 1;", false)]
        [TestCase("return \"await\"; // await", false)]
        public void AwaitMakesTheMethodAsync(string code, bool async)
        {
            EvalWrapResult wrap = EvalWrap.Apply(code);
            Assert.AreEqual(async, wrap.Async);
            Assert.AreEqual(async, Header(wrap).Contains("async System.Threading.Tasks.Task<object> Execute()"));
            Assert.AreEqual(code, Body(wrap).Split('\n')[0]);
        }

        [Test]
        public void TheCompilerSaysWhoseAwaitItIs()
        {
            const string code = "async Task F() { await Task.Delay(1); }\nawait F();";
            EvalWrapResult again = EvalService.WrapAgain(code, EvalWrap.Apply(code),
                new[] { Error("CS4032", "The 'await' operator can only be used within an async method.") });
            Assert.IsTrue(again.Async);
            Assert.IsNull(EvalService.WrapAgain(code, again, new[] { Error("CS4032", "again") }));
        }

        // Outside of an async method, await is a name like any other: `await t;` declares a t.
        [TestCase("CS0246", "The type or namespace name 'await' could not be found")]
        [TestCase("CS0103", "The name 'await' does not exist in the current context")]
        public void AwaitThatWasReadAsANameIsStillAwait(string cs, string text)
        {
            const string code = "Func<Task> f = async () => await Task.Yield();\nTask t = f();\nawait t;";
            Assert.IsTrue(EvalService.WrapAgain(code, EvalWrap.Apply(code), new[] { Error(cs, text) }).Async);
        }

        [Test]
        public void DirectivesKeepTheConditionAroundThem()
        {
            EvalWrapResult wrap = EvalWrap.Apply(
                "#if A // why\nusing Sdk.A;\n#elif B\nusing Sdk.B;\n#else\n#if C\nusing Debug = Sdk.Debug;\n#endif\n" +
                "using Sdk.D;\n#endif\nusing Sdk.E;\nreturn 1;");
            string header = Header(wrap);
            StringAssert.Contains("#if (A)\nusing Sdk.A;\n#endif", header);
            StringAssert.Contains("#if (!(A) && (B))\nusing Sdk.B;\n#endif", header);
            StringAssert.Contains("#if (C) && (!((A) || (B)))\nusing Debug = Sdk.Debug;\n#endif", header);
            StringAssert.Contains("#if !((C) && (!((A) || (B))))\nusing Debug = UnityEngine.Debug;\n#endif", header);
            StringAssert.Contains("#if (!((A) || (B)))\nusing Sdk.D;\n#endif\nusing Sdk.E;", header);
            Assert.AreEqual("return 1;", Body(wrap).Split('\n')[11]);
        }

        // One line was counted too few, and the last line of the snippet ended the
        // call with "Index was outside the bounds of the array".
        [TestCase("return 1;\nvar s = \"abc\\\ndef\";")]
        [TestCase("return 1;\nvar c = '\\\nx';")]
        public void TextThatEndsInABackslashIsLeftToTheCompiler(string code)
        {
            StringAssert.StartsWith(code, Body(EvalWrap.Apply(code)));
        }

        [Test]
        public void ATemplateWithAClassOfThatNameIsNoClass()
        {
            Assert.IsTrue(EvalWrap.Apply("return \"class EditorCommand { }\";").Wrapped);
            Assert.IsTrue(EvalWrap.Apply("return nameof(EditorCommand); // class EditorCommand").Wrapped);
        }

        private static Diagnostic Error(string code, string text)
        {
            return new Diagnostic { CsCode = code, Text = text, Severity = "error" };
        }
    }
}
