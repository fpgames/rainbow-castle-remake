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
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using RainbowEngine.Unity.Audio;
using Unity.Collections;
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

        // Deterministic lossless-pipe video recorder state (/record_start, /record_status, /record_stop)
        private volatile bool _recActive;
        private volatile bool _recStopping;
        private int _recFps = 60;
        private int _recSuperSize = 2;
        private int _recCrf = 16;
        private string _recCodec = "h264_nvenc";
        private string _recOutputPath = "";
        private int _recWidth;
        private int _recHeight;
        private string _recTexFormat = "";
        private int _recFramesCaptured;
        private int _recFramesWritten;
        private string _recLastError = "";
        private Stopwatch _recStopwatch;
        private Coroutine _recCoroutine;
        private Process _recFfmpeg;
        private StringBuilder _recStderr;
        private BlockingCollection<byte[]> _recWriteQueue;
        private ConcurrentBag<byte[]> _recFramePool;
        private Thread _recWriterThread;
        private RenderTexture _recFallbackRt;
        private Texture2D _recFallbackTex;
        private readonly object _recAudioLock = new object();
        private List<Dictionary<string, object>> _recAudioCues = new List<Dictionary<string, object>>();

        private void HandleRecordedAudioAction(string kind, string actionName)
        {
            if (!_recActive || string.IsNullOrEmpty(actionName)) return;
            int captured = Volatile.Read(ref _recFramesCaptured);
            double tSec = _recFps > 0 ? Math.Round((double)captured / _recFps, 3) : 0.0;
            lock (_recAudioLock)
            {
                _recAudioCues.Add(new Dictionary<string, object>
                {
                    ["timeSec"] = tSec,
                    ["kind"] = kind,
                    ["action"] = actionName,
                });
            }
        }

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
                int waitSec = req.Path == "/record_stop" ? 65 : 25;
                bool completed = req.Done.Wait(TimeSpan.FromSeconds(waitSec));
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
                        if (_recActive || _recFramesCaptured > 0)
                        {
                            payload["recording"] = BuildRecordStatusPayload();
                        }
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
                        int superSize = Mathf.Clamp(j.Value<int?>("superSize") ?? 1, 1, 4);
                        StartCoroutine(CaptureFrameRoutine(req, outputPath, superSize));
                        return;
                    }
                    case "/record_start":
                    {
                        var j = ParseJsonBody(req.Body);
                        string outputPath = j.Value<string>("outputPath") ?? "";
                        int fps = Mathf.Clamp(j.Value<int?>("fps") ?? 60, 15, 120);
                        int superSize = Mathf.Clamp(j.Value<int?>("superSize") ?? 2, 1, 4);
                        int crf = Mathf.Clamp(j.Value<int?>("crf") ?? 16, 10, 32);
                        string codec = (j.Value<string>("codec") ?? "h264_nvenc").Trim();
                        HandleRecordStart(req, outputPath, fps, superSize, crf, codec);
                        return;
                    }
                    case "/record_status":
                    {
                        req.ResponseJson = JsonConvert.SerializeObject(BuildRecordStatusPayload());
                        req.Done.Set();
                        return;
                    }
                    case "/record_stop":
                    {
                        StartCoroutine(StopRecordingRoutine(req));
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

        private IEnumerator CaptureFrameRoutine(PendingRequest req, string outputPath, int superSize = 1)
        {
            var sw = Stopwatch.StartNew();
            yield return new WaitForEndOfFrame();

            Texture2D tex = null;
            try
            {
                string fullPath = Path.GetFullPath(outputPath);
                string dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                tex = superSize > 1
                    ? ScreenCapture.CaptureScreenshotAsTexture(superSize)
                    : ScreenCapture.CaptureScreenshotAsTexture();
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
                        ["format"] = tex.format.ToString(),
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

        private Dictionary<string, object> BuildRecordStatusPayload()
        {
            int captured = Volatile.Read(ref _recFramesCaptured);
            int written = Volatile.Read(ref _recFramesWritten);
            double videoTimeSec = _recFps > 0 ? Math.Round((double)captured / _recFps, 3) : 0.0;
            return new Dictionary<string, object>
            {
                ["ok"] = string.IsNullOrEmpty(_recLastError),
                ["recording"] = _recActive,
                ["stopping"] = _recStopping,
                ["frames"] = captured,
                ["writtenFrames"] = written,
                ["fps"] = _recFps,
                ["videoTimeSec"] = videoTimeSec,
                ["width"] = _recWidth,
                ["height"] = _recHeight,
                ["superSize"] = _recSuperSize,
                ["textureFormat"] = _recTexFormat,
                ["codec"] = _recCodec,
                ["outputPath"] = _recOutputPath,
                ["elapsedSec"] = _recStopwatch != null ? Math.Round(_recStopwatch.Elapsed.TotalSeconds, 2) : 0.0,
                ["error"] = _recLastError ?? "",
            };
        }

        private void HandleRecordStart(PendingRequest req, string outputPath, int fps, int superSize, int crf, string codec)
        {
            if (_recActive || _recStopping)
            {
                req.StatusCode = 409;
                req.ResponseJson = "{\"ok\":false,\"error\":\"Recording is already active or stopping\"}";
                req.Done.Set();
                return;
            }
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                req.StatusCode = 400;
                req.ResponseJson = "{\"ok\":false,\"error\":\"outputPath is required\"}";
                req.Done.Set();
                return;
            }

            try
            {
                string fullOut = Path.GetFullPath(outputPath);
                string dir = Path.GetDirectoryName(fullOut);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                _recOutputPath = fullOut;
                _recFps = fps;
                _recSuperSize = superSize;
                _recCrf = crf;
                _recCodec = string.IsNullOrWhiteSpace(codec) ? "h264_nvenc" : codec;
                _recWidth = 0;
                _recHeight = 0;
                _recTexFormat = "";
                _recFramesCaptured = 0;
                _recFramesWritten = 0;
                _recLastError = "";
                _recStderr = new StringBuilder();
                _recFramePool = new ConcurrentBag<byte[]>();
                _recWriteQueue = new BlockingCollection<byte[]>(boundedCapacity: 4);
                _recStopwatch = Stopwatch.StartNew();

                // Lock deterministic simulation step so every captured frame advances Time.time by exact 1/fps
                lock (_recAudioLock)
                {
                    _recAudioCues = new List<Dictionary<string, object>>();
                    var audioMgr = HD2DAudioManager.Instance;
                    if (audioMgr != null && audioMgr.CurrentBgmTrackId >= 0)
                    {
                        _recAudioCues.Add(new Dictionary<string, object>
                        {
                            ["timeSec"] = 0.0,
                            ["kind"] = "bgm",
                            ["action"] = $"Play_BGM_{audioMgr.CurrentBgmTrackId}",
                        });
                    }
                }
                HD2DAudioManager.OnAudioActionPlayed -= HandleRecordedAudioAction;
                HD2DAudioManager.OnAudioActionPlayed += HandleRecordedAudioAction;

                Time.captureFramerate = _recFps;
                _recActive = true;
                _recCoroutine = StartCoroutine(RecordVideoRoutine());

                req.ResponseJson = JsonConvert.SerializeObject(BuildRecordStatusPayload());
                req.Done.Set();
            }
            catch (Exception ex)
            {
                _recActive = false;
                Time.captureFramerate = 0;
                req.StatusCode = 500;
                req.ResponseJson = JsonConvert.SerializeObject(new Dictionary<string, object>
                {
                    ["ok"] = false,
                    ["error"] = ex.Message,
                });
                req.Done.Set();
            }
        }

        private IEnumerator RecordVideoRoutine()
        {
            while (_recActive)
            {
                yield return new WaitForEndOfFrame();
                if (!_recActive) break;

                Texture2D tex = null;
                try
                {
                    tex = _recSuperSize > 1
                        ? ScreenCapture.CaptureScreenshotAsTexture(_recSuperSize)
                        : ScreenCapture.CaptureScreenshotAsTexture();
                    if (tex == null) continue;

                    Texture2D sourceTex = tex;
                    string pixFmt = MapUnityTextureFormatToFfmpeg(tex.format);
                    if (pixFmt == null)
                    {
                        // Safe sRGB RGBA32 fallback for HDR / non-standard swapchain formats
                        EnsureFallbackBuffers(tex.width, tex.height);
                        var prevRt = RenderTexture.active;
                        Graphics.Blit(tex, _recFallbackRt);
                        RenderTexture.active = _recFallbackRt;
                        _recFallbackTex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0, false);
                        RenderTexture.active = prevRt;
                        sourceTex = _recFallbackTex;
                        pixFmt = "rgba";
                    }

                    if (_recFfmpeg == null)
                    {
                        _recWidth = sourceTex.width;
                        _recHeight = sourceTex.height;
                        _recTexFormat = $"{tex.format}->{pixFmt}";
                        StartFfmpegPipe(_recWidth, _recHeight, pixFmt);
                    }

                    if (!string.IsNullOrEmpty(_recLastError))
                    {
                        _recActive = false;
                        break;
                    }

                    NativeArray<byte> raw = sourceTex.GetRawTextureData<byte>();
                    int len = raw.Length;
                    byte[] buf;
                    if (!_recFramePool.TryTake(out buf) || buf == null || buf.Length != len)
                    {
                        buf = new byte[len];
                    }
                    raw.CopyTo(buf);

                    try
                    {
                        _recWriteQueue.Add(buf);
                        Interlocked.Increment(ref _recFramesCaptured);
                    }
                    catch (InvalidOperationException)
                    {
                        break;
                    }
                }
                catch (Exception ex)
                {
                    _recLastError = $"Capture error: {ex.Message}";
                    Debug.LogError($"[HD2DPlaytestHttpServer] {_recLastError}");
                    _recActive = false;
                    break;
                }
                finally
                {
                    if (tex != null) Destroy(tex);
                }
            }

            _recCoroutine = null;
        }

        private static string MapUnityTextureFormatToFfmpeg(TextureFormat fmt)
        {
            switch (fmt)
            {
                case TextureFormat.RGB24: return "rgb24";
                case TextureFormat.RGBA32: return "rgba";
                case TextureFormat.BGRA32: return "bgra";
                default: return null;
            }
        }

        private void EnsureFallbackBuffers(int w, int h)
        {
            if (_recFallbackRt == null || _recFallbackRt.width != w || _recFallbackRt.height != h)
            {
                if (_recFallbackRt != null) _recFallbackRt.Release();
                _recFallbackRt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                _recFallbackRt.Create();
            }
            if (_recFallbackTex == null || _recFallbackTex.width != w || _recFallbackTex.height != h)
            {
                if (_recFallbackTex != null) Destroy(_recFallbackTex);
                _recFallbackTex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            }
        }

        private void StartFfmpegPipe(int width, int height, string pixFmt)
        {
            string encoderArgs;
            if (string.Equals(_recCodec, "h264_nvenc", StringComparison.OrdinalIgnoreCase))
            {
                encoderArgs =
                    $"-c:v h264_nvenc -preset p6 -tune hq -rc vbr -cq {_recCrf} -b:v 0 -maxrate 65M -bufsize 130M " +
                    "-profile:v high -level 5.2 -pix_fmt yuv420p";
            }
            else if (string.Equals(_recCodec, "hevc_nvenc", StringComparison.OrdinalIgnoreCase))
            {
                encoderArgs =
                    $"-c:v hevc_nvenc -preset p6 -tune hq -rc vbr -cq {_recCrf} -b:v 0 -maxrate 65M -bufsize 130M " +
                    "-tag:v hvc1 -pix_fmt yuv420p";
            }
            else
            {
                encoderArgs =
                    $"-c:v libx264 -preset medium -crf {_recCrf} -profile:v high -level 5.2 -pix_fmt yuv420p";
            }

            string ffArgs =
                $"-y -loglevel warning -f rawvideo -pix_fmt {pixFmt} -s {width}x{height} -r {_recFps} -i - " +
                "-vf vflip " +
                $"{encoderArgs} " +
                "-colorspace bt709 -color_primaries bt709 -color_trc bt709 -color_range tv " +
                $"-movflags +faststart \"{_recOutputPath}\"";

            var psi = new ProcessStartInfo
            {
                FileName = "ffmpeg",
                Arguments = ffArgs,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardError = true,
                RedirectStandardOutput = false,
                CreateNoWindow = true,
            };

            _recFfmpeg = new Process { StartInfo = psi };
            _recFfmpeg.ErrorDataReceived += (_, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    lock (_recStderr) { _recStderr.AppendLine(e.Data); }
                }
            };
            _recFfmpeg.Start();
            _recFfmpeg.BeginErrorReadLine();

            _recWriterThread = new Thread(FfmpegWriterLoop)
            {
                IsBackground = true,
                Name = "HD2D_FfmpegPipeWriter"
            };
            _recWriterThread.Start();
            Debug.Log($"[HD2DPlaytestHttpServer] Started 4K/60 ffmpeg pipe: {width}x{height}@{_recFps} ({pixFmt}, {_recCodec}) -> {_recOutputPath}");
        }

        private void FfmpegWriterLoop()
        {
            try
            {
                Stream stdin = _recFfmpeg.StandardInput.BaseStream;
                foreach (var buf in _recWriteQueue.GetConsumingEnumerable())
                {
                    if (buf == null) continue;
                    stdin.Write(buf, 0, buf.Length);
                    Interlocked.Increment(ref _recFramesWritten);
                    _recFramePool?.Add(buf);
                }
                stdin.Flush();
            }
            catch (Exception ex)
            {
                _recLastError = $"ffmpeg pipe write error: {ex.Message}";
                Debug.LogError($"[HD2DPlaytestHttpServer] {_recLastError}");
            }
        }

        private IEnumerator StopRecordingRoutine(PendingRequest req)
        {
            if (!_recActive && _recFfmpeg == null)
            {
                req.ResponseJson = JsonConvert.SerializeObject(BuildRecordStatusPayload());
                req.Done.Set();
                yield break;
            }

            _recStopping = true;
            _recActive = false;
            Time.captureFramerate = 0;

            // Give RecordVideoRoutine one frame to exit cleanly
            yield return null;

            int exitCode = 0;
            bool done = false;
            string stderrText = "";

            Task.Run(() =>
            {
                try
                {
                    try { _recWriteQueue?.CompleteAdding(); } catch { }
                    try { _recWriterThread?.Join(TimeSpan.FromSeconds(20)); } catch { }
                    try { _recFfmpeg?.StandardInput?.Close(); } catch { }

                    if (_recFfmpeg != null)
                    {
                        if (!_recFfmpeg.WaitForExit(45000))
                        {
                            try { _recFfmpeg.Kill(); } catch { }
                            _recLastError = "ffmpeg timed out finalizing MP4";
                            exitCode = -1;
                        }
                        else
                        {
                            exitCode = _recFfmpeg.ExitCode;
                            if (exitCode != 0 && string.IsNullOrEmpty(_recLastError))
                            {
                                _recLastError = $"ffmpeg exited with code {exitCode}";
                            }
                        }
                    }

                    if (_recStderr != null)
                    {
                        lock (_recStderr) { stderrText = _recStderr.ToString().Trim(); }
                    }
                }
                catch (Exception ex)
                {
                    _recLastError = $"Stop recording error: {ex.Message}";
                    exitCode = -1;
                }
                finally
                {
                    done = true;
                }
            });

            while (!done)
            {
                yield return null;
            }

            CleanupRecordingResources();
            _recStopping = false;

            long fileBytes = 0;
            try
            {
                if (!string.IsNullOrEmpty(_recOutputPath) && File.Exists(_recOutputPath))
                    fileBytes = new FileInfo(_recOutputPath).Length;
            }
            catch { }

            var payload = BuildRecordStatusPayload();
            payload["ok"] = exitCode == 0 && string.IsNullOrEmpty(_recLastError) && fileBytes > 0;
            payload["ffmpegExitCode"] = exitCode;
            payload["ffmpegStderr"] = stderrText;
            payload["fileBytes"] = fileBytes;
            lock (_recAudioLock)
            {
                payload["audioCues"] = new List<Dictionary<string, object>>(_recAudioCues);
            }

            req.StatusCode = (bool)payload["ok"] ? 200 : 500;
            req.ResponseJson = JsonConvert.SerializeObject(payload);
            req.Done.Set();
        }

        private void CleanupRecordingResources()
        {
            HD2DAudioManager.OnAudioActionPlayed -= HandleRecordedAudioAction;
            try { _recWriteQueue?.Dispose(); } catch { }
            _recWriteQueue = null;
            _recWriterThread = null;
            try { _recFfmpeg?.Dispose(); } catch { }
            _recFfmpeg = null;
            _recFramePool = null;
            if (_recFallbackRt != null)
            {
                _recFallbackRt.Release();
                Destroy(_recFallbackRt);
                _recFallbackRt = null;
            }
            if (_recFallbackTex != null)
            {
                Destroy(_recFallbackTex);
                _recFallbackTex = null;
            }
        }

        private void ForceAbortRecording()
        {
            _recActive = false;
            Time.captureFramerate = 0;
            try { _recWriteQueue?.CompleteAdding(); } catch { }
            try { _recFfmpeg?.StandardInput?.Close(); } catch { }
            try
            {
                if (_recFfmpeg != null && !_recFfmpeg.HasExited)
                    _recFfmpeg.Kill();
            }
            catch { }
            CleanupRecordingResources();
        }

        private IEnumerator QuitDelayedRoutine()
        {
            yield return new WaitForSecondsRealtime(0.12f);
            StopServer();
            Application.Quit(0);
        }

        private void StopServer()
        {
            ForceAbortRecording();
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
