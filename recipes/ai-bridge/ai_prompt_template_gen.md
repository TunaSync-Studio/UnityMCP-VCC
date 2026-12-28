---
name: ai_prompt_template_gen
old_tool: ai_prompt_template_gen
request_type: aiPromptTemplateGen
description: "Write a Markdown form for describing a task to an AI: state, goal, limits, tools."
category: ai-bridge
tags: [ai, prompt, template, markdown]
params:
  - {name: outputPath, type: string, required: true, desc: "New .md file"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string outputPath = (string)args["outputPath"];
if (string.IsNullOrEmpty(outputPath) || !outputPath.EndsWith(".md")) return new { success = false, error = "outputPath required: a new file like Docs/task.md" };
if (File.Exists(outputPath)) return new { success = false, error = outputPath + " exists already, nothing was written" };
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath)));
File.WriteAllText(outputPath, @"# Task

## State now
[the scene, avatar or world, and what is there already]

## Goal
[what should be different afterwards, and how to check it]

## Limits
- Platform and rank: [PC / Android / iOS, performance rank]
- Must not change: [...]
- Style: [...]

## Tools
[which tools and packages may be used]
");
return new { success = true, outputPath };
```
