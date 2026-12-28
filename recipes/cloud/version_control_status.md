---
name: version_control_status
old_tool: version_control_status
request_type: versionControlStatus
description: "Read how the project is versioned: Unity's own version control, whether .meta files are visible and files are saved as text, and the Git repository it lies in."
category: cloud
tags: [git, version-control, meta-files]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp

string git = null; for (var d = new DirectoryInfo(Directory.GetCurrentDirectory()); d != null && git == null; d = d.Parent) if (Directory.Exists(Path.Combine(d.FullName, ".git")) || File.Exists(Path.Combine(d.FullName, ".git"))) git = d.FullName;
bool on = UnityEditor.VersionControl.Provider.enabled && UnityEditor.VersionControl.Provider.isActive; bool text = EditorSettings.serializationMode == SerializationMode.ForceText;
return new { success = true, mode = VersionControlSettings.mode, connected = on, gitRepository = git, gitIgnore = git != null && File.Exists(Path.Combine(git, ".gitignore")), serialization = EditorSettings.serializationMode.ToString(), hint = git != null && (!text || VersionControlSettings.mode == "Hidden Meta Files") ? "For Git, set Visible Meta Files and Asset Serialization: Force Text (Project Settings)." : null };
```
