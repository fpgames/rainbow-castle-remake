using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// Lightweight loopback-only HTTP server embedded in Standalone Playtest Player (.exe).
    /// Activated ONLY when launched with `--playtest-port &lt;port&gt;`; zero runtime cost in normal play.
    ///
    /// Supported CLI args:
    ///   --playtest-port &lt;int&gt;        Bind http://127.0.0.1:&lt;port&gt;/
    ///   --playtest-save-dir &lt;path&gt;   Isolate save slots from the user's real persistentDataPath
    ///   --playtest-timescale &lt;float&gt; Optional Time.timeScale multiplier (0.5..4.0, default 1.0)
    /// </summary>
    public sealed class HD2DPlaytestHttpServer : MonoBehaviour
    {
        private sealed class PendingRequest
        {
            public string Method;
            public string Path;
            public string Query;
            public string Body;
            public int StatusCode = 200;
            public string ResponseJson = "{}";
            public readonly ManualResetEventSlim Done = new ManualResetEventSlim(false);
        }

        private HttpListener _listener;
        private Thread _listenerThread;
        private volatile bool _running;
        private int _port;
        private readonly ConcurrentQueue<PendingRequest> _queue = new ConcurrentQueue<PendingRequest>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoBootstrapFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            string saveDir = GetArgValue(args, "--playtest-save-dir");
            if (!string.IsNullOrWhiteSpace(saveDir))
            {
                try
                {
                    Directory.CreateDirectory(saveDir);
                    HD2DVerticalSliceBootstrap.SaveRootDirOverride = saveDir;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[HD2DPlaytestHttpServer] Failed to create --playtest-save-dir '{saveDir}': {ex.Message}");
                }
            }

            string portRaw = GetArgValue(args, "--playtest-port");
            if (string.IsNullOrWhiteSpace(portRaw) || !int.TryParse(portRaw, out int port) || port <= 0 || port > 65535)
                return;

            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;

            string scaleRaw = GetArgValue(args, "--playtest-timescale");
            if (!string.IsNullOrWhiteSpace(scaleRaw) &&
                float.TryParse(scaleRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out float ts))
            {
                Time.timeScale = Mathf.Clamp(ts, 0.5f, 4.0f);
            }

            var go = new GameObject("[HD2DPlaytestHttpServer]");
            DontDestroyOnLoad(go);
            var srv = go.AddComponent<HD2DPlaytestHttpServer>();
            srv.StartServer(port);
        }

        private static string GetArgValue(string[] args, string flag)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    return args[i + 1];
                string prefix = flag + "=";
                if (args[i] != null && args[i].StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return args[i].Substring(prefix.Length);
            }
            return null;
        }

        private void StartServer(int port)
        {
            _port = port;
            try
            {
                _listener = new HttpListener();
                _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
                _listener.Start();
                _running = true;
                _listenerThread = new Thread(ListenLoop)
                {
                    IsBackground = true,
                    Name = "HD2DPlaytestHttpServer"
                };
                _listenerThread.Start();
                Debug.Log($"[HD2DPlaytestHttpServer] Listening on http://127.0.0.1:{port}/ (saveDir={HD2DVerticalSliceBootstrap.SaveRootDirOverride ?? "default"})");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[HD2DPlaytestHttpServer] Failed to start on port {port}: {ex}");
            }
        }

        private void ListenLoop()
        {
            while (_running && _listener != null && _listener.IsListening)
            {
                HttpListenerContext ctx;
                try
                {
                    ctx = _listener.GetContext();
                }
                catch
                {
                    break;
                }

                ThreadPool.QueueUserWorkItem(_ => HandleContext(ctx));
            }
        }

        private void HandleContext(HttpListenerContext ctx)
        {
            try
            {
                string body = "";
                if (ctx.Request.HasEntityBody)
                {
                    using (var reader = new StreamReader(ctx.Request.InputStream, ctx.Request.ContentEncoding ?? Encoding.UTF8))
                        body = reader.ReadToEnd();
                }

                var req = new PendingRequest
                {
                    Method = ctx.Request.HttpMethod ?? "GET",
                    Path = (ctx.Request.Url?.AbsolutePath ?? "/").TrimEnd('/').ToLowerInvariant(),
                    Query = ctx.Request.Url?.Query ?? "",
                    Body = body,
                };
                if (string.IsNullOrEmpty(req.Path)) req.Path = "/";

                _queue.Enqueue(req);
                bool completed = req.Done.Wait(TimeSpan.FromSeconds(25));
                if (!completed)
                {
                    req.StatusCode = 504;
                    req.ResponseJson = "{\"ok\":false,\"error\":\"Main thread dispatch timeout\"}";
                }

                byte[] bytes = Encoding.UTF8.GetBytes(req.ResponseJson ?? "{}");
                ctx.Response.StatusCode = req.StatusCode;
                ctx.Response.ContentType = "application/json; charset=utf-8";
                ctx.Response.ContentLength64 = bytes.Length;
                ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                ctx.Response.OutputStream.Close();
            }
            catch
            {
                try { ctx.Response.Abort(); } catch { }
            }
        }

        private void Update()
        {
            int processed = 0;
            while (processed < 16 && _queue.TryDequeue(out var req))
            {
                processed++;
                DispatchOnMainThread(req);
            }
        }

        private void DispatchOnMainThread(PendingRequest req)
        {
            try
            {
                switch (req.Path)
                {
                    case "/health":
                    {
                        var payload = HD2DPlaytestService.GetHealth(_port);
                        payload["pid"] = Process.GetCurrentProcess().Id;
                        req.ResponseJson = JsonConvert.SerializeObject(payload);
                        req.Done.Set();
                        return;
                    }
                    case "/observe":
                    {
                        bool includeTargets = !req.Query.Contains("includeTargets=0") &&
                                              !req.Query.Contains("includeTargets=false");
                        var payload = HD2DPlaytestService.Observe(includeTargets);
                        req.ResponseJson = JsonConvert.SerializeObject(payload);
                        req.Done.Set();
                        return;
                    }
                    case "/act":
                    {
                        var j = ParseJsonBody(req.Body);
                        string action = j.Value<string>("action") ?? "";
                        int id = j.Value<int?>("id") ?? -1;
                        int x = j.Value<int?>("x") ?? -1;
                        int y = j.Value<int?>("y") ?? -1;
                        int index = j.Value<int?>("index") ?? -1;
                        int slot = j.Value<int?>("slot") ?? 1;
                        int target = j.Value<int?>("target") ?? -1;
                        bool sprint = j.Value<bool?>("sprint") ?? true;
                        var (success, payload) = HD2DPlaytestService.Act(action, id, x, y, index, slot, target, sprint);
                        req.StatusCode = success ? 200 : 400;
                        req.ResponseJson = JsonConvert.SerializeObject(payload);
                        req.Done.Set();
                        return;
                    }
                    case "/reset":
                    {
                        var j = ParseJsonBody(req.Body);
                        string startMode = j.Value<string>("startMode") ?? "title";
                        var (success, payload) = HD2DPlaytestService.Reset(startMode);
                        req.StatusCode = success ? 200 : 400;
                        req.ResponseJson = JsonConvert.SerializeObject(payload);
                        req.Done.Set();
                        return;
                    }
                    case "/capture":
                    {
                        var j = ParseJsonBody(req.Body);
                        string outputPath = j.Value<string>("outputPath") ?? "";
                        if (string.IsNullOrWhiteSpace(outputPath))
                        {
                            req.StatusCode = 400;
                            req.ResponseJson = "{\"ok\":false,\"error\":\"outputPath is required\"}";
                            req.Done.Set();
                            return;
                        }
                        StartCoroutine(CaptureFrameRoutine(req, outputPath));
                        return;
                    }
                    case "/timescale":
                    {
                        var j = ParseJsonBody(req.Body);
                        float scale = Mathf.Clamp(j.Value<float?>("scale") ?? 1f, 0.5f, 4.0f);
                        Time.timeScale = scale;
                        req.ResponseJson = JsonConvert.SerializeObject(new Dictionary<string, object>
                        {
                            ["ok"] = true,
                            ["timeScale"] = Time.timeScale,
                        });
                        req.Done.Set();
                        return;
                    }
                    case "/quit":
                    {
                        req.ResponseJson = "{\"ok\":true,\"quitting\":true}";
                        req.Done.Set();
                        StartCoroutine(QuitDelayedRoutine());
                        return;
                    }
                    default:
                    {
                        req.StatusCode = 404;
                        req.ResponseJson = JsonConvert.SerializeObject(new Dictionary<string, object>
                        {
                            ["ok"] = false,
                            ["error"] = $"Unknown endpoint: {req.Path}"
                        });
                        req.Done.Set();
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                req.StatusCode = 500;
                req.ResponseJson = JsonConvert.SerializeObject(new Dictionary<string, object>
                {
                    ["ok"] = false,
                    ["error"] = ex.Message,
                });
                req.Done.Set();
            }
        }

        private static JObject ParseJsonBody(string body)
        {
            if (string.IsNullOrWhiteSpace(body)) return new JObject();
            return JObject.Parse(body);
        }

        private IEnumerator CaptureFrameRoutine(PendingRequest req, string outputPath)
        {
            var sw = Stopwatch.StartNew();
            yield return new WaitForEndOfFrame();

            Texture2D tex = null;
            try
            {
                string fullPath = Path.GetFullPath(outputPath);
                string dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex == null)
                {
                    req.StatusCode = 500;
                    req.ResponseJson = "{\"ok\":false,\"error\":\"ScreenCapture returned null texture\"}";
                }
                else
                {
                    byte[] png = tex.EncodeToPNG();
                    File.WriteAllBytes(fullPath, png);
                    req.ResponseJson = JsonConvert.SerializeObject(new Dictionary<string, object>
                    {
                        ["ok"] = true,
                        ["path"] = fullPath,
                        ["width"] = tex.width,
                        ["height"] = tex.height,
                        ["bytes"] = png.Length,
                        ["elapsedMs"] = sw.ElapsedMilliseconds,
                    });
                }
            }
            catch (Exception ex)
            {
                req.StatusCode = 500;
                req.ResponseJson = JsonConvert.SerializeObject(new Dictionary<string, object>
                {
                    ["ok"] = false,
                    ["error"] = ex.Message,
                });
            }
            finally
            {
                if (tex != null) Destroy(tex);
                req.Done.Set();
            }
        }

        private IEnumerator QuitDelayedRoutine()
        {
            yield return new WaitForSecondsRealtime(0.12f);
            StopServer();
            Application.Quit(0);
        }

        private void StopServer()
        {
            _running = false;
            try { _listener?.Stop(); } catch { }
            try { _listener?.Close(); } catch { }
            _listener = null;
        }

        private void OnDestroy()
        {
            StopServer();
        }
    }
}
