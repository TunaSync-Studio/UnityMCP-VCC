---
name: light_cookie_assign
old_tool: light_cookie_assign
request_type: lightCookieAssign
description: "List the lights of the open scenes that have a cookie texture, inactive ones included. Only reads."
category: lighting
tags: [light, cookie, pattern]
params: []
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
string At(Transform t) { var s = t.name; while ((t = t.parent) != null) s = t.name + "/" + s; return s; }
var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);

return new { success = true, totalLights = lights.Length, withCookie = lights.Where(l => l.cookie != null).Select(l => new { path = At(l.transform), cookie = l.cookie.name }).ToArray() };
```
