---
name: package_publishing_audit
old_tool: package_publishing_audit
request_type: packagePublishingAudit
description: "Read whether Unity's Asset Store Publishing Tools are in the project, and their version."
category: asset-publish
tags: [asset-store, publishing]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.asset-store-tools"); var type = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic && a.GetName().Name.StartsWith("asset-store-tools")).FirstOrDefault();
return new { success = true, installed = package != null || type != null, version = package != null ? package.version : null, note = package == null && type == null ? "They are a free package of Unity in the Asset Store." : null };
```
