---
name: addressables_group_create
old_tool: addressables_group_create
request_type: addressablesGroupCreate
description: "Create an Addressables group with the schemas of the project's first group template, like Create > Group in the Addressables window."
category: asset-addressables
tags: [unity, addressables]
params:
  - {name: groupName, type: string, required: true, desc: "Name of the new group"}
kind: recipe
sync: sync
requires: []
qa: review
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
string groupName = (string)args["groupName"]; var holder = T("UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject");
if (holder == null) return new { success = false, error = "Addressables is not in this project" };
if (string.IsNullOrWhiteSpace(groupName)) return new { success = false, error = "groupName required" };
var settings = holder.GetProperty("Settings").GetValue(null) as UnityEngine.Object; if (settings == null) return new { success = false, error = "Addressables is not set up yet: Window > Asset Management > Addressables > Groups > Create Addressables Settings" };
var type = settings.GetType(); var create = type.GetMethods().FirstOrDefault(m => m.Name == "CreateGroup" && m.GetParameters().Length == 6); if (create == null) return new { success = false, error = "this version of Addressables creates groups in another way" };
if (type.GetMethod("FindGroup", new[] { typeof(string) })?.Invoke(settings, new object[] { groupName }) as UnityEngine.Object != null) return new { success = false, error = "there is a group named " + groupName + " already" };
var template = type.GetMethod("GetGroupTemplateObject")?.Invoke(settings, new object[] { 0 }); var schemas = template?.GetType().GetMethod("GetTypes")?.Invoke(template, null) as Type[] ?? new Type[0];
var group = create.Invoke(settings, new object[] { groupName, false, false, true, null, schemas }) as UnityEngine.Object; if (group != null && template != null) template.GetType().GetMethod("ApplyToAddressableAssetGroup")?.Invoke(template, new object[] { group });
AssetDatabase.SaveAssets();
return new { success = group != null, group = group != null ? group.name : null, path = AssetDatabase.GetAssetPath(group), schemas = schemas.Select(s => s.Name).ToArray(), warning = schemas.Length == 0 ? "without a schema nothing in this group is built: add one in the Inspector" : null };
```
