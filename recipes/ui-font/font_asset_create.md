---
name: font_asset_create
old_tool: font_asset_create
request_type: fontAssetCreate
description: "Make a TextMeshPro font asset out of a font file. It is dynamic: it draws characters when a text needs them; those of your texts can be put in right away."
category: ui-font
tags: [unity, textmeshpro, font, ui]
params:
  - {name: fontPath, type: string, required: true, desc: "Font file in the project, like Assets/Fonts/MyFont.ttf"}
  - {name: outputPath, type: string, required: false, desc: "New asset; default next to the font, with SDF at the end of the name"}
  - {name: characters, type: string, required: false, desc: "Characters to put in now, e.g. the texts of your menu"}
  - {name: samplingSize, type: integer, required: false, desc: "Size at which a character is drawn into the atlas, default 90"}
  - {name: atlasSize, type: integer, required: false, desc: "enum: 512|1024|2048|4096 - default 1024"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
// requires-using: UnityEngine.TextCore.LowLevel
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var type = T("TMPro.TMP_FontAsset"); if (type == null) return new { success = false, error = "TextMeshPro is not in this project" };
if (Shader.Find("TextMeshPro/Mobile/Distance Field") == null) return new { success = false, error = "TextMeshPro's own files are missing: Window > TextMeshPro > Import TMP Essential Resources" };
string fontPath = (string)args["fontPath"], outputPath = (string)args["outputPath"], characters = (string)args["characters"]; int size = (int?)args["samplingSize"] ?? 90, atlas = (int?)args["atlasSize"] ?? 1024;
var font = string.IsNullOrEmpty(fontPath) ? null : AssetDatabase.LoadAssetAtPath<Font>(fontPath); if (font == null) return new { success = false, error = "fontPath required: a font file in the project; there is none at '" + fontPath + "'" };
if (string.IsNullOrEmpty(outputPath)) outputPath = fontPath.Substring(0, fontPath.LastIndexOf('.')) + " SDF.asset";
if (!outputPath.StartsWith("Assets/") || !outputPath.EndsWith(".asset") || File.Exists(outputPath)) return new { success = false, error = "outputPath must be a new .asset file in Assets/: " + outputPath + (File.Exists(outputPath) ? " exists already" : "") };
if (size < 16 || size > 300 || !new[] { 512, 1024, 2048, 4096 }.Contains(atlas)) return new { success = false, error = "samplingSize: 16 to 300; atlasSize: 512, 1024, 2048 or 4096" };
var create = type.GetMethods(BindingFlags.Public | BindingFlags.Static).First(m => m.Name == "CreateFontAsset" && m.GetParameters().Length == 8 && m.GetParameters()[0].ParameterType == typeof(Font));
var asset = create.Invoke(null, new object[] { font, size, Mathf.Max(5, size / 10), GlyphRenderMode.SDFAA, atlas, atlas, Enum.Parse(create.GetParameters()[6].ParameterType, "Dynamic"), true }) as ScriptableObject;
if (asset == null) return new { success = false, error = "Unity could not read the font: turn on Include Font Data in its import settings" };
object Get(string n) => type.GetField(n)?.GetValue(asset) ?? type.GetProperty(n)?.GetValue(asset);
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))); asset.name = Path.GetFileNameWithoutExtension(outputPath); AssetDatabase.CreateAsset(asset, outputPath);
var material = (Material)Get("material"); material.name = asset.name + " Material"; AssetDatabase.AddObjectToAsset(material, asset);
foreach (var texture in (Texture2D[])Get("atlasTextures")) { texture.name = asset.name + " Atlas"; AssetDatabase.AddObjectToAsset(texture, asset); }
string missing = null;
if (!string.IsNullOrEmpty(characters))
{
    var add = type.GetMethods().First(m => m.Name == "TryAddCharacters" && m.GetParameters().Length == 3 && m.GetParameters()[0].ParameterType == typeof(string)); var call = new object[] { new string(characters.Where(c => !char.IsControl(c)).Distinct().ToArray()), null, false };
    add.Invoke(asset, call); missing = call[1] as string;
}
EditorUtility.SetDirty(asset); AssetDatabase.SaveAssetIfDirty(asset); AssetDatabase.ImportAsset(outputPath);
return new { success = true, outputPath, atlases = ((Texture2D[])Get("atlasTextures")).Length, atlasSize = atlas, notInTheFont = string.IsNullOrEmpty(missing) ? null : missing, fontFileMegabytes = Math.Round(new FileInfo(Path.GetFullPath(fontPath)).Length / 1048576.0, 1), note = "the font file goes into every build that uses this asset" };
```
