---
name: editor_pref_import
old_tool: editor_pref_import
request_type: editorPrefImport
description: "How to write back the values that editor_pref_export saved."
category: editor-settings
tags: [editorprefs, settings, import, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
EditorPrefs belong to the user and to all projects, not to this one. Read the JSON, show the user which keys would
change, and set only those: EditorPrefs.SetString, SetInt, SetFloat or SetBool (key, value).
```
