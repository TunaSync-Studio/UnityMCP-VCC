// camera.capture (scene/game/camera render to PNG) and editor.wake
// (Win32 foreground/restore of the editor main window).
// Captures require a GPU: under -nographics rendering throws, which is caught
// and surfaced as a clear HANDLER_EXCEPTION (real use is a GUI editor).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Process = System.Diagnostics.Process;

namespace TunaSync.UnityMCP.Editor
{
    internal static class CaptureHandlers
    {
        public static void RegisterAll()
        {
            Dispatcher.RegisterMethod("camera.capture", false, CameraCapture);
            Dispatcher.RegisterMethod("editor.wake", false, EditorWake);
        }

        // ---- camera.capture -------------------------------------------------

        internal static async Task<object> CameraCapture(JObject p, RequestContext ctx)
        {
            string view = ReadString(p, "view") ?? "scene";
            if (view != "scene" && view != "game" && view != "camera")
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams,
                    "camera.capture: 'view' must be scene|game|camera");
            }
            string target = ReadString(p, "target");
            string focusTarget = ReadString(p, "focusTarget");
            if (view != "scene" && !string.IsNullOrEmpty(focusTarget))
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams,
                    "camera.capture: focus_target works only with view=scene; view=" + view +
                    " shows what that camera sees");
            }
            if (view != "camera" && !string.IsNullOrEmpty(target))
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams,
                    "camera.capture: target names a camera and works only with view=camera; " +
                    "to look at an object use view=scene and focus_target");
            }
            Vector3? position = ReadPoint(p, "position");
            Vector3? lookAt = ReadPoint(p, "lookAt");
            float? fov = ReadFloat(p, "fov");
            string wrong =
                position == null ? (lookAt != null || fov != null ? "look_at and fov work only with position" : null) :
                view != "scene" ? "position takes the picture from a point of its own: leave out view and target" :
                (lookAt == null) == string.IsNullOrEmpty(focusTarget)
                    ? "with position, say where to look: either look_at or focus_target" :
                fov < 1 || fov > 179 ? "fov: 1 to 179 degrees" : null;
            if (wrong != null) throw new McpHandlerException(ErrorCodes.InvalidParams, "camera.capture: " + wrong);
            int width = Clamp(ReadInt(p, "width", 1280), 16, 4096);
            int height = Clamp(ReadInt(p, "height", 720), 16, 4096);
            string outputPath = ResolveOutputPath(ReadString(p, "outputPath"));
            bool overwrite = p?["overwrite"]?.Type == JTokenType.Boolean && (bool)p["overwrite"];
            JToken preview = p != null ? p["preview"] : null;

            CheckExistingPng(outputPath, overwrite, McpEditorInfo.ProjectPath);
            string ndmfPreview = await NdmfPreview.BringUpToDate(ctx.Token);
            Texture2D picture = null;
            try
            {
                picture = position == null
                    ? Render(view, target, focusTarget, width, height, ref ndmfPreview)
                    : RenderFrom(position.Value, lookAt ?? DrawnBounds(Focus(focusTarget)).center,
                        fov ?? 60f, width, height);
                byte[] png = picture.EncodeToPNG();
                ctx.Token.ThrowIfCancellationRequested();
                SavePng(outputPath, png, overwrite, McpEditorInfo.ProjectPath);
                return new
                {
                    path = outputPath,
                    width,
                    height,
                    bytes = png.Length,
                    ndmfPreview,
                    preview = preview != null && preview.Type == JTokenType.Boolean && (bool)preview
                        ? Preview(picture) : null,
                };
            }
            catch (McpHandlerException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new McpHandlerException(ErrorCodes.HandlerException,
                    "camera capture failed (is the editor running with -nographics / headless?): " +
                    ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                if (picture != null) UnityEngine.Object.DestroyImmediate(picture);
            }
        }

        /// <summary>
        /// The picture as a JPEG inside the answer: not every client can open the file.
        /// It is scaled down until all of them take it. Some refuse an answer above
        /// 1 MB, and some count these characters as tokens, of which they allow 25,000.
        /// </summary>
        internal static object Preview(Texture2D picture)
        {
            const int maxChars = 90000;
            for (int side = 1024, quality = 80; ; )
            {
                float scale = Mathf.Min(1f, side / (float)Mathf.Max(picture.width, picture.height));
                int width = Mathf.Max(1, Mathf.RoundToInt(picture.width * scale));
                int height = Mathf.Max(1, Mathf.RoundToInt(picture.height * scale));
                Texture2D small = Shrink(picture, width, height);
                string jpeg;
                try { jpeg = Convert.ToBase64String(small.EncodeToJPG(quality)); }
                finally { UnityEngine.Object.DestroyImmediate(small); }
                if (jpeg.Length <= maxChars || side < 200)
                {
                    return new { data = jpeg, mimeType = "image/jpeg", width, height };
                }
                if (quality > 60) quality = 60;
                else side = side * 7 / 8;
            }
        }

        /// <summary>Halved as often as it takes: one big step would leave out most of the pixels.</summary>
        private static Texture2D Shrink(Texture2D picture, int width, int height)
        {
            RenderTexture before = RenderTexture.active;
            RenderTexture from = null;
            try
            {
                for (int w = picture.width, h = picture.height; ; )
                {
                    w = Mathf.Max(width, (w + 1) / 2);
                    h = Mathf.Max(height, (h + 1) / 2);
                    RenderTexture to = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                    Graphics.Blit(from != null ? (Texture)from : picture, to);
                    if (from != null) RenderTexture.ReleaseTemporary(from);
                    from = to;
                    if (w == width && h == height) return ReadBack(to);
                }
            }
            finally
            {
                RenderTexture.active = before;
                if (from != null) RenderTexture.ReleaseTemporary(from);
            }
        }

        private static Texture2D Render(
            string view, string target, string focusTarget, int width, int height, ref string ndmfPreview)
        {
            GameObject focusGo = string.IsNullOrEmpty(focusTarget) ? null : Focus(focusTarget);

            if (view == "scene")
            {
                SceneView sv = SceneView.lastActiveSceneView;
                if (sv != null)
                {
                    if (focusGo != null)
                    {
                        sv.Frame(DrawnBounds(focusGo), true);
                    }
                    if (sv.camera != null)
                    {
                        if (focusGo != null) MoveCameraToView(sv);
                        return RenderCamera(sv.camera, width, height);
                    }
                }
                // No scene view (batchmode/no layout): render a temp camera framing
                // the focus target or the whole scene bounds.
                return RenderTempCamera(focusGo, width, height);
            }

            if (view == "game")
            {
                Camera cam = Camera.main;
                if (cam == null)
                {
                    Camera[] all = Camera.allCameras;
                    if (all != null && all.Length > 0) cam = all[0];
                }
                if (cam == null)
                {
                    throw new McpHandlerException(ErrorCodes.HandlerException,
                        "camera.capture: no active camera in the scene (view=game)");
                }
                ndmfPreview = SeenBy(cam, ndmfPreview);
                return RenderCamera(cam, width, height);
            }

            // view == "camera"
            if (string.IsNullOrEmpty(target))
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams,
                    "camera.capture: 'target' is required when view=camera");
            }
            GameObject targetGo = FirstObject(target);
            Camera targetCam = targetGo != null ? targetGo.GetComponent<Camera>() : null;
            if (targetCam == null)
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams,
                    "camera.capture: no Camera at '" + target + "'");
            }
            ndmfPreview = SeenBy(targetCam, ndmfPreview);
            return RenderCamera(targetCam, width, height);
        }

        /// <summary>NDMF draws its preview for a camera that hangs below another object only on the screen.</summary>
        private static string SeenBy(Camera cam, string ndmfPreview) =>
            ndmfPreview == null || cam.transform.parent == null ? ndmfPreview :
            "everything is drawn as it is in the scene: NDMF leaves its preview out of pictures from a camera below " +
            "another object. With position and look_at, or view=scene, the picture shows it";

        private static GameObject Focus(string pathOrName)
        {
            GameObject found = FirstObject(pathOrName);
            if (found != null) return found;
            throw new McpHandlerException(ErrorCodes.InvalidParams,
                "camera.capture: no object '" + pathOrName + "' in the open scenes (focus_target)");
        }

        /// <summary>What is drawn of an object; two metres around its place when that is nothing.</summary>
        private static Bounds DrawnBounds(GameObject go) =>
            HandlerUtil.DrawnBounds(go) ?? new Bounds(go.transform.position, Vector3.one * 2f);

        /// <summary>
        /// By path, else by name, inactive ones last. A picture changes nothing, so
        /// the first of several will do.
        /// </summary>
        private static GameObject FirstObject(string pathOrName)
        {
            List<GameObject> found = HandlerUtil.FindSceneObjectsByPath(pathOrName);
            if (found.Count > 0) return found[0];
            GameObject active = HandlerUtil.FindActive(pathOrName);
            if (active != null) return active;
            foreach (GameObject root in HandlerUtil.GetAllSceneRoots())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == pathOrName) return t.gameObject;
                }
            }
            return null;
        }

        /// <summary>
        /// Frame changes the view at once, but its camera follows only when the
        /// window is drawn again - the picture would show the old place.
        /// </summary>
        private static void MoveCameraToView(SceneView sv)
        {
            Camera cam = sv.camera;
            float distance = sv.cameraDistance;
            cam.transform.rotation = sv.rotation;
            cam.transform.position = sv.pivot - sv.rotation * Vector3.forward * distance;
            cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, distance * 0.01f);
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, distance * 10f);
            if (cam.orthographic) cam.orthographicSize = sv.size;
        }

        private static Texture2D RenderTempCamera(GameObject focusGo, int width, int height)
        {
            Bounds bounds = focusGo != null ? DrawnBounds(focusGo) : ComputeSceneBounds();
            float radius = bounds.extents.magnitude;
            if (radius < 0.001f) radius = 1f;
            Vector3 direction = new Vector3(1f, 0.8f, -1f).normalized;
            return RenderFrom(bounds.center + direction * radius * 2.2f, bounds.center, 60f, width, height);
        }

        /// <summary>What a camera at this point sees. The Scene view and the scene's cameras stay as they are.</summary>
        private static Texture2D RenderFrom(Vector3 position, Vector3 aim, float fov, int width, int height)
        {
            float distance = Vector3.Distance(position, aim);
            if (distance < 0.001f)
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams,
                    "camera.capture: position is the very point to look at");
            }
            GameObject go = new GameObject("UnityMCP_CaptureCamera");
            go.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                Camera cam = go.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.fieldOfView = fov;
                cam.transform.position = position;
                cam.transform.LookAt(aim);
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = Mathf.Max(1000f, distance * 5f);
                return RenderCamera(cam, width, height);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static Texture2D RenderCamera(Camera cam, int width, int height)
        {
            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevTarget = cam.targetTexture;
            List<SkinnedMeshRenderer> fresh = PoseOnRender();
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                return ReadBack(rt);
            }
            finally
            {
                foreach (SkinnedMeshRenderer mesh in fresh) mesh.forceMatrixRecalculationPerRender = false;
                cam.targetTexture = prevTarget;
                cam.ResetAspect();
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        /// <summary>What a render texture shows, as a picture that can be written to a file. The caller destroys it.</summary>
        private static Texture2D ReadBack(RenderTexture from)
        {
            RenderTexture before = RenderTexture.active;
            Texture2D picture = new Texture2D(from.width, from.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = from;
                picture.ReadPixels(new Rect(0, 0, from.width, from.height), 0, 0);
                picture.Apply();
                return picture;
            }
            finally
            {
                RenderTexture.active = before;
            }
        }

        /// <summary>
        /// Unity poses skinned meshes once per frame, and an idle editor draws no
        /// frame after a script moved the bones: without this the picture shows
        /// the old pose. Returns the meshes to set back. With a preview (NDMF) it is
        /// the meshes of the hidden scene that are drawn.
        /// </summary>
        private static List<SkinnedMeshRenderer> PoseOnRender()
        {
            List<SkinnedMeshRenderer> changed = new List<SkinnedMeshRenderer>();
            foreach (GameObject root in HandlerUtil.GetAllSceneRoots(alsoHidden: true))
            {
                foreach (SkinnedMeshRenderer mesh in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (mesh.forceMatrixRecalculationPerRender) continue;
                    mesh.forceMatrixRecalculationPerRender = true;
                    changed.Add(mesh);
                }
            }
            return changed;
        }

        private static Bounds ComputeSceneBounds()
        {
            Bounds bounds = new Bounds(Vector3.zero, Vector3.one * 10f);
            bool first = true;
            var roots = HandlerUtil.GetAllSceneRoots();
            for (int r = 0; r < roots.Count; r++)
            {
                Renderer[] renderers = roots[r].GetComponentsInChildren<Renderer>(false);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (first)
                    {
                        bounds = renderers[i].bounds;
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(renderers[i].bounds);
                    }
                }
            }
            return bounds;
        }

        internal static string ResolveOutputPath(string requested)
        {
            if (!string.IsNullOrEmpty(requested))
            {
                string full = Path.GetFullPath(Path.IsPathRooted(requested)
                    ? requested
                    : Path.Combine(McpEditorInfo.ProjectPath, requested));
                if (!full.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    throw new McpHandlerException(ErrorCodes.InvalidParams, "Choose a .png file for output_path.");
                return full;
            }
            string project = Sanitize(McpEditorInfo.ProjectName);
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "UnityMCP", "captures", project);
            string file = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".png";
            return Path.Combine(dir, file);
        }

        private static bool CheckExistingPng(string file, bool overwrite, string projectPath)
        {
            if (!File.Exists(file)) return false;
            using (var stream = File.OpenRead(file))
            {
                foreach (byte b in new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })
                    if (stream.ReadByte() != b)
                        throw new McpHandlerException(ErrorCodes.InvalidParams, "This is not a PNG. Choose another file name.");
            }
            bool Inside(string folder) => file.StartsWith(
                Path.GetFullPath(Path.Combine(projectPath, folder)) + Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase);
            if (!overwrite && (Inside("Assets") || Inside("Packages")))
                throw new McpHandlerException(ErrorCodes.InvalidParams,
                    "Project PNG already exists. Choose another file name or pass overwrite:true.");
            return true;
        }

        internal static void SavePng(string file, byte[] png, bool overwrite, string projectPath)
        {
            McpEditorInfo.ThrowIfDisabled();
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            // A different file may have appeared while the preview was drawn.
            if (CheckExistingPng(file, overwrite, projectPath))
            {
                // Replace the directory entry only after a complete write. Never truncate a link target.
                string tmp = Path.Combine(Path.GetDirectoryName(file), Guid.NewGuid().ToString("N") + ".tmp");
                try
                {
                    File.WriteAllBytes(tmp, png);
                    File.Replace(tmp, file, null, true);
                }
                finally { File.Delete(tmp); }
                return;
            }
            FileStream stream;
            try { stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write); }
            catch (IOException) when (File.Exists(file))
            {
                throw new McpHandlerException(ErrorCodes.InvalidParams,
                    "A file appeared here. Choose another file name or try again.");
            }
            try
            {
                using (stream) stream.Write(png, 0, png.Length);
            }
            catch
            {
                File.Delete(file); // half a picture (a full disk) would stand in the way of the next try
                throw;
            }
        }

        private static string Sanitize(string name)
        {
            if (string.IsNullOrEmpty(name)) return "project";
            char[] invalid = Path.GetInvalidFileNameChars();
            char[] chars = name.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                for (int j = 0; j < invalid.Length; j++)
                {
                    if (chars[i] == invalid[j])
                    {
                        chars[i] = '_';
                        break;
                    }
                }
            }
            return new string(chars);
        }

        // ---- editor.wake ----------------------------------------------------

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        private const int SW_RESTORE = 9;

        private static Task<object> EditorWake(JObject p, RequestContext ctx)
        {
            try
            {
                IntPtr handle;
                using (Process proc = Process.GetCurrentProcess())
                {
                    handle = proc.MainWindowHandle;
                }
                if (handle == IntPtr.Zero)
                {
                    return Task.FromResult<object>(new { woke = false, reason = "no window" });
                }
                ShowWindow(handle, SW_RESTORE);
                bool foreground = SetForegroundWindow(handle);
                return Task.FromResult<object>(new { woke = true, foreground });
            }
            catch (DllNotFoundException)
            {
                return Task.FromResult<object>(new { woke = false, reason = "user32 unavailable (non-Windows editor)" });
            }
            catch (Exception ex)
            {
                return Task.FromResult<object>(new { woke = false, reason = ex.Message });
            }
        }

        // ---- param helpers --------------------------------------------------

        private static string ReadString(JObject p, string name)
        {
            JToken t = p != null ? p[name] : null;
            return t != null && t.Type != JTokenType.Null ? t.Value<string>() : null;
        }

        private static int ReadInt(JObject p, string name, int fallback)
        {
            JToken t = p != null ? p[name] : null;
            if (t == null || t.Type == JTokenType.Null) return fallback;
            try { return t.Value<int>(); }
            catch { return fallback; }
        }

        private static bool IsNumber(JToken t) => t.Type == JTokenType.Integer || t.Type == JTokenType.Float;

        private static float? ReadFloat(JObject p, string name)
        {
            JToken t = p != null ? p[name] : null;
            if (t == null || t.Type == JTokenType.Null) return null;
            if (IsNumber(t)) return t.Value<float>();
            throw new McpHandlerException(ErrorCodes.InvalidParams, "camera.capture: '" + name + "' must be a number");
        }

        private static Vector3? ReadPoint(JObject p, string name)
        {
            JToken t = p != null ? p[name] : null;
            if (t == null || t.Type == JTokenType.Null) return null;
            JArray a = t as JArray;
            if (a != null && a.Count == 3 && a.All(IsNumber))
            {
                return new Vector3(a[0].Value<float>(), a[1].Value<float>(), a[2].Value<float>());
            }
            throw new McpHandlerException(ErrorCodes.InvalidParams,
                "camera.capture: '" + name + "' must be a point in the scene, [x, y, z]");
        }

        private static int Clamp(int value, int min, int max)
            => value < min ? min : (value > max ? max : value);
    }
}
