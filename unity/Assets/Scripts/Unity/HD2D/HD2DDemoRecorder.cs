using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Effekseer;
using RainbowEngine.Unity.Battle;
using RainbowEngine.Unity.UI;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace RainbowEngine.Unity.HD2D
{
    /// <summary>
    /// In-engine PlayMode clip recorder for capturing authentic CTB turn-by-turn gameplay reels:
    /// automatically reacts when each hero's CTB turn opens (Akai Attack -> Enemy counter -> Lisa Flame Skill -> Enemy counter).
    /// </summary>
    public sealed class HD2DDemoRecorder : MonoBehaviour
    {
        public static void RecordBattleDemo(string absoluteOutDir, int targetFrames = 84, float fps = 14f)
        {
            var go = new GameObject("HD2DDemoRecorder_Temp");
            var rec = go.AddComponent<HD2DDemoRecorder>();
            rec.StartCoroutine(rec.RecordRoutine(absoluteOutDir, targetFrames, fps));
        }

        private IEnumerator RecordRoutine(string outDir, int targetFrames, float fps)
        {
            Directory.CreateDirectory(outDir);
            string doneFile = Path.Combine(outDir, "DONE.txt");
            if (File.Exists(doneFile)) File.Delete(doneFile);

            var boot = FindAnyObjectByType<HD2DVerticalSliceBootstrap>();
            if (boot != null) boot.LaunchQuickDemoBattle();

            var presenter = FindAnyObjectByType<HD2DBattlePresenter>();

            // Let battle arena & particle prewarm settle cleanly
            yield return new WaitForSeconds(0.35f);

            float interval = 1f / Mathf.Max(5f, fps);
            int heroTurnsHandled = 0;
            int waitIdleFrames = 0;

            for (int i = 0; i < targetFrames; i++)
            {
                if (presenter != null && presenter.IsWaitingForPlayerInput)
                {
                    waitIdleFrames++;
                    // Brief pause so viewer sees the CTB command deck & highlighted active hero before clicking!
                    int delay = heroTurnsHandled == 0 ? 10 : 6;
                    if (waitIdleFrames >= delay)
                    {
                        waitIdleFrames = 0;
                        int heroIdx = presenter.CurrentWaitingHeroIndex;
                        if (heroIdx == 1 && TryClickFirstSkill())
                        {
                            heroTurnsHandled++;
                        }
                        else if (ClickButtonByName("BtnAttack"))
                        {
                            heroTurnsHandled++;
                        }
                    }
                }
                else
                {
                    waitIdleFrames = 0;
                }

                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex != null)
                {
                    byte[] png = tex.EncodeToPNG();
                    File.WriteAllBytes(Path.Combine(outDir, $"f_{i:D3}.png"), png);
                    Destroy(tex);
                }

                yield return new WaitForSeconds(interval);
            }

            File.WriteAllText(doneFile, $"Captured {targetFrames} frames (CTB hero turns handled: {heroTurnsHandled}).");
            Destroy(gameObject);
        }

        private static bool ClickButtonByName(string goName)
        {
            var buttons = FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] != null && buttons[i].interactable && buttons[i].gameObject.name == goName)
                {
                    buttons[i].onClick.Invoke();
                    return true;
                }
            }
            return false;
        }

        private static bool TryClickFirstSkill()
        {
            if (!ClickButtonByName("BtnSkill")) return false;
            var buttons = FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Button fallback = null;
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null || !buttons[i].interactable) continue;
                if (buttons[i].gameObject.name == "Skill_40")
                {
                    buttons[i].onClick.Invoke();
                    return true;
                }
                if (fallback == null && buttons[i].gameObject.name.StartsWith("Skill_"))
                    fallback = buttons[i];
            }
            if (fallback != null)
            {
                fallback.onClick.Invoke();
                return true;
            }
            ClickButtonByName("BtnSkillBack");
            return false;
        }

        // ═══════════════════════════════════════════════════════════════════════════════════════
        // Effekseer Set C PlayMode 3D Audit Capture & Studio Flipbook Baker
        // ═══════════════════════════════════════════════════════════════════════════════════════

        public static void CaptureSetCBattleAudit(string absoluteOutDir)
        {
            var go = new GameObject("HD2D_SetCAuditRecorder");
            var rec = go.AddComponent<HD2DDemoRecorder>();
            rec.StartCoroutine(rec.CaptureSetCBattleAuditRoutine(absoluteOutDir));
        }

        public static void BakeSetCStudioFlipbooks(string absoluteFlipbooksDir)
        {
            var go = new GameObject("HD2D_SetCFlipbookBaker");
            var rec = go.AddComponent<HD2DDemoRecorder>();
            rec.StartCoroutine(rec.BakeSetCStudioFlipbooksRoutine(absoluteFlipbooksDir));
        }

        private IEnumerator CaptureSetCBattleAuditRoutine(string outDir)
        {
            Directory.CreateDirectory(outDir);
            string doneFile = Path.Combine(outDir, "DONE.txt");
            if (File.Exists(doneFile)) File.Delete(doneFile);

            HD2DBattleVfxSystem.ActiveVfxPackId = HD2DBattleVfxSystem.PackOctopath;

            var boot = FindAnyObjectByType<HD2DVerticalSliceBootstrap>();
            if (boot != null) boot.LaunchQuickDemoBattle();

            yield return new WaitForSeconds(0.55f);

            var stage = FindAnyObjectByType<HD2DBattleStage>();
            var vfx = FindAnyObjectByType<HD2DBattleVfxSystem>();
            var hud = FindAnyObjectByType<HD2DBattleHud>();
            var cam = Camera.main;

            if (stage == null || vfx == null || cam == null || stage.EnemyViews.Count == 0 || stage.HeroViews.Count == 0)
            {
                File.WriteAllText(doneFile, "ERROR: Missing stage/vfx/cam/units.");
                Destroy(gameObject);
                yield break;
            }

            // Use Enemy 0 (Boss/Monster) for offensive VFX, Hero 0 for ally support VFX
            var enemy = stage.EnemyViews[0];
            var hero = stage.HeroViews[0];
            stage.SetTargetHighlight(0);
            stage.SetActiveHeroHighlight(0);

            yield return new WaitForSeconds(0.15f);
            yield return CaptureScreenPng(Path.Combine(outDir, "baseline.png"));

            // Save exact screen-space target anchors for photometric & geometric audit
            var eFoot = cam.WorldToScreenPoint(enemy.HomePosition);
            var eCenter = cam.WorldToScreenPoint(enemy.CenterWorldPos);
            var eTop = cam.WorldToScreenPoint(enemy.TopWorldPos);
            var hFoot = cam.WorldToScreenPoint(hero.HomePosition);
            var hCenter = cam.WorldToScreenPoint(hero.CenterWorldPos);
            var hTop = cam.WorldToScreenPoint(hero.TopWorldPos);
            int sw = Screen.width;
            int sh = Screen.height;
            string eh = enemy.BillboardHeight.ToString("F3");
            string hh = hero.BillboardHeight.ToString("F3");
            string anchorsJson =
                $"{{\"screenW\":{sw},\"screenH\":{sh}," +
                $"\"enemy\":{{\"footX\":{eFoot.x:F1},\"footY\":{sh - eFoot.y:F1},\"centerX\":{eCenter.x:F1},\"centerY\":{sh - eCenter.y:F1},\"topY\":{sh - eTop.y:F1},\"height\":{eh}}}," +
                $"\"hero\":{{\"footX\":{hFoot.x:F1},\"footY\":{sh - hFoot.y:F1},\"centerX\":{hCenter.x:F1},\"centerY\":{sh - hCenter.y:F1},\"topY\":{sh - hTop.y:F1},\"height\":{hh}}}}}";
            File.WriteAllText(Path.Combine(outDir, "anchors.json"), anchorsJson);

            string[] allKeys =
            {
                "slash", "double_slash", "crit_slash", "thunder_slash", "hit_spark", "buff_atk",
                "fire", "fire_ring", "meteor", "dark_fire", "explosion", "storm",
                "ice", "thunder", "holy", "dark", "heal", "defend"
            };
            var supportKeys = new HashSet<string> { "heal", "defend", "buff_atk" };

            // 1. Capture all 18 Set C Effekseer effects (3 time slices each so we always catch exact peak!)
            foreach (string key in allKeys)
            {
                EffekseerSystem.StopAllEffects();
                yield return new WaitForSeconds(0.08f);

                bool isSupport = supportKeys.Contains(key);
                var target = isSupport ? hero : enemy;
                float dur = vfx.GetEffectDurationByKey(key, HD2DBattleVfxSystem.PackOctopath);
                vfx.PlayEffectByKey(key, target.HomePosition, target.CenterWorldPos, false, 1f, 1f, target.BillboardHeight, HD2DBattleVfxSystem.PackOctopath);

                float t1 = Mathf.Clamp(dur * 0.24f, 0.12f, 0.36f);
                float t2 = Mathf.Clamp(dur * 0.44f, 0.24f, 0.62f);
                float t3 = Mathf.Clamp(dur * 0.66f, 0.36f, 0.90f);

                yield return new WaitForSeconds(t1);
                yield return CaptureScreenPng(Path.Combine(outDir, $"setC_{key}_t1.png"));
                yield return new WaitForSeconds(Mathf.Max(0.05f, t2 - t1));
                yield return CaptureScreenPng(Path.Combine(outDir, $"setC_{key}_t2.png"));
                yield return new WaitForSeconds(Mathf.Max(0.05f, t3 - t2));
                yield return CaptureScreenPng(Path.Combine(outDir, $"setC_{key}_t3.png"));

                EffekseerSystem.StopAllEffects();
                yield return new WaitForSeconds(0.18f);
            }

            // 2. Capture Set A & Set B for 6 signature skills for apples-to-apples 3D A/B/C comparison
            string[] compareKeys = { "thunder_slash", "fire", "meteor", "ice", "holy", "heal" };
            foreach (string pack in new[] { HD2DBattleVfxSystem.PackPixelFx, HD2DBattleVfxSystem.PackCodex })
            {
                string tag = pack == HD2DBattleVfxSystem.PackPixelFx ? "setA" : "setB";
                foreach (string key in compareKeys)
                {
                    bool isSupport = supportKeys.Contains(key);
                    var target = isSupport ? hero : enemy;
                    float dur = vfx.GetEffectDurationByKey(key, pack);
                    vfx.PlayEffectByKey(key, target.HomePosition, target.CenterWorldPos, false, 1f, 1f, target.BillboardHeight, pack);
                    yield return new WaitForSeconds(Mathf.Clamp(dur * 0.42f, 0.16f, 0.55f));
                    yield return CaptureScreenPng(Path.Combine(outDir, $"{tag}_{key}.png"));
                    yield return new WaitForSeconds(Mathf.Max(0.35f, dur * 0.65f));
                }
            }

            // 3. Capture 3 Ultimate Finisher Showcases (Dimmed Arena + Cut-In Banner + Effekseer 3D!)
            var ultCases = new (string key, string caster, string skill)[]
            {
                ("meteor", "莉莎", "七彩陨石雨"),
                ("holy", "莉莎", "圣辉审判"),
                ("thunder_slash", "阿凯", "天雷一闪"),
            };
            foreach (var u in ultCases)
            {
                EffekseerSystem.StopAllEffects();
                stage.SetArenaDimming(0.68f);
                stage.FocusCameraOnUltimate(enemy.CenterWorldPos);
                if (hud != null)
                {
                    hud.ShowUltimateCutIn(u.caster, u.skill, HD2DBattleVfxSystem.GetAccentColorForKey(u.key), 1.35f);
                }
                vfx.PlayUltimateChargeAura(hero.HomePosition, u.key, 0.55f, hero.BillboardHeight);
                yield return new WaitForSeconds(0.36f);
                float dur = vfx.GetEffectDurationByKey(u.key, HD2DBattleVfxSystem.PackOctopath);
                vfx.PlayEffectByKey(u.key, enemy.HomePosition, enemy.CenterWorldPos, false, 1.15f, 1f, enemy.BillboardHeight, HD2DBattleVfxSystem.PackOctopath);
                yield return new WaitForSeconds(Mathf.Clamp(dur * 0.42f, 0.22f, 0.55f));
                yield return CaptureScreenPng(Path.Combine(outDir, $"ult_{u.key}.png"));
                EffekseerSystem.StopAllEffects();
                stage.SetArenaDimming(0f);
                stage.ResetCameraToWide();
                yield return new WaitForSeconds(0.45f);
            }

            // 4. Capture 2-enemy, 3-enemy, and 4-enemy spacious formation verification frames in live Main scene!
            if (boot != null)
            {
                yield return CaptureScreenPng(Path.Combine(outDir, "formation_2.png"));

                boot.LaunchCustomTestBattle(new[] { 1, 2, 3 }, new[] { 13, 15, 26 });
                yield return new WaitForSeconds(0.45f);
                yield return CaptureScreenPng(Path.Combine(outDir, "formation_3.png"));

                boot.LaunchCustomTestBattle(new[] { 1, 2, 3, 4 }, new[] { 13, 15, 26, 16 });
                yield return new WaitForSeconds(0.45f);
                yield return CaptureScreenPng(Path.Combine(outDir, "formation_4.png"));
            }

            File.WriteAllText(doneFile, "OK: Captured baseline + 18x3 Set C + 6x2 Set A/B + 3 Ultimates + 3 Formations.");
            Destroy(gameObject);
        }

        private IEnumerator CaptureScreenPng(string filePath)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex != null)
            {
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
                Destroy(tex);
            }
        }

        private IEnumerator BakeSetCStudioFlipbooksRoutine(string outDir)
        {
            Directory.CreateDirectory(outDir);
            string doneFile = Path.Combine(outDir, "BAKE_DONE.txt");
            if (File.Exists(doneFile)) File.Delete(doneFile);

            EffekseerSystem.StopAllEffects();
            yield return new WaitForSeconds(0.10f);

            // Isolated high-altitude studio stage (zero background geometry in range)
            Vector3 studioOrigin = new Vector3(0f, 320f, 0f);
            var camGo = new GameObject("EffekseerStudioBakeCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.orthographic = false;
            cam.fieldOfView = 26f;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 24f;
            cam.cullingMask = 1 << 0; // Default layer (Effekseer renders here)
            cam.depth = 50;

            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = false; // Keep Studio preview crisp & true to color!
            urpCam.antialiasing = AntialiasingMode.None;

            const int frameSize = 128;
            const int numFrames = 16;
            const float worldSpan = 3.20f; // 3.2m tall virtual frame -> generous headroom for all 18 effects
            float camDist = (worldSpan * 0.5f) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            Quaternion camTilt = Quaternion.Euler(16f, 0f, 0f);

            var rt = new RenderTexture(frameSize, frameSize, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 1;
            rt.filterMode = FilterMode.Bilinear;
            rt.Create();
            cam.targetTexture = rt;

            var readTex = new Texture2D(frameSize, frameSize, TextureFormat.RGBA32, false);
            var vfxPlayer = FindAnyObjectByType<HD2DEffekseerVfxPlayer>();
            if (vfxPlayer == null)
            {
                var pGo = new GameObject("TempEffekseerBakePlayer");
                vfxPlayer = pGo.AddComponent<HD2DEffekseerVfxPlayer>();
            }

            string[] allKeys =
            {
                "slash", "double_slash", "crit_slash", "thunder_slash", "hit_spark", "buff_atk",
                "fire", "fire_ring", "meteor", "dark_fire", "explosion", "storm",
                "ice", "thunder", "holy", "dark", "heal", "defend"
            };

            foreach (string key in allKeys)
            {
                EffekseerSystem.StopAllEffects();
                yield return new WaitForSeconds(0.06f);

                var spec = HD2DEffekseerVfxPlayer.GetSpec(key);
                // Frame pivot: feet-anchored effects sit at bottom 22% (pivotY = 0.78); center-anchored sit dead center (pivotY = 0.50)
                float pivotY = spec.AnchorAtCenter ? 0.50f : 0.78f;
                float camLookOffsetY = (pivotY - 0.50f) * worldSpan;
                Vector3 lookTarget = studioOrigin + new Vector3(0f, camLookOffsetY, 0f);
                camGo.transform.position = lookTarget + camTilt * new Vector3(0f, 0f, -camDist);
                camGo.transform.rotation = camTilt;

                Vector3 spawnPos = studioOrigin + new Vector3(spec.XOffset, spec.YOffset, spec.ZOffset);
                var handle = vfxPlayer.PlayRawAsset(spec.ResourcePath, spawnPos, spec.BaseScale, spec.RotationEuler, spec.Speed, spec.Tint);

                var strip = new Texture2D(frameSize * numFrames, frameSize, TextureFormat.RGBA32, false);
                var clearPixels = new Color32[frameSize * numFrames * frameSize];
                strip.SetPixels32(clearPixels);

                float stepSec = Mathf.Max(0.03f, spec.Duration / numFrames);
                for (int f = 0; f < numFrames; f++)
                {
                    yield return new WaitForEndOfFrame();
                    RenderTexture prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    readTex.ReadPixels(new Rect(0, 0, frameSize, frameSize), 0, 0, false);
                    readTex.Apply(false, false);
                    RenderTexture.active = prev;

                    Color[] src = readTex.GetPixels();
                    Color[] dst = new Color[src.Length];
                    for (int i = 0; i < src.Length; i++)
                    {
                        Color c = src[i];
                        float lum = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                        float outA = Mathf.Clamp01(Mathf.Max(c.a, Mathf.Pow(lum, 0.78f)));
                        if (outA < 0.015f)
                        {
                            dst[i] = new Color(0f, 0f, 0f, 0f);
                        }
                        else
                        {
                            float invA = 1f / Mathf.Max(outA, 0.25f);
                            dst[i] = new Color(
                                Mathf.Clamp01(c.r * invA),
                                Mathf.Clamp01(c.g * invA),
                                Mathf.Clamp01(c.b * invA),
                                outA);
                        }
                    }
                    strip.SetPixels(f * frameSize, 0, frameSize, frameSize, dst);

                    if (f < numFrames - 1)
                    {
                        yield return new WaitForSeconds(stepSec);
                    }
                }

                strip.Apply(false, false);
                File.WriteAllBytes(Path.Combine(outDir, $"{key}.png"), strip.EncodeToPNG());
                Destroy(strip);

                if (handle.exists) handle.Stop();

                float fps = Mathf.Clamp(numFrames / Mathf.Max(0.35f, spec.Duration), 10f, 30f);
                string anchorMode = spec.AnchorAtCenter ? "center" : "feet";
                string metaJson =
                    "{\n" +
                    $"  \"key\": \"{key}\",\n" +
                    "  \"pack\": \"octopath\",\n" +
                    $"  \"sourceId\": \"Effekseer/{spec.ResourcePath}\",\n" +
                    "  \"layerMode\": \"front\",\n" +
                    $"  \"fps\": {fps:F2},\n" +
                    "  \"loop\": false,\n" +
                    $"  \"frames\": {numFrames},\n" +
                    $"  \"columns\": {numFrames},\n" +
                    "  \"rows\": 1,\n" +
                    $"  \"frameW\": {frameSize},\n" +
                    $"  \"frameH\": {frameSize},\n" +
                    "  \"pivotX\": 0.5,\n" +
                    $"  \"pivotY\": {pivotY:F2},\n" +
                    "  \"hasBack\": false,\n" +
                    "  \"hasGlow\": false,\n" +
                    "  \"hasBackGlow\": false,\n" +
                    $"  \"worldHeight\": {worldSpan:F2},\n" +
                    "  \"targetRefHeight\": 1.0,\n" +
                    $"  \"targetFitStrength\": {spec.FitStrength:F2},\n" +
                    $"  \"minFitScale\": {spec.MinFit:F2},\n" +
                    $"  \"maxFitScale\": {spec.MaxFit:F2},\n" +
                    $"  \"anchorMode\": \"{anchorMode}\",\n" +
                    "  \"defaultFlipX\": false\n" +
                    "}\n";
                File.WriteAllText(Path.Combine(outDir, $"{key}.json"), metaJson, Encoding.UTF8);
            }

            EffekseerSystem.StopAllEffects();
            cam.targetTexture = null;
            rt.Release();
            Destroy(rt);
            Destroy(readTex);
            Destroy(camGo);

            File.WriteAllText(doneFile, $"OK: Baked {allKeys.Length} Effekseer Set C Studio flipbooks into {outDir}.");
            Destroy(gameObject);
        }

        /// <summary>
        /// Deterministic fixed-fps in-engine BattleSandbox video frame recorder (zero desktop capture, zero dropped frames).
        /// Drives authentic BattleSandbox turns via HD2DBattleSandboxService.Act and logs exact frame markers to DONE.txt.
        /// Optional scriptActions syntax (semicolon-separated):
        ///   "attack:0;skill:173:0;skill:41:1;skill:43:3;skill:49:0;skill:58:1;skill:72:0"
        /// </summary>
        public static void RecordBattleSandboxClip(
            string absoluteOutDir,
            int fps = 24,
            int maxFrames = 360,
            string targetOrderCsv = "",
            string scriptActions = "")
        {
            var go = new GameObject("HD2D_BattleSandboxRecorder");
            var rec = go.AddComponent<HD2DDemoRecorder>();
            rec.StartCoroutine(rec.RecordBattleSandboxRoutine(absoluteOutDir, fps, maxFrames, targetOrderCsv, scriptActions));
        }

        private void OnDestroy()
        {
            if (Time.captureFramerate != 0) Time.captureFramerate = 0;
        }

        private struct ScriptedActionStep
        {
            public string Kind;
            public int Id;
            public int Target;
            public string VfxKey;
            public bool TargetIsHero;
        }

        private IEnumerator RecordBattleSandboxRoutine(
            string outDir,
            int fps,
            int maxFrames,
            string targetOrderCsv,
            string scriptActions)
        {
            Directory.CreateDirectory(outDir);
            string doneFile = Path.Combine(outDir, "DONE.txt");
            if (File.Exists(doneFile)) File.Delete(doneFile);

            var targetQueue = new List<int>();
            if (!string.IsNullOrWhiteSpace(targetOrderCsv))
            {
                foreach (var tok in targetOrderCsv.Split(','))
                {
                    if (int.TryParse(tok.Trim(), out int idx) && idx >= 0) targetQueue.Add(idx);
                }
            }

            var scriptQueue = new List<ScriptedActionStep>();
            if (!string.IsNullOrWhiteSpace(scriptActions))
            {
                foreach (var raw in scriptActions.Split(new[] { ';', '|' }, System.StringSplitOptions.RemoveEmptyEntries))
                {
                    var parts = raw.Trim().Split(':');
                    if (parts.Length == 0) continue;
                    string kind = parts[0].Trim().ToLowerInvariant();
                    if (kind == "attack")
                    {
                        int tgt = parts.Length >= 2 && int.TryParse(parts[1].Trim(), out int t) ? t : 0;
                        scriptQueue.Add(new ScriptedActionStep { Kind = "attack", Id = -1, Target = tgt });
                    }
                    else if (kind == "skill" || kind == "item")
                    {
                        int id = parts.Length >= 2 && int.TryParse(parts[1].Trim(), out int iVal) ? iVal : -1;
                        int tgt = parts.Length >= 3 && int.TryParse(parts[2].Trim(), out int tVal) ? tVal : 0;
                        scriptQueue.Add(new ScriptedActionStep { Kind = kind, Id = id, Target = tgt });
                    }
                    else if (kind == "vfx" || kind == "hvfx")
                    {
                        string vkey = parts.Length >= 2 ? parts[1].Trim().ToLowerInvariant() : "slash";
                        int tgt = parts.Length >= 3 && int.TryParse(parts[2].Trim(), out int tVal) ? tVal : 0;
                        scriptQueue.Add(new ScriptedActionStep { Kind = "vfx", VfxKey = vkey, Target = tgt, TargetIsHero = (kind == "hvfx") });
                    }
                }
            }

            int clampedFps = Mathf.Clamp(fps, 12, 60);
            int clampedMax = Mathf.Clamp(maxFrames, 48, 1800);
            var sb = new StringBuilder();
            Time.captureFramerate = clampedFps;

            int waitIdleFrames = 0;
            int previewCooldownFrames = 0;
            int postScriptTailFrames = 0;
            int turnIdx = 0;
            int captured = 0;
            string lastBanner = "";

            try
            {
                for (int f = 0; f < clampedMax; f++)
                {
                    var presenter = FindAnyObjectByType<HD2DBattlePresenter>();
                    var stage = FindAnyObjectByType<HD2DBattleStage>();
                    var hud = FindAnyObjectByType<HD2DBattleHud>();

                    if (previewCooldownFrames > 0)
                    {
                        previewCooldownFrames--;
                        if (previewCooldownFrames == 0 && stage != null) stage.SetArenaDimming(0f);
                        yield return CaptureScreenPng(Path.Combine(outDir, $"f_{f:D4}.png"));
                        captured++;
                        continue;
                    }

                    if (hud != null)
                    {
                        var bannerObj = hud.transform.Find("BattleHudSafeRoot/ActionCalloutBanner/Label")
                            ?? hud.transform.Find("BattleSafeRoot/ActionCalloutBanner/Label");
                        var bannerTxt = bannerObj != null ? bannerObj.GetComponent<Text>() : null;
                        string curBanner = (bannerTxt != null && bannerTxt.gameObject.activeInHierarchy) ? bannerTxt.text : "";
                        if (!string.IsNullOrEmpty(curBanner) && curBanner != lastBanner)
                        {
                            lastBanner = curBanner;
                            sb.AppendLine($"frame={f:D4} banner={curBanner}");
                        }
                    }

                    if (presenter != null && presenter.IsOutcomeShown)
                    {
                        // Capture a short victory settle beat, then stop cleanly
                        yield return CaptureScreenPng(Path.Combine(outDir, $"f_{f:D4}.png"));
                        captured++;
                        if (waitIdleFrames++ >= clampedFps) break;
                        continue;
                    }

                    if (presenter != null && presenter.IsWaitingForPlayerInput)
                    {
                        if (scriptQueue.Count > 0 && turnIdx >= scriptQueue.Count)
                        {
                            // All scripted hero turns finished and animated — capture a clean settle beat then stop!
                            yield return CaptureScreenPng(Path.Combine(outDir, $"f_{f:D4}.png"));
                            captured++;
                            if (++postScriptTailFrames >= Mathf.Max(14, clampedFps * 3 / 4)) break;
                            continue;
                        }

                        waitIdleFrames++;
                        if (waitIdleFrames >= 5)
                        {
                            waitIdleFrames = 0;
                            if (scriptQueue.Count > 0)
                            {
                                var step = scriptQueue[turnIdx];
                                if (step.Kind == "vfx")
                                {
                                    var vfxSys = FindAnyObjectByType<HD2DBattleVfxSystem>();
                                    var list = step.TargetIsHero ? stage?.HeroViews : stage?.EnemyViews;
                                    if (vfxSys != null && list != null && list.Count > 0)
                                    {
                                        int idx = Mathf.Clamp(step.Target, 0, list.Count - 1);
                                        var tv = list[idx];
                                        float dur = vfxSys.GetEffectDurationByKey(step.VfxKey);
                                        vfxSys.PlayEffectByKey(step.VfxKey, tv.FootWorldPos, tv.CenterWorldPos, step.TargetIsHero, 1.06f, 1.0f, tv.BillboardHeight);
                                        previewCooldownFrames = Mathf.Clamp(Mathf.CeilToInt((dur + 0.16f) * clampedFps), 16, 48);
                                        sb.AppendLine($"frame={f:D4} script_step={turnIdx} kind=vfx key={step.VfxKey} hero={step.TargetIsHero} target={idx} dur={dur:F2}s");
                                    }
                                    turnIdx++;
                                }
                                else
                                {
                                    var (okAct, _) = HD2DBattleSandboxService.Act(step.Kind, step.Id, step.Target);
                                    sb.AppendLine($"frame={f:D4} script_step={turnIdx} kind={step.Kind} id={step.Id} target={step.Target} ok={okAct}");
                                    if (!okAct)
                                    {
                                        HD2DBattleSandboxService.Act("attack", -1, 0);
                                        sb.AppendLine($"frame={f:D4} fallback_attack target=0");
                                    }
                                    turnIdx++;
                                }
                            }
                            else
                            {
                                int targetIdx = 0;
                                if (turnIdx < targetQueue.Count)
                                {
                                    targetIdx = targetQueue[turnIdx];
                                }
                                if (stage != null && stage.EnemyViews != null && stage.EnemyViews.Count > 0)
                                {
                                    if (targetIdx < 0 || targetIdx >= stage.EnemyViews.Count || !stage.EnemyViews[targetIdx].gameObject.activeSelf)
                                    {
                                        for (int ei = 0; ei < stage.EnemyViews.Count; ei++)
                                        {
                                            if (stage.EnemyViews[ei] != null && stage.EnemyViews[ei].gameObject.activeSelf)
                                            {
                                                targetIdx = ei;
                                                break;
                                            }
                                        }
                                    }
                                }
                                HD2DBattleSandboxService.Act("attack", -1, targetIdx);
                                sb.AppendLine($"frame={f:D4} hero_attack target={targetIdx}");
                                turnIdx++;
                            }
                        }
                    }
                    else
                    {
                        waitIdleFrames = 0;
                    }

                    yield return CaptureScreenPng(Path.Combine(outDir, $"f_{f:D4}.png"));
                    captured++;
                }
            }
            finally
            {
                Time.captureFramerate = 0;
            }

            sb.Insert(0, $"OK: Captured {captured} frames at {clampedFps}fps (heroTurns={turnIdx})\n");
            File.WriteAllText(doneFile, sb.ToString(), Encoding.UTF8);
            Destroy(gameObject);
        }
    }
}
