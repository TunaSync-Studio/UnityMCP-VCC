// Keeps what a snippet changes in an asset that it has just made in the place of
// an older one.
// When AssetDatabase.CreateAsset writes over an asset, or to the path of a deleted
// one, Unity 2022.3 takes the new asset for changed on disk. As soon as anything
// else is made, imported or deleted, it loads the file again: what was changed since
// CreateAsset is gone, without a word, and not even marked as changed any more. Code
// that builds menus or clips works once then, and leaves empty ones when it runs
// again. Materials, animator controllers and prefabs are not affected.
// One more import right after CreateAsset, when there is nothing to lose yet, ends
// that state. Not so in Unity 6: it has the same fault, but that import would take
// away references to objects that are not saved yet.
using System;
using System.IO;
using UnityEditor;

namespace TunaSync.UnityMCP.Editor
{
    /// <summary>MAIN THREAD ONLY.</summary>
    internal static class RemadeAssets
    {
        private static int _snippets;
        private static string _made;

        /// <summary>A snippet runs from here to End().</summary>
        internal static void Begin() => _snippets++;

        internal static void End()
        {
            _snippets--;
            _made = null;
        }

        internal static void BeforeCreating(string path)
        {
#if UNITY_2022_3
            if (_snippets == 0 || path.EndsWith(".meta", StringComparison.Ordinal)) return;
            // The path has an id only when an asset is there, or was there before.
            _made = IsAffected(path) && AssetDatabase.AssetPathToGUID(path) != "" ? path : null;
#endif
        }

        internal static void AfterImport(string[] imported)
        {
            string made = _made;
            _made = null;
            // Between StartAssetEditing and StopAssetEditing it is too late: the changes are gone by now.
            if (made != null && imported.Length == 1 && imported[0] == made) AssetDatabase.ImportAsset(made);
        }

        private static bool IsAffected(string path)
        {
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".mat":
                case ".controller":
                case ".prefab":
                case ".unity":
                    return false;
                default:
                    return true;
            }
        }
    }

    internal sealed class AssetCreationWatcher : UnityEditor.AssetModificationProcessor
    {
        private static void OnWillCreateAsset(string path) => RemadeAssets.BeforeCreating(path);
    }
}
