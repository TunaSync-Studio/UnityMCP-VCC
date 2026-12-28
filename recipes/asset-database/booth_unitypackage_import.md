---
name: booth_unitypackage_import
old_tool: booth_unitypackage_import
request_type: boothUnitypackageImport
description: "Look into a .unitypackage, for example from BOOTH, before you import it: what is new, which of your files it would overwrite, which scripts it brings. Imports nothing; do that afterwards with the tool asset_import. Unity waits while a large file is read."
category: asset-database
tags: [vrchat, booth, unitypackage, import]
params:
  - {name: packagePath, type: string, required: true, desc: "Full path of the .unitypackage"}
kind: recipe
sync: sync
requires: []
qa: review
---
```csharp
// requires-using: System.IO.Compression

string file = (string)args["packagePath"]; if (string.IsNullOrEmpty(file) || !File.Exists(file)) return new { success = false, error = "packagePath required: an existing .unitypackage" };
var paths = new Dictionary<string, string>(); var same = new Dictionary<string, bool>(); var head = new byte[512]; var buffer = new byte[1 << 20];
try
{
    using var zip = new GZipStream(File.OpenRead(file), CompressionMode.Decompress); // a tar file with <guid>/pathname and <guid>/asset
    int Fill(byte[] into, int count, Stream from) { int n = 0, k; while (n < count && (k = from.Read(into, n, count - n)) > 0) n += k; return n; }
    while (Fill(head, 512, zip) == 512 && head[0] != 0)
    {
        var parts = Encoding.UTF8.GetString(head, 0, 100).Split('\0')[0].Split('/').Where(p => p != "" && p != ".").ToArray(); string octal = Encoding.ASCII.GetString(head, 124, 12).Trim('\0', ' '), guid = parts.Length == 2 ? parts[0] : null, kind = parts.Length == 2 ? parts[1] : null; long size = octal == "" ? 0 : Convert.ToInt64(octal, 8), data = size;
        string existing = kind == "asset" ? AssetDatabase.GUIDToAssetPath(guid) : ""; bool equal = existing != "" && File.Exists(existing) && new FileInfo(existing).Length == size; var text = new StringBuilder();
        using (var mine = equal ? File.OpenRead(existing) : null)
            for (long left = (size + 511) / 512 * 512; left > 0;)
            {
                int n = Fill(buffer, (int)Math.Min(buffer.Length, left), zip), used = (int)Math.Min(n, data); if (n == 0) return new { success = false, error = "the package ends too early: download it again" }; left -= n; data -= used;
                if (kind == "pathname") text.Append(Encoding.UTF8.GetString(buffer, 0, used));
                if (equal) { var other = new byte[used]; equal = Fill(other, used, mine) == used && other.AsSpan().SequenceEqual(buffer.AsSpan(0, used)); }
            }
        if (kind == "pathname") paths[guid] = text.ToString().Split('\n')[0].Trim(); else if (kind == "asset") same[guid] = equal;
    }
}
catch (Exception e) { return new { success = false, error = "packagePath: this is not a Unity package, or it is damaged: " + e.Message }; }
if (paths.Count == 0) return new { success = false, error = "packagePath: this is not a Unity package" };
var files = paths.Where(p => same.ContainsKey(p.Key)).Select(p => { string mine = AssetDatabase.GUIDToAssetPath(p.Key); return new { path = p.Value, mine = mine != "" && File.Exists(mine) ? mine : null, equal = same[p.Key], taken = !File.Exists(mine) && File.Exists(p.Value) }; }).OrderBy(f => f.path).ToList();
var replaced = files.Where(f => f.mine != null && !f.equal).ToList(); var taken = files.Where(f => f.taken).ToList();
return new { success = true, package = Path.GetFileName(file), files = files.Count, newFiles = files.Count(f => f.mine == null && !f.taken), unchanged = files.Count(f => f.equal), overwrites = replaced.Count, overwritten = replaced.Take(100).Select(f => f.mine).ToArray(), sameNameOtherFile = taken.Take(100).Select(f => f.path).ToArray(),
    scripts = files.Where(f => f.path.EndsWith(".cs") || f.path.EndsWith(".dll")).Select(f => f.path).Take(50).ToArray(), outsideAssets = files.Where(f => !f.path.StartsWith("Assets/")).Select(f => f.path).Take(50).ToArray(), folders = files.GroupBy(f => string.Join("/", f.path.Split('/').Take(3))).OrderByDescending(g => g.Count()).Take(30).Select(g => new { folder = g.Key, files = g.Count() }).ToArray(), next = "asset_import {path} imports it. Import settings (.meta files) are not compared here." };
```
