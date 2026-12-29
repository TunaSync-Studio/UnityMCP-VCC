# Recipe Format

A recipe is a markdown file under `recipes/<category>/<name>.md`:
YAML-ish frontmatter + one ```csharp block.

```
---
name: vrc_physbone_audit          # find_recipe exact-match key
old_tool: vrc_physbone_audit      # legacy tool name (same unless renamed)
request_type: vrcPhysBoneAudit    # legacy wire name (provenance)
description: "..."                # searched
category: vrchat-avatar           # directory + resource uri segment
tags: [vrchat, physbone, audit]   # searched; words people use for it
params:
  - {name: avatarPath, type: string, required: true, desc: "..."}   # exactly this form, one line each
kind: recipe | redirect | doc     # redirect = "use new tool X"; doc = guidance only
sync: sync | job                  # job = can take minutes; runs as a background job when it is run by name
requires: []                      # needs this in the project: vrcsdk, ugui, test-framework
qa: clean | review                # review = extracted heuristically, verify on first use
---
```csharp
// body: C# statements. Inputs arrive as JObject `args`.
// Must end with `return <object>;`.
```
```

Recipes with `kind: recipe` carry a ` ```csharp ` block; `kind: doc` and
`kind: redirect` carry a ` ```text ` block instead (guidance / pointer, not
runnable code). A `source:` line existed in the internal pipeline and is
stripped from shipped recipes — you will not find it in this tree.

## Execution contract

`execute_editor_command {recipe:"vrc_physbone_audit", args:{avatarPath:"Milk"}}`
runs a recipe by its name. The server looks up the code and compares `args` with
`params`: an argument that the recipe does not know, or a required one that is
missing, is answered with the list of its arguments, and nothing runs.

The body is the inside of a method. `using X;` lines and a
`// requires-using: A, B` line at its top become `using` directives. The values
arrive in a JObject named `args`; the body must not declare one itself. What was
not given is missing in it: the recipe uses the default named in `params`.

Changed copies go into `execute_editor_command {code, args}`, with the same
`args`. (With a Unity package older than 2.7.0 the server writes them into the
code as its first line.)

What the recipes have in common:

- `success = false` comes with an `error` that says what to do. Some errors come
  as a failed call with that text instead.
- Objects are found by name or path (`Avatar/Armature/Hips`) while they are
  active. A name that does not exist, or that several objects have, is an error,
  never a reason to take another object.
- Scene changes recorded by Unity can be undone with Ctrl+Z, one step per run.
  Changes to files cannot.
- A recipe that could change many things at once reports first, or needs the
  folder or the root object.

## Index

`recipes/_index.json` is the only file the server loads at boot:
`[{name, category, tags, description, kind, sync, requires, qa, path, sha1}]`.
It is generated from the recipe files when a release is built. A recipe that
you add by hand is not found until it is in this file.
`sha1` is computed over the recipe BODY with the front matter removed —
hashing the whole file will mismatch on every entry; that is expected.

## find_recipe behavior

1. Exact `name` match (case-insensitive) → that recipe's full body, alone.
2. Otherwise ranked by the words of the query, in any grammatical form: the
   name counts most, then tags, description and category; rare words count more
   than common ones, and words with the same meaning find each other. Common
   Japanese words work too. The best ones come with `args`, a line per parameter,
   and notes with their text (`names_only` for just the list). `notInLibrary`
   names the words that no recipe has.

Recipes are also MCP resources: `recipe://<category>/<name>`.
