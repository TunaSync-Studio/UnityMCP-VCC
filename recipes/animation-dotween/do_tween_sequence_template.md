---
name: do_tween_sequence_template
old_tool: do_tween_sequence_template
request_type: doTweenSequenceTemplate
description: "Write a plain Unity script with a looping DOTween Sequence. It does not run inside VRChat: worlds have VRCTween for that."
category: animation-dotween
tags: [dotween, sequence, loop, codegen]
params:
  - {name: outputPath, type: string, required: true, desc: "New .cs file in the project, like Assets/Scripts/Name.cs; the class gets the name of the file"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
object WriteScript(string path, Func<string, string> code, string needs = null, bool editorOnly = false)
{
    if (string.IsNullOrEmpty(path) || !path.EndsWith(".cs") || !System.Text.RegularExpressions.Regex.IsMatch(path.Replace('\\', '/'), "^(Assets|Packages)/")) return new { success = false, error = "outputPath required: a new .cs file in Assets/ or in a package under Packages/" };
    string name = Path.GetFileNameWithoutExtension(path);
    if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^[A-Za-z_]\w*$")) return new { success = false, error = "the file name must be a valid class name: " + name };
    if (File.Exists(path)) return new { success = false, error = path + " exists already, nothing was written" };
    if (needs != null && !AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType(needs) != null)) return new { success = false, error = needs + " is not in this project, the script would not compile. Install its package first" };
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
    File.WriteAllText(path, code(name), Encoding.UTF8);
    AssetDatabase.Refresh();
    string p = path.Replace('\\', '/');
    bool breaksBuilds = editorOnly && p.StartsWith("Assets/") && !p.Contains("/Editor/");
    return new { success = true, outputPath = path, className = name, warning = breaksBuilds ? "not inside an Editor folder: builds and uploads fail as long as the file is there" : null };
}

return WriteScript((string)args["outputPath"], name => $@"using DG.Tweening;
using UnityEngine;

public class {name} : MonoBehaviour
{{
    private Sequence _sequence;

    private void Start()
    {{
        _sequence = DOTween.Sequence();
        _sequence.Append(transform.DOMove(transform.position + Vector3.up, 1f));
        _sequence.Append(transform.DORotate(new Vector3(0f, 180f, 0f), 1f));
        _sequence.SetLoops(-1, LoopType.Yoyo);
    }}

    private void OnDestroy()
    {{
        _sequence.Kill();
    }}
}}
", "DG.Tweening.DOTween");
```
