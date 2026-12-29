// asset.importPackage (P2-1): first-class .unitypackage import.
// BOOTH assets arrive as .unitypackage and are the entry point of avatar
// work; interactive is always false (no import dialog - this is an
// automation surface). New/changed asset paths are captured by an
// AssetPostprocessor collector scoped to the import window.
// A package that contains scripts triggers a compile + domain reload: the
// in-flight request then answers DOMAIN_RELOAD while the import itself
// completes - verify afterwards instead of re-importing blindly.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;

namespace TunaSync.UnityMCP.Editor
{
    internal static class AssetHandlers
    {
        /// <summary>
        /// Ends when the last requested import has ended. Imports run one at a
        /// time: Unity's callbacks do not say which request they belong to.
        /// </summary>
        private static Task _lastImport = Task.CompletedTask;

        public static void RegisterAll()
        {
            Dispatcher.RegisterMethod("asset.importPackage", true, ImportPackage, startsLate: true);
        }

        internal static async Task<object> ImportPackage(JObject p, RequestContext ctx)
        {
            JToken pathTok = p != null ? p["path"] : null;
            string file = pathTok != null && pathTok.Type != JTokenType.Null
                ? pathTok.Value<string>()
                : null;
            if (string.IsNullOrEmpty(file))
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams,
                    "asset.importPackage: 'path' is required");
            }
            string full = Path.GetFullPath(file);
            if (!File.Exists(full))
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams,
                    "asset.importPackage: file not found: " + full);
            }
            if (!full.EndsWith(".unitypackage", StringComparison.OrdinalIgnoreCase))
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams,
                    "asset.importPackage: not a .unitypackage: " + full);
            }

            Task before = _lastImport;
            TaskCompletionSource<bool> ended = new TaskCompletionSource<bool>();
            _lastImport = ended.Task;
            await before;
            try
            {
                McpEditorInfo.ThrowIfDisabled();
                ctx.Token.ThrowIfCancellationRequested();
                ctx.MarkStarted();
                return await ImportNow(full, ctx.Token);
            }
            finally
            {
                ended.SetResult(true);
            }
        }

        /// <summary>
        /// Whether one of Unity's import callbacks is about this file. The user or a script
        /// can import another package in the same moment. Unity names a package by its path
        /// without the extension.
        /// </summary>
        internal static bool IsAbout(string file, string unityName)
        {
            if (string.IsNullOrEmpty(unityName)) return true;
            string mine = Path.ChangeExtension(file, null).Replace('\\', '/');
            string said = unityName.Replace('\\', '/');
            return string.Equals(said, mine, StringComparison.OrdinalIgnoreCase)
                || string.Equals(said, mine.Substring(mine.LastIndexOf('/') + 1), StringComparison.OrdinalIgnoreCase);
        }

        private static async Task<object> ImportNow(string full, CancellationToken token)
        {
            TaskCompletionSource<bool> done = new TaskCompletionSource<bool>();
            List<string> assets = new List<string>();
            AssetDatabase.ImportPackageCallback started = name =>
            {
                if (IsAbout(full, name)) assets.Clear(); // what came before belongs to another package
            };
            AssetDatabase.ImportPackageCallback completed = name =>
            {
                if (IsAbout(full, name)) done.TrySetResult(true);
            };
            AssetDatabase.ImportPackageFailedCallback failed = (name, error) =>
            {
                if (!IsAbout(full, name)) return;
                done.TrySetException(new McpHandlerException(ErrorCodes.HandlerException,
                    "asset.importPackage failed for '" + full + "': " + error));
            };
            ImportedAssets.Collecting = assets;
            AssetDatabase.importPackageStarted += started;
            AssetDatabase.importPackageCompleted += completed;
            AssetDatabase.importPackageFailed += failed;
            try
            {
                // The deadline ends the wait for a file Unity never answers for.
                using (token.Register(() => done.TrySetCanceled()))
                {
                    AssetDatabase.ImportPackage(full, false);
                    await done.Task;
                    return new
                    {
                        imported = true,
                        package = Path.GetFileNameWithoutExtension(full),
                        packagePath = full,
                        assetCount = assets.Count,
                        assets,
                        // Two ways this list misleads, both named rather than fixed:
                        // 0 read identically to "empty package" / "failed", and the
                        // collector is a global AssetPostprocessor - anything Unity
                        // imported during the window lands here, package or not.
                        note = assets.Count == 0
                            ? "no assets were imported or changed: the package content already matches the project (Unity skips identical assets). This is success, not an empty or failed package."
                            : "assets[] lists everything Unity imported while this package was importing - a busy editor can add unrelated entries (e.g. ProjectSettings after a domain reload); it is not a manifest of the package.",
                    };
                }
            }
            finally
            {
                AssetDatabase.importPackageStarted -= started;
                AssetDatabase.importPackageCompleted -= completed;
                AssetDatabase.importPackageFailed -= failed;
                ImportedAssets.Collecting = null;
            }
        }
    }

    /// <summary>
    /// Where the asset paths go while a package is importing. Not a field of the
    /// postprocessor: Unity 6 lists static fields in those as a risk for
    /// repeatable imports.
    /// </summary>
    internal static class ImportedAssets
    {
        internal static List<string> Collecting;
    }

    internal sealed class AssetImportCollector : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(
            string[] importedAssets, string[] deletedAssets,
            string[] movedAssets, string[] movedFromAssetPaths)
        {
            ImportedAssets.Collecting?.AddRange(importedAssets);
            RemadeAssets.AfterImport(importedAssets);
        }
    }
}
