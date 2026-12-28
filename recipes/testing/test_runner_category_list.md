---
name: test_runner_category_list
old_tool: test_runner_category_list
request_type: testRunnerCategoryList
description: "List the test categories of the project ([Category] in NUnit) with examples. unity_test_run can run only one of them."
category: testing
tags: [unity, test, test-runner, category]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var type = T("NUnit.Framework.CategoryAttribute"); if (type == null) return new { success = false, error = "the Test Framework is not in this project" };
IEnumerable<string> Names(MemberInfo m) => m.GetCustomAttributes(type, true).Select(a => (string)type.GetProperty("Name").GetValue(a));
var all = TypeCache.GetMethodsWithAttribute(type).SelectMany(m => Names(m).Select(n => (n, at: m.DeclaringType.FullName + "." + m.Name))).Concat(TypeCache.GetTypesWithAttribute(type).SelectMany(t => Names(t).Select(n => (n, at: t.FullName))));
return new { success = true, categories = all.GroupBy(x => x.n).OrderBy(g => g.Key).Select(g => new { category = g.Key, places = g.Count(), examples = g.Select(x => x.at).OrderBy(x => x).Take(5).ToArray() }).ToArray() };
```
