// Auto-wrap for eval snippets (F-14 / F-15).
// The compile contract is `class EditorCommand { static object Execute() }`,
// but the natural inputs are raw statement snippets: recipe bodies (379/384
// carry a bare method-body fragment + a `// requires-using:` header) and
// ad-hoc `Debug.Log(...)`-style one-liners. When the submitted source has no
// EditorCommand type, wrap it instead of rejecting it:
//   1. hoist the caller's own `using X;` / `using A = B;` directives, with the
//      #if around them - not those in strings or comments, which belong to a
//      script template,
//   2. collect `// requires-using: N1, N2` hints (recipe convention),
//   3. prepend a standard editor using set. The aliases (the snippet's own
//      before ours) go into a namespace around the class: outside of any they
//      collide with a project's own Random or Debug (CS0576),
//   4. enclose the rest in EditorCommand.Execute() with a trailing
//      `return null;` so return-less snippets still compile. With an `await`
//      in the snippet it is an async method; when the snippet reads `args`,
//      that is its parameter.
// The wrapper records LineOffset so compile diagnostics can be mapped back to
// the caller's 1-based line numbers.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace TunaSync.UnityMCP.Editor
{
    internal sealed class EvalWrapResult
    {
        public string Source;
        public bool Wrapped;
        /// <summary>Lines prepended before the caller's first line.</summary>
        public int LineOffset;
        /// <summary>Execute() is an async method, for a snippet with `await`.</summary>
        public bool Async;
        /// <summary>Execute() has the parameter `args`, for a snippet that reads it.</summary>
        public bool TakesArgs;
        /// <summary>TakesArgs is not a guess any more: the compiler has rejected the other choice.</summary>
        public bool ArgsDecided;
    }

    internal static class EvalWrap
    {
        // A using directive at the start of a line: `using X.Y;`,
        // `using Alias = X.Y<Z>;`, `using static X.Y;`. More directives or code
        // may follow on the same line. `using (var x = ...)` and
        // `using var x = ...;` statements never match.
        private static readonly Regex UsingDirective = new Regex(
            @"\G\s*(using\s+(?:static\s+)?[A-Za-z_][A-Za-z0-9_.:]*(?:\s*=\s*[^;(){}""]+)?\s*;)",
            RegexOptions.Compiled);

        private static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.Compiled);

        private static readonly Regex UsingAliasName = new Regex(
            @"^\s*using\s+([A-Za-z_][A-Za-z0-9_]*)\s*=",
            RegexOptions.Compiled);

        // Recipe convention: `// requires-using: System.IO, System.Reflection`
        private static readonly Regex RequiresUsing = new Regex(
            @"^\s*//\s*requires-using\s*:\s*(.+?)\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // Recipe bodies read their parameters from a JObject `args`. So Execute()
        // gets it whenever the body *uses* args but never declares or binds it.
        // Without any it is empty, and the recipe says itself what it needs.
        private static readonly Regex ArgsUse = new Regex(
            @"\bargs\s*\??\s*[.\[]", RegexOptions.Compiled);

        // Any of these means `args` already has a meaning in the snippet: a
        // declaration (var, typed, foreach, `is X args`), or an `args`
        // lambda/method parameter, where an outer local of the same name would
        // be a CS0136 error. A guess: EvalService asks the compiler when it fails.
        private static readonly Regex ArgsBound = new Regex(
            @"\b(?!(?:return|await|throw|in|is|as|new|else|case|when|and|or|not)\b)[A-Za-z_][A-Za-z0-9_.<>\[\]?]*\s+args\s*(?:[=;,)&|?]|in\b)" +
            @"|[(,]\s*args\s*[,)]|\bargs\s*=>",
            RegexOptions.Compiled);

        private static readonly Regex OwnClass = new Regex(
            @"\b(?:class|struct)\s+EditorCommand\b", RegexOptions.Compiled);

        private const string Linq = "using Newtonsoft.Json.Linq;";

        /// <summary>What SnippetCalls makes of GameObject.AddComponent: an extension method in the namespace below.</summary>
        internal const string AddWithUndo = "AddComponentWithUndo";

        private static readonly Regex TakesJObject = new Regex(@"\bExecute\s*\(\s*JObject\b", RegexOptions.Compiled);
        private static readonly Regex UsesLinq = new Regex(
            @"\busing\s+Newtonsoft\s*\.\s*Json\s*\.\s*Linq\s*;", RegexOptions.Compiled);

        private static readonly Regex AwaitWord = new Regex(@"\bawait\b", RegexOptions.Compiled);
        private static readonly Regex AsyncWord = new Regex(@"\basync\b", RegexOptions.Compiled);

        private static readonly Regex Condition = new Regex(
            @"^\s*#\s*(if|elif|else|endif)\b\s*(.*?)\s*(?://.*)?$", RegexOptions.Compiled);

        private const string Tasks = "using System.Threading.Tasks;";

        // Namespaces every wrapped snippet gets for free.
        private static readonly string[] DefaultUsings =
        {
            "using System;",
            "using System.Collections;",
            "using System.Collections.Generic;",
            "using System.IO;",
            "using System.Linq;",
            "using System.Reflection;",
            "using System.Text;",
            Tasks,
            "using Newtonsoft.Json;",
            Linq,
            "using UnityEditor;",
            "using UnityEditor.SceneManagement;",
            "using UnityEngine;",
            "using UnityEngine.SceneManagement;",
        };

        // `Object` and `Random` are the names that two of these namespaces have
        // (CS0104); nobody means System's in an editor script. `Debug` is there so
        // that a `requires-using: System.Diagnostics` recipe does not make bare
        // `Debug.Log` ambiguous.
        private static readonly string[] DefaultAliases =
        {
            "using Debug = UnityEngine.Debug;",
            "using Object = UnityEngine.Object;",
            "using Random = UnityEngine.Random;",
        };

        /// <summary>
        /// Returns the source to compile. Pass-through (Wrapped=false) when the
        /// caller already defines an EditorCommand type; otherwise the wrapped
        /// form. Never throws: on any parse hiccup the raw line stays in the
        /// body and the compiler reports it with mapped line numbers.
        /// </summary>
        public static EvalWrapResult Apply(string code)
        {
            if (code == null) code = "";
            bool[] unused;
            string only = CodeOnly(code.Replace("\r\n", "\n"), out unused);
            if (OwnClass.IsMatch(only))
            {
                // Its directives are its own affair, except for the type that we hand over and for what
                // SnippetCalls has put in. The wrapped ones are in that namespace themselves.
                string add = TakesJObject.IsMatch(only) && !UsesLinq.IsMatch(only) ? Linq : "";
                if (only.Contains(AddWithUndo)) add += "using UnityMcpSnippet;";
                return new EvalWrapResult { Source = add != "" ? add + "\n" + code : code, LineOffset = add != "" ? 1 : 0 };
            }
            // With async lambdas or local functions around, only the compiler knows whose `await` it is.
            return Wrap(code,
                AwaitWord.IsMatch(only) && !AsyncWord.IsMatch(only),
                ArgsUse.IsMatch(only) && !ArgsBound.IsMatch(only));
        }

        /// <summary>The wrapped form, with or without an async method and a parameter `args`.</summary>
        internal static EvalWrapResult Wrap(string code, bool async, bool takesArgs, bool argsDecided = false)
        {
            code = code.Replace("\r\n", "\n");
            string[] lines = code.Split('\n');
            List<string> header = new List<string>(DefaultUsings.Length + 8);
            // The snippet's own directives, each with the condition it is under; "" for none.
            List<KeyValuePair<string, string>> own = new List<KeyValuePair<string, string>>();
            HashSet<string> seenUsings = new HashSet<string>(StringComparer.Ordinal);
            List<string> body = new List<string>(lines.Length);
            Stack<Branch> branches = new Stack<Branch>();
            bool[] startsInCode;
            CodeOnly(code, out startsInCode);

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (!startsInCode[i])
                {
                    body.Add(line);
                    continue;
                }
                Match condition = Condition.Match(line);
                if (condition.Success)
                {
                    Follow(branches, condition.Groups[1].Value, condition.Groups[2].Value);
                    body.Add(line);
                    continue;
                }
                string when = ConditionOf(branches);
                int end = 0;
                for (Match use = UsingDirective.Match(line); use.Success; use = UsingDirective.Match(line, end))
                {
                    end = use.Index + use.Length;
                    string directive = Spaces.Replace(use.Groups[1].Value, " ").Replace(" ;", ";");
                    if (seenUsings.Add(when + directive)) own.Add(new KeyValuePair<string, string>(when, directive));
                }
                if (end > 0)
                {
                    // Blank it out, so that lines and columns of diagnostics still fit.
                    body.Add(new string(' ', end) + line.Substring(end));
                    continue;
                }
                Match req = RequiresUsing.Match(line);
                if (req.Success)
                {
                    string[] names = req.Groups[1].Value.Split(',');
                    for (int n = 0; n < names.Length; n++)
                    {
                        string ns = names[n].Trim().TrimEnd(';');
                        if (ns.Length == 0) continue;
                        string directive = "using " + ns + ";";
                        if (seenUsings.Add(when + directive)) own.Add(new KeyValuePair<string, string>(when, directive));
                    }
                    body.Add(line); // comment is inert; keep it for line mapping
                    continue;
                }
                body.Add(line);
            }

            for (int i = 0; i < DefaultUsings.Length; i++)
            {
                string directive = DefaultUsings[i];
                if (seenUsings.Contains(directive)) continue;
                // That namespace has a Task as well, and who names it means that one.
                if (directive == Tasks && seenUsings.Contains("using UnityEditor.VersionControl;")) continue;
                header.Add(directive);
            }
            foreach (KeyValuePair<string, string> use in own)
            {
                if (AliasOf(use.Value) == null) AddUnder(use.Key, use.Value, header);
            }
            header.Add("namespace UnityMcpSnippet");
            header.Add("{");
            foreach (KeyValuePair<string, string> use in own)
            {
                if (AliasOf(use.Value) != null) AddUnder(use.Key, use.Value, header);
            }
            foreach (string directive in DefaultAliases)
            {
                List<string> taken = own.FindAll(use => AliasOf(use.Value) == AliasOf(directive)).ConvertAll(use => use.Key);
                if (!taken.Contains(""))
                    AddUnder(string.Join(" && ", taken.ConvertAll(when => "!(" + when + ")").ToArray()), directive, header);
            }
            header.Add("public class EditorCommand");
            header.Add("{");
            header.Add("    public static " +
                (async ? "async System.Threading.Tasks.Task<object>" : "object") +
                " Execute(" + (takesArgs ? "Newtonsoft.Json.Linq.JObject args" : "") + ")");
            header.Add("    {");

            StringBuilder sb = new StringBuilder(code.Length + 512);
            for (int i = 0; i < header.Count; i++) sb.Append(header[i]).Append('\n');
            for (int i = 0; i < body.Count; i++) sb.Append(body[i]).Append('\n');
            // Unreachable when the snippet already returns: CS0162 is a
            // warning, not an error, and keeps return-less snippets legal.
            sb.Append("        return null;\n");
            sb.Append("    }\n");
            sb.Append("}\n");
            sb.Append("}\n");

            return new EvalWrapResult
            {
                Source = sb.ToString(),
                Wrapped = true,
                LineOffset = header.Count,
                Async = async,
                TakesArgs = takesArgs,
                ArgsDecided = argsDecided,
            };
        }

        /// <summary>The name that a directive gives to something else, or null.</summary>
        private static string AliasOf(string directive)
        {
            Match alias = UsingAliasName.Match(directive);
            return alias.Success ? alias.Groups[1].Value : null;
        }

        /// <summary>One #if ... #endif around a line.</summary>
        private sealed class Branch
        {
            /// <summary>What the branches up to this one have asked for.</summary>
            public string Asked;
            /// <summary>What holds inside this branch.</summary>
            public string Holds;
        }

        private static void Follow(Stack<Branch> branches, string keyword, string condition)
        {
            condition = "(" + condition + ")";
            if (keyword == "if")
            {
                branches.Push(new Branch { Asked = condition, Holds = condition });
                return;
            }
            if (branches.Count == 0) return; // the compiler will say so
            if (keyword == "endif")
            {
                branches.Pop();
                return;
            }
            Branch now = branches.Peek();
            now.Holds = "(!" + now.Asked + (keyword == "elif" ? " && " + condition : "") + ")";
            if (keyword == "elif") now.Asked = "(" + now.Asked + " || " + condition + ")";
        }

        private static string ConditionOf(Stack<Branch> branches)
        {
            List<string> all = new List<string>();
            foreach (Branch branch in branches) all.Add(branch.Holds);
            return string.Join(" && ", all.ToArray());
        }

        private static void AddUnder(string condition, string directive, List<string> to)
        {
            if (condition.Length > 0) to.Add("#if " + condition);
            to.Add(directive);
            if (condition.Length > 0) to.Add("#endif");
        }

        /// <summary>
        /// The code with everything in strings and comments blanked out, and for
        /// every line whether it begins outside of them. Knows verbatim, raw and
        /// interpolated strings with code in their {holes}.
        /// </summary>
        internal static string CodeOnly(string code, out bool[] startsInCode)
        {
            char[] only = code.ToCharArray();
            List<bool> starts = new List<bool> { true };
            // 'c' code, '"' string, 'i' $"string", '@' @"string", 'I' $@"string".
            // Code inside a string is a {hole}; Open counts its own braces.
            Stack<char> state = new Stack<char>();
            Stack<int> open = new Stack<int>();
            state.Push('c');

            for (int i = 0; i < code.Length; i++)
            {
                char c = code[i];
                char next = i + 1 < code.Length ? code[i + 1] : '\0';
                if (c == '\n')
                {
                    // An unfinished "string" ends with its line, whatever is open in it.
                    char[] nesting = state.ToArray(); // innermost first
                    for (int k = nesting.Length - 1; k >= 0; k--)
                    {
                        if (nesting[k] != '"' && nesting[k] != 'i') continue;
                        while (state.Count > nesting.Length - 1 - k)
                        {
                            if (state.Pop() == 'c') open.Pop();
                        }
                        break;
                    }
                    starts.Add(state.Count == 1);
                    continue;
                }

                char s = state.Peek();
                if (s != 'c')
                {
                    bool verbatim = s == '@' || s == 'I';
                    int from = i;
                    if (c == '"' && verbatim && next == '"') i++;
                    else if (c == '"') state.Pop();
                    else if (c == '\\' && !verbatim && next != '\n') i++;
                    else if (c == '{' && (s == 'i' || s == 'I'))
                    {
                        if (next == '{') i++;
                        else
                        {
                            state.Push('c');
                            open.Push(0);
                        }
                    }
                    Blank(only, from, i + 1);
                    continue;
                }

                if (c == '/' && next == '/')
                {
                    int eol = code.IndexOf('\n', i);
                    if (eol < 0) eol = code.Length;
                    Blank(only, i, eol);
                    i = eol - 1;
                }
                else if (c == '/' && next == '*')
                {
                    int close = code.IndexOf("*/", i + 2, StringComparison.Ordinal);
                    i = SkipTo(only, i, close < 0 ? code.Length : close + 1, starts);
                }
                else if (c == '\'')
                {
                    int k = i + 1;
                    while (k < code.Length && code[k] != '\'' && code[k] != '\n')
                    {
                        k += code[k] == '\\' && k + 1 < code.Length && code[k + 1] != '\n' ? 2 : 1;
                    }
                    if (k < code.Length && code[k] == '\'')
                    {
                        Blank(only, i, k + 1);
                        i = k;
                    }
                }
                else if (c == '"')
                {
                    bool at = false, dollar = false;
                    for (int k = i - 1; k >= 0 && (code[k] == '@' || code[k] == '$'); k--)
                    {
                        if (code[k] == '@') at = true; else dollar = true;
                    }
                    int quotes = 1;
                    while (i + quotes < code.Length && code[i + quotes] == '"') quotes++;
                    if (quotes >= 3 && !at) // @"""a""" is a verbatim string that begins with a quote
                    {
                        int close = code.IndexOf(new string('"', quotes), i + quotes, StringComparison.Ordinal);
                        i = SkipTo(only, i, close < 0 ? code.Length : close + quotes - 1, starts);
                        continue;
                    }
                    state.Push(at ? (dollar ? 'I' : '@') : (dollar ? 'i' : '"'));
                    only[i] = ' ';
                }
                else if (state.Count > 1 && c == '{') open.Push(open.Pop() + 1);
                else if (state.Count > 1 && c == '}')
                {
                    if (open.Peek() > 0) open.Push(open.Pop() - 1);
                    else
                    {
                        state.Pop();
                        open.Pop();
                        only[i] = ' ';
                    }
                }
            }
            startsInCode = starts.ToArray();
            return new string(only);
        }

        /// <summary>Blanks out up to and with index `to`, and returns it; the lines that begin on the way are not code.</summary>
        private static int SkipTo(char[] only, int from, int to, List<bool> starts)
        {
            for (int i = from; i < to && i < only.Length; i++)
            {
                if (only[i] == '\n') starts.Add(false);
            }
            Blank(only, from, to + 1);
            return to;
        }

        private static void Blank(char[] only, int from, int to)
        {
            for (int i = from; i < to && i < only.Length; i++)
            {
                if (only[i] != '\n') only[i] = ' ';
            }
        }
    }
}
