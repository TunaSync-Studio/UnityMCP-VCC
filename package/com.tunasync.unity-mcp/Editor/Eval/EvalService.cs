// Eval orchestration.
// Contract: submitted source defines `class EditorCommand { static object Execute() }`
// or `Execute(JObject args)` (any namespace, any visibility, public or nonpublic).
// Sequence: await CompileGate idle (bounded by the request deadline) ->
// compile on a background thread (csc is out-of-proc)
// -> invoke Execute() on the MAIN thread, wait for the task it may return ->
// write the return value down (EvalResult, 256 KB cap).
// Stale cached dlls self-heal once: evict + recompile + retry.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using Debug = UnityEngine.Debug;

namespace TunaSync.UnityMCP.Editor
{
    /// <summary>
    /// Defines + assembly reference snapshot. Captured on the main thread
    /// (EditorUserBuildSettings) and handed to background compile work so the
    /// compilers never touch the Unity API.
    /// </summary>
    public sealed class EvalEnv
    {
        public string[] Defines;
        public string[] ReferencePaths;

        /// <summary>
        /// Referenced as well, but a snippet cannot name their types: they bring
        /// along a second copy of types that the snippet means the real ones of.
        /// </summary>
        public string[] HiddenPaths = new string[0];

        /// <summary>
        /// What a compiled snippet bakes in besides its own text: the #if
        /// symbols, and the constants, enum values and default arguments of the
        /// project's assemblies. Part of the cache key - otherwise the same
        /// snippet replays its old answer after a build-target switch or after
        /// the constant it reads was edited.
        /// </summary>
        public string Fingerprint;

        /// <summary>Public stand-ins for System types (Span, ArrayPool, ...) that come with VRChat SDK 3.11.</summary>
        private static readonly string[] StandIns = { "MonoMod.Backports", "MonoMod.ILHelpers" };

        private static readonly Regex InBothRx = new Regex(
            "exists in both '(?<a>[^']+)' and '(?<b>[^']+)'", RegexOptions.CultureInvariant);

        /// <summary>MAIN THREAD ONLY.</summary>
        public static EvalEnv CaptureOnMain()
        {
            string[] defines = EditorUserBuildSettings.activeScriptCompilationDefines ?? new string[0];
            string editorRoot = EditorApplication.applicationContentsPath.Replace('\\', '/').TrimEnd('/') + "/";

            List<string> refs = new List<string>(256);
            List<string> hidden = new List<string>();
            List<string> modules = new List<string>(128);
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Assembly asm = assemblies[i];
                if (asm.IsDynamic) continue;
                string location;
                try { location = asm.Location; }
                catch { continue; }
                if (string.IsNullOrEmpty(location)) continue; // in-memory (previous evals etc)
                if (!seen.Add(location)) continue;
                // The editor's own assemblies are covered by the Unity version.
                if (!location.Replace('\\', '/').StartsWith(editorRoot, StringComparison.OrdinalIgnoreCase))
                {
                    // Still loaded, but its last script was removed and the reload is yet to come.
                    if (!File.Exists(location)) continue;
                    modules.Add(ModuleStamp(asm));
                }
                (HasSecondCopy(asm) ? hidden : refs).Add(location);
            }

            return new EvalEnv
            {
                Defines = defines,
                ReferencePaths = refs.ToArray(),
                HiddenPaths = hidden.ToArray(),
                Fingerprint = BuildFingerprint(defines, modules),
            };
        }

        /// <summary>
        /// Known from the start: the stand-ins, and libraries with a Newtonsoft.Json
        /// inside. Unity's Localization package has one, and nearly every recipe
        /// uses JObject.
        /// </summary>
        internal static bool HasSecondCopy(Assembly asm)
        {
            if (Array.IndexOf(StandIns, asm.GetName().Name) >= 0) return true;
            if (asm == typeof(JObject).Assembly) return false;
            try
            {
                Type copy = asm.GetType(typeof(JObject).FullName, false);
                return copy != null && copy.IsPublic && copy.Assembly == asm;
            }
            catch { return false; }
        }

