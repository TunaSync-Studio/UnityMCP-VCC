---
name: ndmf_dependency_audit
old_tool: ndmf_dependency_audit
request_type: ndmfDependencyAudit
description: "How an NDMF plugin says that it runs before or after another plugin, and where to see the order."
category: ndmf-advanced
tags: [ndmf, plugin, order, dependency, note]
params: []
kind: doc
sync: sync
requires: []
qa: clean
---
```text
[assembly: ExportsPlugin(typeof(MyPlugin))]
class MyPlugin : Plugin<MyPlugin>
{
    protected override void Configure()
    {
        InPhase(BuildPhase.Transforming).AfterPlugin("nadena.dev.modular-avatar")
            .Run("My step", ctx => { /* ctx.AvatarRootObject is the copy that is being built */ });
    }
}
The order of the installed plugins: Tools > NDM Framework > Debug Tools > Plugin sequence display.
```
