---
name: input_simulate_press
old_tool: input_simulate_press
request_type: inputSimulatePress
description: "Hold keys down for a moment in play mode, for whatever reads Unity's Input System package. In VRChat worlds the player of ClientSim walks and jumps, once its notice at the first start has been accepted, and the answer says how far. Scripts and Udon that use Input.GetKey do not notice it. Pass allow_play_mode: true."
category: input-system
tags: [unity, input, simulate, key, playmode, clientsim, walk, jump]
params:
  - {name: keys, type: string, required: true, desc: "Names from UnityEngine.InputSystem.Key, like Space, W or LeftShift+W"}
  - {name: seconds, type: number, required: false, desc: "How long, 0.05 to 30; default 0.2"}
  - {name: wait, type: boolean, required: false, desc: "false = answer at once, while the keys are down, e.g. for a picture; default true"}
kind: recipe
sync: sync
requires: []
qa: clean
---
```csharp
Type T(string full) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(full)).FirstOrDefault(t => t != null);
var system = T("UnityEngine.InputSystem.InputSystem"); var keyboard = T("UnityEngine.InputSystem.Keyboard"); var key = T("UnityEngine.InputSystem.Key"); var state = T("UnityEngine.InputSystem.LowLevel.KeyboardState");
if (system == null || keyboard == null || key == null || state == null) return new { success = false, error = "the Input System is not in this project (package com.unity.inputsystem)" };
var names = (args["keys"] is JArray many ? many.Select(k => (string)k ?? "") : ((string)args["keys"] ?? "").Split('+')).Select(k => k.Trim()).ToArray(); var known = Enum.GetNames(key); var found = names.Select(n => known.FirstOrDefault(k => string.Equals(k, n, StringComparison.OrdinalIgnoreCase) && k != "None")).ToArray();
if (found.Any(k => k == null)) return new { success = false, error = "keys: names like Space, W, LeftShift+W, Digit1, F5; not known: " + string.Join(", ", names.Where((n, i) => found[i] == null).Select(n => "'" + n + "'")) };
double seconds = (double?)args["seconds"] ?? 0.2; if (seconds < 0.05 || seconds > 30) return new { success = false, error = "seconds: 0.05 to 30" };
if (!EditorApplication.isPlaying || EditorApplication.isPaused) return new { success = false, error = "this works only while play mode runs" };
const BindingFlags fixedMember = BindingFlags.Public | BindingFlags.Static; var settings = system.GetProperty("settings", fixedMember).GetValue(null);
var added = new List<object>(); object Device(Type kind) { var one = kind.GetProperty("current", fixedMember).GetValue(null); if (one == null) added.Add(one = system.GetMethods(fixedMember).First(m => m.Name == "AddDevice" && m.IsGenericMethodDefinition && m.GetParameters().Length == 1).MakeGenericMethod(kind).Invoke(null, new object[] { null })); return one; }
var device = Device(keyboard);
// Without the focus of the Game view the package keeps keys away from the game. It puts its settings back by itself when play mode ends.
var before = new[] { "backgroundBehavior", "editorInputBehaviorInPlayMode" }.Select(n => settings.GetType().GetProperty(n)).Where(p => p != null).Select(p => (p, value: p.GetValue(settings))).ToArray();
foreach (var (p, _) in before) p.SetValue(settings, Enum.Parse(p.PropertyType, p.Name == "backgroundBehavior" ? "IgnoreFocus" : "AllDeviceInputAlwaysGoesToGameView"));
if (!(bool)device.GetType().GetProperty("enabled").GetValue(device)) system.GetMethod("EnableDevice", fixedMember).Invoke(null, new[] { device });
var queue = system.GetMethod("QueueStateEvent", fixedMember).MakeGenericMethod(state); var make = state.GetConstructor(new[] { key.MakeArrayType() });
void Send(string[] down) { var keys = Array.CreateInstance(key, down.Length); for (int i = 0; i < down.Length; i++) keys.SetValue(Enum.Parse(key, down[i]), i); queue.Invoke(null, new[] { device, make.Invoke(new object[] { keys }), -1.0 }); }
// On a PC without keyboard and mouse a PlayerInput has none yet: it takes them as a pair.
var input = T("UnityEngine.InputSystem.PlayerInput"); var players = input == null ? new object[0] : ((IEnumerable)input.GetProperty("all", fixedMember).GetValue(null)).Cast<object>().ToArray();
foreach (var p in players.Where(p => !((IEnumerable)input.GetProperty("devices").GetValue(p)).Cast<object>().Contains(device)))
{
    var pair = Array.CreateInstance(T("UnityEngine.InputSystem.InputDevice"), 2); pair.SetValue(device, 0); pair.SetValue(Device(T("UnityEngine.InputSystem.Mouse")), 1);
    try { input.GetMethod("SwitchCurrentControlScheme", new[] { pair.GetType() })?.Invoke(p, new object[] { pair }); } catch (TargetInvocationException) { } // it is switched off, or has no scheme for them
}
var api = T("VRC.SDKBase.Networking")?.GetProperty("LocalPlayer", fixedMember); Vector3? Player() { var me = api?.GetValue(null); return me == null ? (Vector3?)null : (Vector3)me.GetType().GetMethod("GetPosition", Type.EmptyTypes).Invoke(me, null); }
var from = Player(); float top = from?.y ?? 0; bool ended = false; Send(found); double until = EditorApplication.timeSinceStartup + seconds; int pressed = Time.frameCount, released = -1;
void Tick()
{
    if (EditorApplication.isPlaying && Player() is Vector3 now) top = Mathf.Max(top, now.y);
    if (EditorApplication.isPlaying && (EditorApplication.timeSinceStartup < until || Time.frameCount < pressed + 3)) return; // a press that is over within one slow frame never reaches the game
    if (EditorApplication.isPlaying && released < 0) { Send(new string[0]); released = Time.frameCount; return; }
    if (EditorApplication.isPlaying && Time.frameCount < released + 3) return; // the game has to see the release first
    EditorApplication.update -= Tick; foreach (var (p, value) in before) p.SetValue(settings, value); foreach (var d in added) system.GetMethod("RemoveDevice", fixedMember).Invoke(null, new[] { d }); ended = true;
}
EditorApplication.update += Tick;
// ClientSim keeps its player still while its menu is open.
var sim = T("VRC.SDK3.ClientSim.ClientSimMenu"); var menu = sim == null ? null : Resources.FindObjectsOfTypeAll(sim).OfType<MonoBehaviour>().FirstOrDefault(m => m.gameObject.scene.IsValid());
bool open = menu != null && sim.GetField("_menuIsActive", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(menu) is true; string page = open ? sim.GetMethod("GetDisplayedPage")?.Invoke(menu, null)?.ToString() : null;
string clientSim = page == null ? null : page == "PAUSE_MENU" ? "its menu is open: W or D closes it, no other key does anything until then (Escape only opens it)" : page == "WARNING_PAGE" ? "it shows its notice: no key does anything until the button Accept is pressed in the Game view (in code: WarningAccepted() of that ClientSimMenu)" : "it shows " + page + ": no key does anything until that is gone";
if (!((bool?)args["wait"] ?? true)) return new { success = true, keys = found, seconds, clientSim, note = "the keys are down now and go up by themselves after " + seconds + " s" };
while (!ended) await Task.Delay(50);
double[] Say(Vector3 v) => new[] { Math.Round(v.x, 2), Math.Round(v.y, 2), Math.Round(v.z, 2) }; var to = Player(); var way = from != null && to != null ? to.Value - from.Value : Vector3.zero; double walked = Math.Round(new Vector2(way.x, way.z).magnitude, 2), jumped = from == null ? 0 : Math.Round(top - from.Value.y, 2);
bool still = from != null && walked < 0.02 && jumped < 0.02 && found.Any(k => k == "W" || k == "A" || k == "S" || k == "D" || k == "Space");
return new { success = !still, error = still ? "the player of ClientSim did not move: " + (clientSim ?? "something is in the way, it sits in a station, or the world holds it. On a busy PC a press can also get lost: press once more before you rely on this") : null, keys = found, seconds, player = from == null || to == null ? null : new { from = Say(from.Value), to = Say(to.Value), walkedMeters = walked, jumpedMeters = jumped } };
```