        /// <summary>
        /// MAIN THREAD ONLY. After a compile that failed because a type exists in two
        /// libraries (CS0433): when one of them is .NET itself or the Newtonsoft.Json
        /// this plugin uses, the snippet means that one, and the other library goes
        /// out of sight. The editor's own ExCSS.Unity has a System.Tuple, for example.
        /// Two libraries of the project stay an error: that choice is the snippet's.
        /// </summary>
        /// <returns>False when there was nothing to hide.</returns>
        internal bool HideSecondCopies(Diagnostic[] diagnostics)
        {
            List<string> refs = new List<string>(ReferencePaths);
            List<string> hidden = new List<string>(HiddenPaths);
            for (int i = 0; i < diagnostics.Length; i++)
            {
                if (diagnostics[i].CsCode != "CS0433") continue;
                Match both = InBothRx.Match(diagnostics[i].Text ?? "");
                if (!both.Success) continue;
                Assembly a = Loaded(both.Groups["a"].Value);
                Assembly b = Loaded(both.Groups["b"].Value);
                if (a == null || b == null || IsOriginal(a) == IsOriginal(b)) continue;
                string copy = (IsOriginal(a) ? b : a).Location;
                if (refs.Remove(copy)) hidden.Add(copy);
            }
            if (hidden.Count == HiddenPaths.Length) return false;
            ReferencePaths = refs.ToArray();
            HiddenPaths = hidden.ToArray();
            return true;
        }

        private static Assembly Loaded(string fullName)
        {
            return Array.Find(AppDomain.CurrentDomain.GetAssemblies(),
                asm => !asm.IsDynamic && asm.FullName == fullName && !string.IsNullOrEmpty(asm.Location));
        }

