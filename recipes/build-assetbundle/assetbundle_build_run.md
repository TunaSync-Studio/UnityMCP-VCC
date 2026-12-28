---
name: assetbundle_build_run
old_tool: assetbundle_build_run
request_type: assetbundleBuildRun
description: "Build the project's AssetBundles: every asset that has an AssetBundle name in its Inspector. VRChat makes its own bundles, use the tool vrc_upload for worlds and avatars. Use run_as_job."
category: build-assetbundle
tags: [unity, assetbundle, build]
params:
  - {name: outputPath, type: string, required: true, desc: "Folder for the bundles, e.g. Builds/Bundles"}
  - {name: buildTarget, type: string, required: false, desc: "BuildTarget name, e.g. StandaloneWindows64; default: the target the project is set to"}
kind: recipe
sync: job
requires: []
qa: clean
---
```csharp
string outputPath = (string)args["outputPath"], wanted = (string)args["buildTarget"]; if (string.IsNullOrEmpty(outputPath)) return new { success = false, error = "outputPath required: a folder, e.g. Builds/Bundles" };
var target = EditorUserBuildSettings.activeBuildTarget; if (!string.IsNullOrEmpty(wanted) && (!Enum.TryParse(wanted, true, out target) || !Enum.IsDefined(typeof(BuildTarget), target))) return new { success = false, error = "no build target named '" + wanted + "'" };
if (!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target), target)) return new { success = false, error = "this editor has no module for " + target + "; add it in Unity Hub" };
if (AssetDatabase.GetAllAssetBundleNames().Length == 0) return new { success = false, error = "no asset has an AssetBundle name; give it one at the bottom of its Inspector (AssetImporter.assetBundleName)" };
Directory.CreateDirectory(outputPath); var manifest = BuildPipeline.BuildAssetBundles(outputPath, BuildAssetBundleOptions.None, target);
if (manifest == null) return new { success = false, error = "Unity built nothing; see get_logs" };
return new { success = true, outputPath, target = target.ToString(), bundles = manifest.GetAllAssetBundles().Select(b => new { name = b, kilobytes = new FileInfo(Path.Combine(outputPath, b)).Length / 1024 }).ToArray() };
```
