using System;
using System.Collections;
using System.Collections.Generic;
using Effekseer;
using UnityEngine;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>
    /// Set C ("octopath" -> Effekseer 3D Artist VFX Engine):
    /// Plays genuine Japanese VFX-artist authored 3D effects via EffekseerForUnity 1.80.8 URP RenderGraph,
    /// with optional zero-code drop-in Unity Prefab override slots at Resources/VFX/Prefabs/{vfxKey}.
    ///
    /// Anti-Overexposure & Framing Architecture:
    /// 1. Every effect has explicit calibrated world scale, vertical anchor, orientation, playback speed,
    ///    and exposure tint so colors stay jewel-rich and detailed under URP ACES (zero milky white washout).
    /// 2. Universal body-size adaptation via HD2DBattleVfxSystem.ComputeTargetFitMultiplier so effects
    ///    scale gracefully from small slimes/heroes (~1.0m) up to massive bosses (~1.94m).
    /// 3. Subtle dynamic URP PointLight bounce (intensity 2.0-4.2) illuminates surrounding HD-2D stone tiles
    ///    and pixel sprites without blowing out highlights.
    /// </summary>
    public sealed class HD2DEffekseerVfxPlayer : MonoBehaviour
    {
        public sealed class EffectSpec
        {
            public string Key;
            public string ResourcePath; // Relative to Resources/Effekseer/
            public float BaseScale = 0.24f;
            public float XOffset = 0.0f; // Compensates internal .efkproj X bias (flipped on reverseDirection)
            public float YOffset = 0.0f;
            public float ZOffset = 0.0f; // Negative = pulled forward ALONG camera-to-target ray (zero sideways parallax drift!)
            public Vector3 RotationEuler = Vector3.zero;
            public bool FlipYawOnReverse = false;
            public bool AnchorAtCenter = false;
            public float Speed = 1.15f;
            public float Duration = 1.05f;
            public float FitStrength = 0.55f;
            public float MinFit = 0.80f;
            public float MaxFit = 1.50f;
            public Color Tint = Color.white;
            public Color LightColor = new Color(1.0f, 0.78f, 0.45f);
            public float LightIntensity = 3.2f;
            public float LightRange = 4.2f;
        }

        private static readonly Dictionary<string, EffectSpec> Specs = new Dictionary<string, EffectSpec>(StringComparer.OrdinalIgnoreCase)
        {
            // ── Physical / Blade Arts (100% Zero-Distortion, Zero-Skybox Combat VFX) ─────────
            ["slash"] = new EffectSpec
            {
                Key = "slash",
                ResourcePath = "tktk01/Sword4",
                BaseScale = 0.19f, XOffset = 0.28f, YOffset = 0.02f, ZOffset = -0.22f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = true,
                AnchorAtCenter = true, Speed = 1.35f, Duration = 0.72f,
                FitStrength = 0.50f, Tint = new Color(0.86f, 0.94f, 1.0f, 1f),
                LightColor = new Color(0.55f, 0.82f, 1.0f), LightIntensity = 2.6f
            },
            ["double_slash"] = new EffectSpec
            {
                Key = "double_slash",
                ResourcePath = "NextSoft01/Sword2",
                BaseScale = 0.28f, XOffset = -0.18f, YOffset = -0.05f, ZOffset = -0.22f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = true,
                AnchorAtCenter = true, Speed = 1.35f, Duration = 0.80f,
                FitStrength = 0.50f, Tint = new Color(0.96f, 0.90f, 0.80f, 1f),
                LightColor = new Color(0.95f, 0.80f, 0.45f), LightIntensity = 2.8f
            },
            ["crit_slash"] = new EffectSpec
            {
                Key = "crit_slash",
                ResourcePath = "tktk02/Sword6",
                BaseScale = 0.15f, XOffset = 0.15f, YOffset = 0.02f, ZOffset = -0.24f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = true,
                AnchorAtCenter = true, Speed = 1.30f, Duration = 0.86f,
                FitStrength = 0.48f, Tint = new Color(1.0f, 0.88f, 0.62f, 1f),
                LightColor = new Color(1.0f, 0.82f, 0.35f), LightIntensity = 3.2f
            },
            ["thunder_slash"] = new EffectSpec
            {
                Key = "thunder_slash",
                ResourcePath = "NextSoft01/MagicSword",
                BaseScale = 0.21f, XOffset = 0.0f, YOffset = 0.48f, ZOffset = -0.24f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = true,
                AnchorAtCenter = true, Speed = 1.30f, Duration = 0.85f,
                FitStrength = 0.48f, Tint = new Color(0.58f, 0.90f, 1.0f, 1f),
                LightColor = new Color(0.42f, 0.82f, 1.0f), LightIntensity = 3.4f
            },
            ["hit_spark"] = new EffectSpec
            {
                Key = "hit_spark",
                ResourcePath = "MAGICALxSPIRAL/Attack_Impact",
                BaseScale = 0.34f, XOffset = 0.55f, YOffset = 0.02f, ZOffset = -0.24f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = false,
                AnchorAtCenter = true, Speed = 1.35f, Duration = 0.58f,
                FitStrength = 0.44f, Tint = new Color(1.0f, 0.88f, 0.72f, 1f),
                LightColor = new Color(1.0f, 0.72f, 0.32f), LightIntensity = 2.6f
            },

            // ── Fire / Explosive / Meteor ─────────────────────────────────────────────────────
            ["fire"] = new EffectSpec
            {
                Key = "fire",
                ResourcePath = "NextSoft01/MagicFire1",
                BaseScale = 0.38f, XOffset = 0.0f, YOffset = 0.04f, ZOffset = -0.18f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = false,
                AnchorAtCenter = false, Speed = 1.45f, Duration = 0.98f,
                FitStrength = 0.56f, Tint = new Color(1.0f, 0.84f, 0.70f, 1f),
                LightColor = new Color(1.0f, 0.45f, 0.12f), LightIntensity = 3.4f
            },
            ["fire_ring"] = new EffectSpec
            {
                Key = "fire_ring",
                ResourcePath = "NextSoft01/MagicFire2",
                BaseScale = 0.35f, XOffset = -0.16f, YOffset = 0.05f, ZOffset = -0.16f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = false,
                AnchorAtCenter = false, Speed = 1.35f, Duration = 1.02f,
                FitStrength = 0.54f, Tint = new Color(1.0f, 0.84f, 0.72f, 1f),
                LightColor = new Color(1.0f, 0.42f, 0.14f), LightIntensity = 3.6f
            },
            ["explosion"] = new EffectSpec
            {
                Key = "explosion",
                ResourcePath = "tktk02/Fire8",
                BaseScale = 0.27f, XOffset = 0.0f, YOffset = -0.04f, ZOffset = -0.14f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = false,
                AnchorAtCenter = true, Speed = 1.25f, Duration = 1.00f,
                FitStrength = 0.54f, Tint = new Color(1.0f, 0.84f, 0.70f, 1f),
                LightColor = new Color(1.0f, 0.48f, 0.14f), LightIntensity = 3.6f
            },
            ["meteor"] = new EffectSpec
            {
                Key = "meteor",
                ResourcePath = "MAGICALxSPIRAL/meteo1",
                BaseScale = 0.22f, XOffset = 0.30f, YOffset = 0.02f, ZOffset = -0.18f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = true,
                AnchorAtCenter = false, Speed = 1.30f, Duration = 1.30f,
                FitStrength = 0.54f, Tint = new Color(1.0f, 0.86f, 0.72f, 1f),
                LightColor = new Color(1.0f, 0.42f, 0.12f), LightIntensity = 3.8f, LightRange = 5.4f
            },

            // ── Ice / Thunder / Storm ─────────────────────────────────────────────────────────
            ["ice"] = new EffectSpec
            {
                Key = "ice",
                ResourcePath = "NextSoft01/MagicCold",
                BaseScale = 0.25f, XOffset = -0.26f, YOffset = -0.16f, ZOffset = -0.18f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = false,
                AnchorAtCenter = false, Speed = 1.30f, Duration = 1.02f,
                FitStrength = 0.54f, Tint = new Color(0.74f, 0.93f, 1.0f, 1f),
                LightColor = new Color(0.35f, 0.82f, 1.0f), LightIntensity = 3.2f
            },
            ["thunder"] = new EffectSpec
            {
                Key = "thunder",
                ResourcePath = "NextSoft01/MagicThunder",
                BaseScale = 0.28f, XOffset = 0.0f, YOffset = 0.04f, ZOffset = -0.18f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = false,
                AnchorAtCenter = false, Speed = 1.20f, Duration = 1.02f,
                FitStrength = 0.54f, Tint = new Color(0.76f, 0.92f, 1.0f, 1f),
                LightColor = new Color(0.45f, 0.84f, 1.0f), LightIntensity = 3.4f
            },
            ["storm"] = new EffectSpec
            {
                Key = "storm",
                ResourcePath = "NextSoft01/MagicTornade",
                BaseScale = 0.16f, XOffset = 0.0f, YOffset = 0.04f, ZOffset = -0.18f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = false,
                AnchorAtCenter = false, Speed = 1.25f, Duration = 1.05f,
                FitStrength = 0.52f, Tint = new Color(0.62f, 1.0f, 0.80f, 1f),
                LightColor = new Color(0.32f, 0.95f, 0.65f), LightIntensity = 3.0f
            },

            // ── Holy / Dark / Dark Fire ───────────────────────────────────────────────────────
            ["holy"] = new EffectSpec
            {
                Key = "holy",
                ResourcePath = "MAGICALxSPIRAL/Holy2",
                BaseScale = 0.25f, XOffset = 0.0f, YOffset = 0.04f, ZOffset = -0.18f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = false,
                AnchorAtCenter = false, Speed = 1.20f, Duration = 1.15f,
                FitStrength = 0.54f, Tint = new Color(1.0f, 0.92f, 0.66f, 1f),
                LightColor = new Color(1.0f, 0.86f, 0.38f), LightIntensity = 3.5f
            },
            ["dark"] = new EffectSpec
            {
                Key = "dark",
                ResourcePath = "tktk01/Dark2",
                BaseScale = 0.19f, XOffset = 0.0f, YOffset = 0.04f, ZOffset = -0.18f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = false,
                AnchorAtCenter = true, Speed = 1.20f, Duration = 1.15f,
                FitStrength = 0.52f, Tint = new Color(0.88f, 0.68f, 1.0f, 1f),
                LightColor = new Color(0.68f, 0.22f, 0.98f), LightIntensity = 3.2f
            },
            ["dark_fire"] = new EffectSpec
            {
                Key = "dark_fire",
                ResourcePath = "NextSoft01/MagicDark",
                BaseScale = 0.35f, XOffset = 0.38f, YOffset = 0.05f, ZOffset = -0.18f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = false,
                AnchorAtCenter = false, Speed = 1.30f, Duration = 1.05f,
                FitStrength = 0.56f, Tint = new Color(0.88f, 0.72f, 1.0f, 1f),
                LightColor = new Color(0.72f, 0.24f, 0.98f), LightIntensity = 3.2f
            },

            // ── Support: Heal / Defend / Buff ─────────────────────────────────────────────────
            ["heal"] = new EffectSpec
            {
                Key = "heal",
                ResourcePath = "tktk01/Cure7",
                BaseScale = 0.26f, XOffset = 0.0f, YOffset = 0.04f, ZOffset = -0.16f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = false,
                AnchorAtCenter = false, Speed = 1.25f, Duration = 1.10f,
                FitStrength = 0.50f, Tint = new Color(0.68f, 1.0f, 0.78f, 1f),
                LightColor = new Color(0.32f, 0.95f, 0.58f), LightIntensity = 2.6f
            },
            ["defend"] = new EffectSpec
            {
                Key = "defend",
                ResourcePath = "Version16/Barrior01",
                BaseScale = 0.165f, XOffset = 0.0f, YOffset = 0.22f, ZOffset = -0.14f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = false,
                AnchorAtCenter = false, Speed = 1.15f, Duration = 1.05f,
                FitStrength = 0.48f, Tint = new Color(0.72f, 0.92f, 1.0f, 1f),
                LightColor = new Color(0.38f, 0.84f, 1.0f), LightIntensity = 2.6f
            },
            ["buff_atk"] = new EffectSpec
            {
                Key = "buff_atk",
                ResourcePath = "Version16/Aura01",
                BaseScale = 0.38f, XOffset = 0.0f, YOffset = 0.02f, ZOffset = -0.16f,
                RotationEuler = Vector3.zero, FlipYawOnReverse = false,
                AnchorAtCenter = false, Speed = 1.05f, Duration = 1.05f,
                FitStrength = 0.50f, Tint = new Color(1.0f, 0.56f, 0.24f, 1f),
                LightColor = new Color(1.0f, 0.42f, 0.18f), LightIntensity = 3.0f
            },
        };

        private static readonly Dictionary<string, EffekseerEffectAsset> AssetCache =
            new Dictionary<string, EffekseerEffectAsset>(StringComparer.OrdinalIgnoreCase);

        public static EffectSpec GetSpec(string vfxKey)
        {
            string key = string.IsNullOrWhiteSpace(vfxKey) ? "slash" : vfxKey.Trim().ToLowerInvariant();
            if (Specs.TryGetValue(key, out var spec)) return spec;
            return Specs["slash"];
        }

        public static IReadOnlyCollection<string> AllKeys => Specs.Keys;

        public static EffekseerEffectAsset LoadEffekseerAsset(string resourceSubPath)
        {
            if (string.IsNullOrWhiteSpace(resourceSubPath)) return null;
            if (AssetCache.TryGetValue(resourceSubPath, out var cached) && cached != null)
            {
                EnsureNativeLoaded(cached);
                return cached;
            }

            var loaded = Resources.Load<EffekseerEffectAsset>($"Effekseer/{resourceSubPath}");
            if (loaded != null)
            {
                AssetCache[resourceSubPath] = loaded;
                EnsureNativeLoaded(loaded);
            }
            return loaded;
        }

        private static void EnsureNativeLoaded(EffekseerEffectAsset asset)
        {
            if (asset != null && EffekseerSystem.IsValid)
            {
                EffekseerSystem.Instance.LoadEffect(asset);
            }
        }

        public float GetDurationForKey(string vfxKey)
        {
            return GetSpec(vfxKey).Duration;
        }

        public Coroutine PlayUltimateChargeAura(Vector3 casterFootPos, Color accentColor, float duration, float casterWorldHeight = 1.0f)
        {
            return StartCoroutine(PlayUltimateChargeAuraRoutine(casterFootPos, accentColor, Mathf.Max(0.25f, duration), casterWorldHeight));
        }

        private IEnumerator PlayUltimateChargeAuraRoutine(Vector3 casterFootPos, Color accentColor, float duration, float casterWorldHeight)
        {
            float fit = HD2DBattleVfxSystem.ComputeTargetFitMultiplier(casterWorldHeight, 1.0f, 0.50f, 0.85f, 1.45f);
            var asset = LoadEffekseerAsset("Version16/Aura01") ?? LoadEffekseerAsset("NextSoft01/PowerUp");
            EffekseerHandle handle = new EffekseerHandle(-1);
            if (asset != null && EffekseerSystem.IsValid)
            {
                Vector3 pos = casterFootPos + new Vector3(0f, 0.05f, -0.10f);
                handle = EffekseerSystem.PlayEffect(asset, pos);
                float s = 0.24f * fit;
                handle.SetScale(new Vector3(s, s, s));
                handle.speed = 1.15f;
                Color tint = Color.Lerp(Color.white, accentColor, 0.65f);
                tint.a = 1f;
                handle.SetAllColor(tint);
            }

            var lightGo = CreateAccentLight("UltChargeLight", casterFootPos + new Vector3(0f, 0.7f, -0.3f), accentColor, 3.4f, 4.5f);
            var pt = lightGo.GetComponent<Light>();
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / duration);
                float env = Mathf.Sin(u * Mathf.PI);
                if (pt != null) pt.intensity = 3.4f * env;
                yield return null;
            }

            if (handle.exists) handle.StopRoot();
            if (lightGo != null) Destroy(lightGo);
        }

        public Coroutine PlayEffect(
            string vfxKey, Vector3 footWorldPos, Vector3 centerWorldPos,
            bool reverseDirection, float scaleMultiplier = 1f, float speedScale = 1f, float targetWorldHeight = 0f)
        {
            string key = string.IsNullOrWhiteSpace(vfxKey) ? "slash" : vfxKey.Trim().ToLowerInvariant();
            return StartCoroutine(PlayEffectRoutine(
                key, footWorldPos, centerWorldPos, reverseDirection,
                Mathf.Clamp(scaleMultiplier, 0.35f, 3.0f),
                Mathf.Max(0.4f, speedScale),
                targetWorldHeight));
        }

        private IEnumerator PlayEffectRoutine(
            string key, Vector3 footWorldPos, Vector3 centerWorldPos,
            bool reverseDirection, float scaleMultiplier, float speedScale, float targetWorldHeight)
        {
            var spec = GetSpec(key);
            float fit = HD2DBattleVfxSystem.ComputeTargetFitMultiplier(
                targetWorldHeight, 1.0f, spec.FitStrength, spec.MinFit, spec.MaxFit);

            Vector3 baseAnchor = spec.AnchorAtCenter ? centerWorldPos : footWorldPos;
            float xOff = (reverseDirection && spec.FlipYawOnReverse) ? -spec.XOffset : spec.XOffset;
            Vector3 worldOffset = new Vector3(xOff * scaleMultiplier * fit, spec.YOffset * fit, 0f);
            // Push forward strictly ALONG the camera-to-target ray so off-center monsters/heroes have ZERO sideways parallax drift!
            Vector3 forwardAlongRay = Vector3.zero;
            if (Mathf.Abs(spec.ZOffset) > 0.001f)
            {
                Camera cam = Camera.main;
                Vector3 toCam = cam != null ? (cam.transform.position - baseAnchor).normalized : new Vector3(0f, 0.25f, -0.97f).normalized;
                forwardAlongRay = toCam * (-spec.ZOffset);
            }
            Vector3 spawnPos = baseAnchor + worldOffset + forwardAlongRay;
            float duration = spec.Duration / speedScale;

            // 1. Extensible Drop-In Unity Prefab Override (Resources/VFX/Prefabs/{key}.prefab)
            var customPrefab = Resources.Load<GameObject>($"VFX/Prefabs/{key}");
            if (customPrefab != null)
            {
                var inst = Instantiate(customPrefab, spawnPos, Quaternion.Euler(spec.RotationEuler), transform);
                inst.transform.localScale = Vector3.one * (scaleMultiplier * fit);
                yield return new WaitForSeconds(duration);
                if (inst != null) Destroy(inst);
                yield break;
            }

            // 2. Effekseer 3D Artist Asset Playback
            var asset = LoadEffekseerAsset(spec.ResourcePath);
            EffekseerHandle handle = new EffekseerHandle(-1);
            if (asset != null && EffekseerSystem.IsValid)
            {
                handle = EffekseerSystem.PlayEffect(asset, spawnPos);
                float finalScale = spec.BaseScale * scaleMultiplier * fit;
                handle.SetScale(new Vector3(finalScale, finalScale, finalScale));

                Vector3 euler = spec.RotationEuler;
                if (reverseDirection && spec.FlipYawOnReverse)
                {
                    euler.y = (euler.y + 180f) % 360f;
                }
                handle.SetRotation(Quaternion.Euler(euler));
                handle.speed = spec.Speed * speedScale;
                handle.SetAllColor(spec.Tint);
            }
            else
            {
                Debug.LogWarning($"[HD2DEffekseerVfxPlayer] Asset not loaded or EffekseerSystem inactive for '{key}' ({spec.ResourcePath}).");
            }

            // 3. Subtle Dynamic Elemental Bounce Light (kept crisp & non-overexposing)
            var lightGo = CreateAccentLight($"EfkLight_{key}",
                centerWorldPos + new Vector3(0f, 0.35f, -0.55f),
                spec.LightColor, spec.LightIntensity, spec.LightRange);
            var pt = lightGo.GetComponent<Light>();

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                float pulse = u < 0.22f ? (u / 0.22f) : Mathf.Pow(1f - (u - 0.22f) / 0.78f, 1.5f);
                if (pt != null) pt.intensity = spec.LightIntensity * pulse;
                yield return null;
            }

            // Gently stop emitter root so lingering sparks fade cleanly without popping
            if (handle.exists)
            {
                handle.StopRoot();
            }
            if (lightGo != null) Destroy(lightGo);
        }

        /// <summary>
        /// Direct playback helper for Editor/PlayMode calibration & candidate visual auditing.
        /// </summary>
        public EffekseerHandle PlayRawAsset(
            string resourceSubPath, Vector3 worldPos, float scale, Vector3 rotEuler, float speed = 1.0f, Color? tint = null)
        {
            var asset = LoadEffekseerAsset(resourceSubPath);
            if (asset == null || !EffekseerSystem.IsValid) return new EffekseerHandle(-1);
            var h = EffekseerSystem.PlayEffect(asset, worldPos);
            h.SetScale(new Vector3(scale, scale, scale));
            h.SetRotation(Quaternion.Euler(rotEuler));
            h.speed = speed;
            if (tint.HasValue) h.SetAllColor(tint.Value);
            return h;
        }

        private GameObject CreateAccentLight(string goName, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return go;
        }
    }
}