        private static bool IsOriginal(Assembly asm)
        {
            return asm == typeof(JObject).Assembly || asm.Location.StartsWith(
                Path.GetDirectoryName(typeof(object).Assembly.Location) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Order-independent, so assembly load order never causes a cache miss.</summary>
        internal static string BuildFingerprint(string[] defines, List<string> modules)
        {
            string[] d = (string[])defines.Clone();
            string[] m = modules.ToArray();
            Array.Sort(d, StringComparer.Ordinal);
            Array.Sort(m, StringComparer.Ordinal);
            return string.Join(";", d) + "\n" + string.Join(";", m);
        }

        /// <summary>Name + module version id; the id changes whenever the assembly is rebuilt differently.</summary>
        private static string ModuleStamp(Assembly asm)
        {
            string name = asm.GetName().Name;
            try { return name + ":" + asm.ManifestModule.ModuleVersionId.ToString("N"); }
            catch { return name; }
        }
    }

    internal sealed class LoadedEval
    {
        public Assembly Assembly;
        public bool Cached;
    }

    /// <summary>Compile failure with parsed diagnostics (maps to EVAL_COMPILE_ERROR).</summary>
    internal sealed class EvalCompileException : Exception
    {
        public readonly Diagnostic[] Diagnostics;

        public EvalCompileException(string message, Diagnostic[] diagnostics)
            : base(message)
        {
            Diagnostics = diagnostics ?? new Diagnostic[0];
        }
    }

    /// <summary>A cached dll failed type load (stale against the current domain).</summary>
    internal sealed class EvalStaleAssemblyException : Exception
    {
        public EvalStaleAssemblyException(string message, Exception inner) : base(message, inner) { }
    }

    internal interface IEvalCompiler
    {
        string Name { get; }
        /// <summary>Background thread, one call at a time (EvalCompileQueue). Must not touch the Unity API (env is pre-captured).</summary>
        LoadedEval GetOrCompile(string code, string key, EvalEnv env, CancellationToken ct);
        void Evict(string key);
    }

    public static class EvalService
    {
        // Entries of older plugin/project states are never read again; without a
        // limit they (and the snippet sources next to them) stay forever.
        internal const int CacheMaxAgeDays = 30;
        private const string PrunedSessionKey = "TunaSync.UnityMCP.EvalCachePruned";

        /// <summary>The phase of a job from the moment on in which its snippet runs.</summary>
        internal const string Running = "execute";

        public static string EngineName { get; private set; } = "none";

        private static IEvalCompiler _compiler;
        private static readonly EvalCompileQueue CompileQueue = new EvalCompileQueue();

        /// <summary>Main thread only (Bootstrap). Probes Unity's Roslyn toolchain.</summary>
        public static void Init()
        {
            if (_compiler != null) return;
            string contents = EditorApplication.applicationContentsPath.Replace('\\', '/');
            string cscDll = contents + "/DotNetSdkRoslyn/csc.dll";
            string dotnetExe = contents + "/NetCoreRuntime/dotnet.exe";
            // M-2 (2026-08-12 audit): macOS/Linux Unity ships the runtime as
            // extensionless "dotnet" - the .exe-only probe left eval
            // permanently EVAL_ENGINE_UNAVAILABLE off Windows.
            if (!File.Exists(dotnetExe)) dotnetExe = contents + "/NetCoreRuntime/dotnet";
            string cacheDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "UnityMCP", "evalcache",
                Protocol.Fnv1a32(Protocol.NormalizeProjectPath(McpEditorInfo.ProjectPath)).ToString("x8"));
            if (!SessionState.GetBool(PrunedSessionKey, false))
            {
                SessionState.SetBool(PrunedSessionKey, true);
                DateTime cutoff = DateTime.UtcNow.AddDays(-CacheMaxAgeDays);
                Task.Run(() => PruneCache(cacheDir, cutoff));
            }

            if (File.Exists(cscDll) && File.Exists(dotnetExe))
            {
                _compiler = new CscCompiler(cscDll, dotnetExe, cacheDir);
                EngineName = "csc";
            }
            else
            {
                // No in-proc fallback by design (license-clean distribution).
                // Every eval.run then fails with EVAL_ENGINE_UNAVAILABLE and a
                // pointer at the missing toolchain; everything else still works.
                _compiler = null;
                EngineName = "none";
                Debug.LogError("[UnityMCP] Roslyn toolchain not found under '" + contents +
                               "' (DotNetSdkRoslyn/csc.dll + NetCoreRuntime/dotnet.exe); " +
                               "eval.run is unavailable in this editor install.");
            }
        }

        /// <summary>
        /// MAIN THREAD entry (handler or job executor context). Returns
        /// {result, resultErrors?, logs[], logsDropped?, executionMs, engine, cached, wrapped}.
        /// Throws McpHandlerException for EVAL_COMPILE_ERROR / EVAL_RUNTIME_ERROR.
        /// </summary>
        /// <param name="report">Is told the phase; `Running` before anything of the snippet runs.</param>
        /// <param name="beforeRun">Called once the snippet is compiled, right before it runs.</param>
        /// <param name="args">What the snippet finds in `args`. Not compiled in, so that the dll fits the next ones.</param>
        public static async Task<object> RunAsync(string code, bool captureLogs, CancellationToken ct,
            Action<double?, string, string> report, Action beforeRun = null, JObject args = null)
        {
            if (_compiler == null)
            {
                throw new McpHandlerException(ErrorCodes.EvalEngineUnavailable,
                    EngineName == "none"
                        ? "eval unavailable: this editor install has no DotNetSdkRoslyn/NetCoreRuntime toolchain"
                        : "eval engine not initialized");
            }
            if (string.IsNullOrEmpty(code))
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams, "eval: 'code' is required");
            }
            string written = code;
            code = SnippetCalls.Redirect(written);

            // F-14/F-15: raw statement snippets (recipe bodies, docs-style
            // top-level code) are wrapped into the EditorCommand contract
            // instead of failing with CS8805.
            EvalWrapResult wrap = EvalWrap.Apply(code);

            EvalEnv env = null;
            string key = null;
            int projectCompile = 0;
            bool healed = false;

            while (true)
            {
                if (env == null)
                {
                    if (report != null) report(null, "waiting for compile pipeline", "gate");
                    await CompileGate.AwaitIdleAsync(ct); // resumes on main; bounded by request deadline via ct
                    projectCompile = CompileGate.RunCount;
                    env = EvalEnv.CaptureOnMain();
                    key = ComputeKey(wrap.Source, env.Fingerprint);
                }
                ct.ThrowIfCancellationRequested();
                if (report != null) report(null, "compiling", "compile");

                LoadedEval loaded;
                try
                {
                    // Compile off-main; csc runs out-of-proc.
                    loaded = await CompileQueue.Run(() => _compiler.GetOrCompile(wrap.Source, key, env, ct), ct);
                }
                catch (EvalCompileException cex)
                {
                    // Unity compiled the project meanwhile, and that replaces or deletes
                    // assemblies this snippet refers to (CS0006): not the snippet's fault.
                    if (CompileGate.RunCount != projectCompile)
                    {
                        env = null;
                        continue;
                    }
                    if (env.HideSecondCopies(cex.Diagnostics)) continue;
                    EvalWrapResult other = WrapAgain(code, wrap, cex.Diagnostics);
                    string careful = SnippetCalls.Redirect(written, true);
                    if (other == null && careful != code)
                    {
                        // What is called there can be something else than Unity's method of that name.
                        code = careful;
                        other = wrap.Wrapped ? EvalWrap.Wrap(code, wrap.Async, wrap.TakesArgs, wrap.ArgsDecided) : EvalWrap.Apply(code);
                    }
                    if (other != null)
                    {
                        wrap = other;
                        key = ComputeKey(wrap.Source, env.Fingerprint);
                        continue;
                    }
                    ErrorObj err = ErrorObj.Make(ErrorCodes.EvalCompileError,
                        wrap.Wrapped
                            ? cex.Message + " (snippet was auto-wrapped into 'class EditorCommand " +
                              "{ static object Execute() }'; diagnostic lines are mapped back to your input)"
                            : cex.Message);
                    err.Diagnostics = MapWrappedDiagnostics(cex.Diagnostics, wrap);
                    throw new McpHandlerException(err);
                }
                // Back on the main thread (Unity SynchronizationContext).

                MethodInfo mi;
                try
                {
                    mi = FindExecute(loaded.Assembly, loaded.Cached, args != null);
                }
                catch (EvalStaleAssemblyException)
                {
                    if (loaded.Cached && !healed)
                    {
                        healed = true;
                        await EvictAsync(key, ct);
                        continue; // recompile once (self-heal)
                    }
                    throw new McpHandlerException(ErrorCodes.EvalRuntimeError,
                        "eval assembly failed to load its types");
                }
                catch (Exception ex) when (IsStaleLoadFailure(ex))
                {
                    // Fresh dll failing its type scan: reference problem, not stale cache.
                    throw new McpHandlerException(ErrorCodes.EvalRuntimeError,
                        "eval assembly type scan failed: " + ex.Message);
                }

                CheckReturnType(mi);
                bool takesArgs = mi.GetParameters().Length > 0;
                if (args != null && args.Count > 0 && !takesArgs)
                {
                    throw new McpHandlerException(ErrorCodes.InvalidParams,
                        "eval.run: 'args' was given, but the code does not take it, so nothing ran. Statements read it as " +
                        "the JObject 'args' and must not declare one themselves; a class takes it as Execute(JObject args)");
                }

                // Cancellation (client cancel, lease takeover, closed session,
                // deadline) can land while csc runs or while this continuation
                // waits for the main thread: never start user code for a
                // request that has already been answered.
                ct.ThrowIfCancellationRequested();
                McpEditorInfo.ThrowIfDisabled(checkMarker: false);

                LogCapture.LogScope scope = captureLogs ? LogCapture.BeginScope() : null;
                EvalResult result;
                RemadeAssets.Begin();
                // Unity begins a new undo step when somebody clicks or types in its window. Without
                // that, one Ctrl+Z would take back everything the client has done since.
                Undo.IncrementCurrentGroup();
                SceneChanges changes = SceneChanges.Watch(written);
                Task unfinished = null;
                Stopwatch sw = Stopwatch.StartNew();
                try
                {
                    // Taking stock of a large scene can take time. Check again just before the call.
                    McpEditorInfo.ThrowIfDisabled();
                    ct.ThrowIfCancellationRequested();
                    if (beforeRun != null) beforeRun();
                    if (report != null) report(null, "executing", Running);
                    Task<EvalResult> run = InvokeAsync(mi, takesArgs ? new object[] { args ?? new JObject() } : null, ct,
                        task => unfinished = task);
                    // Cancellation can finish the call synchronously while the snippet still runs.
                    if (changes != null && (!run.IsCompleted || unfinished != null)) changes.Wait();
                    result = await run;
                }
                catch (McpHandlerException) { throw; }
                catch (TargetInvocationException tie)
                {
                    // The user code ran and threw: genuine runtime error, never self-heal.
                    Exception inner = tie.InnerException ?? tie;
                    ErrorObj err = ErrorObj.Make(ErrorCodes.EvalRuntimeError,
                        inner.GetType().Name + ": " + inner.Message);
                    err.UnityStack = FirstLine(inner.StackTrace);
                    if (scope != null)
                    {
                        err.ConsoleErrors = scope.ErrorMessages();
                        // The logs emitted before the throw are exactly what you
                        // debug with - keep them on the error (F-6).
                        err.Detail = new { logs = scope.Drain(), logsDropped = scope.Dropped };
                    }
                    throw new McpHandlerException(err);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex) when (loaded.Cached && !healed && IsStaleLoadFailure(ex))
                {
                    // JIT/binding failure before the body ran, from a stale cached dll.
                    healed = true;
                    await EvictAsync(key, ct);
                    continue;
                }
                catch (Exception ex)
                {
                    ErrorObj err = ErrorObj.Make(ErrorCodes.EvalRuntimeError,
                        ex.GetType().Name + ": " + ex.Message);
                    err.UnityStack = FirstLine(ex.StackTrace);
                    if (scope != null)
                    {
                        err.ConsoleErrors = scope.ErrorMessages();
                        err.Detail = new { logs = scope.Drain(), logsDropped = scope.Dropped };
                    }
                    throw new McpHandlerException(err);
                }
                finally
                {
                    sw.Stop();
                    if (changes != null && unfinished == null) changes.Keep();
                    else if (changes != null)
                    {
                        Task ignored = unfinished.ContinueWith(t => changes.Keep(),
                            TaskScheduler.FromCurrentSynchronizationContext());
                    }
                    Undo.FlushUndoRecordObjects(); // into this step, not the next one
                    RemadeAssets.End();
                    // Dispose only unregisters the scope; Drain() below still works.
                    if (scope != null) scope.Dispose();
                    // Whoever asks next must not hear what was so before the snippet: that play
                    // mode has not begun, or that nothing is being compiled.
                    MainThreadPump.PublishSnapshot();
                }

                return new
                {
                    result = result.ToToken(),
                    resultErrors = result.Errors,
                    logs = scope != null ? scope.Drain() : new LogCapture.Entry[0],
                    logsDropped = scope != null ? scope.Dropped : null,
                    executionMs = sw.ElapsedMilliseconds,
                    engine = EngineName,
                    cached = loaded.Cached,
                    wrapped = wrap.Wrapped,
                };
            }
        }

        // ---- internals ------------------------------------------------------

        private const string UseAwait =
            "To wait for something, use await, in a class with 'static async Task<object> Execute()'";

        internal static void CheckReturnType(MethodInfo mi)
        {
            if (mi.ReturnType == typeof(void) && mi.IsDefined(typeof(AsyncStateMachineAttribute), false))
            {
                throw new McpHandlerException(ErrorCodes.EvalRuntimeError,
                    "Nothing ran. Change async void Execute() to async Task or async Task<object> so Unity can wait for it.");
            }
            if (typeof(IEnumerator).IsAssignableFrom(mi.ReturnType))
            {
                throw new McpHandlerException(ErrorCodes.EvalRuntimeError,
                    "Execute() returns an IEnumerator, a coroutine that nobody would run: nothing of it ran. " + UseAwait);
            }
        }

        // Results can include subclasses with their own equality rules. Only identity proves a cycle.
        private sealed class TaskIdentity : IEqualityComparer<Task>
        {
            public bool Equals(Task x, Task y) => ReferenceEquals(x, y);
            public int GetHashCode(Task task) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(task);
        }

        /// <summary>
        /// MAIN THREAD. Runs Execute(), waits for the task it may return, and writes
        /// the result down. What the snippet throws, at whatever point, arrives as a
        /// TargetInvocationException, so that it is never taken for a stale dll.
        /// </summary>
        internal static async Task<EvalResult> InvokeAsync(MethodInfo execute, object[] args, CancellationToken ct,
            Action<Task> goesOn)
        {
            object value = execute.Invoke(null, args);
            try
            {
                HashSet<Task> seen = null;
                for (Task task = EvalResult.AsTask(value); task != null; task = EvalResult.AsTask(value))
                {
                    if (seen == null) seen = new HashSet<Task>(new TaskIdentity());
                    if (!seen.Add(task))
                        throw new InvalidOperationException("The returned tasks form a cycle. Return the final value instead.");
                    await EndOf(task, ct, goesOn);
                    value = EvalResult.ResultOf(task);
                }
                // Let EndOf see any unfinished inner task first. Writing the result can run user code.
                ct.ThrowIfCancellationRequested();
                // Written down it would be {}: a success of something that never ran.
                if (value is IEnumerator && !(value is IEnumerable))
                {
                    throw new InvalidOperationException(
                        "the code returned an IEnumerator, a coroutine that nobody runs here. " + UseAwait);
                }
                return EvalResult.Of(value);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new TargetInvocationException(ex);
            }
        }

        /// <summary>
        /// Waits without blocking Unity, which the task needs to get on. A task cannot
        /// be stopped from outside: when the request is over first, it goes on, and
        /// the console gets its error.
        /// </summary>
        private static async Task EndOf(Task task, CancellationToken ct, Action<Task> goesOn)
        {
            if (!task.IsCompleted)
            {
                TaskCompletionSource<bool> over = new TaskCompletionSource<bool>();
                using (ct.Register(() => over.TrySetResult(true))) await Task.WhenAny(task, over.Task);
                if (!task.IsCompleted)
                {
                    goesOn(task);
                    Task ignored = task.ContinueWith(t => Debug.LogException(t.Exception.GetBaseException()),
                        TaskContinuationOptions.OnlyOnFaulted);
                    throw new OperationCanceledException(ct);
                }
            }
            await task;
        }

        /// <summary>
        /// Whether a snippet needs `args` or an async method is a guess from its
        /// text. When the compiler says that it was wrong: the same snippet with the
        /// other choice. Null when that is not what is wrong.
        /// </summary>
        internal static EvalWrapResult WrapAgain(string code, EvalWrapResult tried, Diagnostic[] diagnostics)
        {
            if (!tried.Wrapped) return null;
            bool async = tried.Async;
            bool args = tried.TakesArgs;
            for (int i = 0; i < diagnostics.Length; i++)
            {
                string cs = diagnostics[i].CsCode;
                string text = diagnostics[i].Text ?? "";
                if (cs == "CS4032" || cs == "CS4033") async = true; // await outside of an async method
                // The same for `await task;`, which reads like `Type name;`, and for `await (task)`.
                if ((cs == "CS0246" || cs == "CS0103") && text.Contains("'await'")) async = true;
                if (tried.ArgsDecided || !text.Contains("'args'")) continue;
                if (cs == "CS0103") args = true; // does not exist
                else if (cs == "CS0128" || cs == "CS0136") args = false; // declared twice
            }
            if (async == tried.Async && args == tried.TakesArgs) return null;
            return EvalWrap.Wrap(code, async, args, tried.ArgsDecided || args != tried.TakesArgs);
        }

        /// <summary>In its turn as well: the main thread must not wait for a compile.</summary>
        private static Task EvictAsync(string key, CancellationToken ct)
        {
            return CompileQueue.Run(() =>
            {
                _compiler.Evict(key);
                return true;
            }, ct);
        }

        /// <summary>
        /// Maps compiler line numbers on auto-wrapped source back to the
        /// caller's input lines. Header-region diagnostics (line <=
        /// LineOffset: duplicate alias etc.) keep the raw line and gain a
        /// marker in the text.
        /// </summary>
        private static Diagnostic[] MapWrappedDiagnostics(Diagnostic[] diagnostics, EvalWrapResult wrap)
        {
            if (wrap.LineOffset == 0 || diagnostics == null) return diagnostics;
            for (int i = 0; i < diagnostics.Length; i++)
            {
                Diagnostic d = diagnostics[i];
                if (d == null) continue;
                if (d.Line > wrap.LineOffset)
                {
                    d.Line -= wrap.LineOffset;
                }
                else if (d.Line > 0)
                {
                    d.Text = "[in auto-wrap header] " + d.Text;
                }
            }
            return diagnostics;
        }

        /// <summary>Execute() or Execute(JObject): of a class with both, the one for this call.</summary>
        private static MethodInfo FindExecute(Assembly asm, bool cached, bool withArgs)
        {
            Type[] types;
            try
            {
                types = asm.GetTypes();
            }
            catch (ReflectionTypeLoadException rtle)
            {
                if (cached)
                {
                    throw new EvalStaleAssemblyException("cached eval dll failed type load", rtle);
                }
                // Fresh compile with a partially loadable set: use what loaded.
                List<Type> ok = new List<Type>();
                Type[] partial = rtle.Types ?? new Type[0];
                for (int i = 0; i < partial.Length; i++)
                {
                    if (partial[i] != null) ok.Add(partial[i]);
                }
                types = ok.ToArray();
            }
            catch (Exception ex) when (cached && IsStaleLoadFailure(ex))
            {
                throw new EvalStaleAssemblyException("cached eval dll failed type scan", ex);
            }

            const BindingFlags any =
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (int i = 0; i < types.Length; i++)
            {
                Type t = types[i];
                if (t == null || t.Name != "EditorCommand") continue;
                MethodInfo without = t.GetMethod("Execute", any, null, Type.EmptyTypes, null);
                MethodInfo with = t.GetMethod("Execute", any, null, new[] { typeof(JObject) }, null);
                MethodInfo found = withArgs ? with ?? without : without ?? with;
                if (found != null) return found;
            }

            throw new McpHandlerException(ErrorCodes.EvalRuntimeError,
                "contract violation: 'class EditorCommand { static object Execute() }' (or Execute(JObject args)) " +
                "not found in submitted code");
        }

        private static bool IsStaleLoadFailure(Exception ex)
        {
            return ex is TypeLoadException
                || ex is FileNotFoundException
                || ex is FileLoadException
                || ex is MissingMethodException
                || ex is BadImageFormatException;
        }

        /// <summary>
        /// Deletes this project's compiled snippets last written before the
        /// cutoff. Background thread, best-effort: a file that is in use or
        /// already gone is skipped, and a deleted entry is simply recompiled.
        /// </summary>
        internal static int PruneCache(string cacheDir, DateTime cutoffUtc)
        {
            int removed = 0;
            try
            {
                if (!Directory.Exists(cacheDir)) return 0;
                foreach (string file in Directory.GetFiles(cacheDir))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext != ".dll" && ext != ".cs" && ext != ".rsp") continue;
                    if (Path.GetFileName(file).StartsWith("__", StringComparison.Ordinal)) continue; // shared shim source
                    try
                    {
                        if (File.GetLastWriteTimeUtc(file) >= cutoffUtc) continue;
                        File.Delete(file);
                        removed++;
                    }
                    catch { }
                }
            }
            catch { }
            return removed;
        }

        internal static string ComputeKey(string code, string fingerprint)
        {
            using (SHA256 sha = SHA256.Create())
            {
                string material = code + "\n" + McpEditorInfo.UnityVersion + "\n" + McpEditorInfo.PluginVersion +
                                  "\n" + fingerprint;
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(material));
                StringBuilder sb = new StringBuilder(16);
                for (int i = 0; i < 8; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString(); // first 16 hex chars
            }
        }

        private static string FirstLine(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            int nl = text.IndexOf('\n');
            string line = nl >= 0 ? text.Substring(0, nl) : text;
            line = line.Trim();
            return line.Length > 0 ? line : null;
        }
    }
}
