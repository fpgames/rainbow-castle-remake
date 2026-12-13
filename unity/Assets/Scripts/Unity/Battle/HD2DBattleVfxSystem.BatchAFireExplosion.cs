using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>
    /// 火焰和爆炸的坐标换算、光照和火星，以及一级火焰的弹道与命中演出。
    /// 设计稿只提供尺寸和锚点，火焰形状由动态网格与 HD2DLivingFire 生成。
    /// </summary>
    public sealed partial class HD2DBattleVfxSystem
    {
        private Shader _animeFireShader;

        private Material _afEmberMat;
        private Material _afSparkMat;

        private static readonly int AfModeId = Shader.PropertyToID("_Mode");
        private static readonly int AfTintId = Shader.PropertyToID("_Tint");
        private static readonly int AfSeedId = Shader.PropertyToID("_Seed");
        private static readonly int AfAlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int AfHdrId = Shader.PropertyToID("_Hdr");
        private static readonly int AfGlowId = Shader.PropertyToID("_Glow");
        private static readonly int AfSpeedId = Shader.PropertyToID("_Speed");
        private static readonly int AfP0Id = Shader.PropertyToID("_P0");
        private static readonly int AfP1Id = Shader.PropertyToID("_P1");
        private static readonly int AfP2Id = Shader.PropertyToID("_P2");

        private static readonly List<ParticleSystemVertexStream> AfParticleStreams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Normal,
            ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV,
        };

        // 定稿图取色（线性空间）
        private static readonly Vector4 AfWarmGlow = new Vector4(1.00f, 0.30f, 0.035f, 1f);
        private static readonly Vector4 AfGoldGlow = new Vector4(1.00f, 0.55f, 0.10f, 1f);
        private static readonly Color AfLightOrange = new Color(1.00f, 0.42f, 0.10f, 1f);
        private static readonly Color AfLightGold = new Color(1.00f, 0.72f, 0.34f, 1f);

        private sealed class AoeExplosionWaveState
        {
            public float StartTime;
            public int SlotCount;
            public readonly List<Vector3> TargetFeet = new List<Vector3>(8);
            public readonly List<Vector3> TargetCenters = new List<Vector3>(8);
        }

        private readonly Dictionary<string, AoeExplosionWaveState> _aoeBlastWaves =
            new Dictionary<string, AoeExplosionWaveState>(StringComparer.Ordinal);

        private struct AfEmberOpts
        {
            public float Delay, EmitDuration;
            public int Count;
            public ParticleSystemShapeType Shape;
            public float Radius, ConeAngle;
            public Vector3 ShapeRot, ShapeScale;
            public float SpeedMin, SpeedMax, SizeMin, SizeMax, LifeMin, LifeMax;
            public float Gravity, Noise, OrbitalY, UpVel, RadialVel, Dampen;
            public bool Stretched;
            public Color ColA, ColB;
        }

        // =====================================================================
        // 资源
        // =====================================================================

        private void EnsureBatchAFireExplosionResources()
        {
            EnsureUltimate3DResources();

            if (_animeFireShader == null)
            {
                Shader fallback = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                _animeFireShader = FindOrLoadShader("RainbowEngine/HD2DAnimeFire", "HD2DAnimeFire", fallback);
            }

            if (_afEmberMat == null && _animeFireShader != null)
            {
                _afEmberMat = AfMaterial("HD2D_AfEmber", 7f, (int)RenderQueue.Transparent + 44);
                _afEmberMat.SetVector(AfTintId, new Vector4(1.20f, 0.62f, 0.14f, 1f));
                _afEmberMat.SetFloat(AfHdrId, 0.35f);
                _afEmberMat.SetFloat(AfGlowId, 0.50f);
            }
            if (_afSparkMat == null && _animeFireShader != null)
            {
                _afSparkMat = AfMaterial("HD2D_AfSparkStreak", 7f, (int)RenderQueue.Transparent + 45);
                _afSparkMat.SetVector(AfTintId, new Vector4(1.25f, 0.70f, 0.18f, 1f));
                _afSparkMat.SetFloat(AfHdrId, 0.40f);
                _afSparkMat.SetFloat(AfGlowId, 0.25f);
            }
        }

        private void OnDestroy()
        {
            if (_afEmberMat != null) Destroy(_afEmberMat);
            if (_afSparkMat != null) Destroy(_afSparkMat);
            if (_lfColumnMesh != null) Destroy(_lfColumnMesh);
            if (_lfDomeMesh != null) Destroy(_lfDomeMesh);
        }

        private Material AfMaterial(string matName, float mode, int queue)
        {
            var mat = new Material(_animeFireShader) { name = matName, renderQueue = queue };
            mat.SetFloat(AfModeId, mode);
            return mat;
        }

        /// <summary>纯加色柔光晕（Mode 4）。返回材质，逐帧改 _Alpha 即可呼吸 / 衰减。</summary>
        private Material AfAddGlow(Transform parent, string name, Vector3 localPos, Quaternion rot, Vector3 scale,
            Vector4 tintLinear, float falloff, float coreBoost, int queue, List<Material> owned, out Transform tf)
        {
            var mat = AfMaterial("HD2D_AfGlow_" + name, 4f, queue);
            mat.SetVector(AfTintId, tintLinear);
            mat.SetVector(AfP0Id, new Vector4(falloff, coreBoost, 0f, 0f));
            mat.SetFloat(AfAlphaId, 0f);
            owned.Add(mat);
            tf = CreateQuadLayer(parent, name, mat, localPos, rot, scale);
            return mat;
        }

        /// <summary>
        /// 这些技能自己驱动舞台点光与角色边缘光；演出层不要再给每个目标叠通用的命中强光，
        /// 否则怪物正面会被照成一片白，盖掉定稿图里“角色原色 + 边缘暖光”的层次。
        /// </summary>
        public static bool SkillOwnsStageLighting(string vfxKey)
        {
            if (WeatherIndex(vfxKey) >= 0) return ActiveVfxPackId == PackBlender;
            switch (vfxKey)
            {
                case "fire_ball":
                case "fire_ring":
                case "fire_pillar":
                case "explosion_lv1":
                case "explosion":
                case "mega_explosion":
                    return true;
                default:
                    return false;
            }
        }

        // =====================================================================
        // 圆形余烬 / 细火星粒子
        // =====================================================================

        private static AfEmberOpts AfEmber(int count, float delay)
        {
            return new AfEmberOpts
            {
                Count = count, Delay = delay, EmitDuration = 0f,
                Shape = ParticleSystemShapeType.Sphere, Radius = 0.2f, ConeAngle = 25f,
                ShapeRot = Vector3.zero, ShapeScale = Vector3.one,
                SpeedMin = 1.0f, SpeedMax = 3.0f, SizeMin = 0.045f, SizeMax = 0.10f, LifeMin = 0.45f, LifeMax = 0.95f,
                Gravity = 0f, Noise = 0.35f, OrbitalY = 0f, UpVel = 0f, RadialVel = 0f, Dampen = 0.10f, Stretched = false,
                ColA = new Color(1.00f, 0.88f, 0.52f, 1f), ColB = new Color(1.00f, 0.46f, 0.10f, 1f),
            };
        }

        private ParticleSystem AfSpawnEmbers(Transform parent, string name, Vector3 localPos, AfEmberOpts o, float spd, float totalDur)
        {
            Material mat = o.Stretched ? _afSparkMat : _afEmberMat;
            if (mat == null || o.Count <= 0) return null;
            var ps = CreateConfiguredParticleSystem(parent, name, localPos, mat, out var psr);
            psr.SetActiveVertexStreams(AfParticleStreams);
            if (o.Stretched)
            {
                psr.renderMode = ParticleSystemRenderMode.Stretch;
                psr.lengthScale = 2.4f;
                psr.velocityScale = 0.045f;
            }
            var m = ps.main;
            m.duration = Mathf.Max(0.1f, totalDur);
            m.loop = false;
            m.startLifetime = new ParticleSystem.MinMaxCurve(o.LifeMin / spd, o.LifeMax / spd);
            m.startSpeed = new ParticleSystem.MinMaxCurve(o.SpeedMin * spd, o.SpeedMax * spd);
            m.startSize = new ParticleSystem.MinMaxCurve(o.SizeMin, o.SizeMax);
            m.gravityModifier = o.Gravity * spd * spd;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startColor = new ParticleSystem.MinMaxGradient(o.ColA, o.ColB);
            m.maxParticles = Mathf.Max(64, o.Count * 2);

            var em = ps.emission;
            em.rateOverTime = 0f;
            if (o.EmitDuration > 0.001f)
            {
                int cycles = Mathf.Clamp(Mathf.RoundToInt(o.EmitDuration * 30f), 2, 40);
                short per = (short)Mathf.Max(1, Mathf.RoundToInt((float)o.Count / cycles));
                em.SetBursts(new[] { new ParticleSystem.Burst(o.Delay, per, per, cycles, o.EmitDuration / cycles) });
            }
            else
            {
                em.SetBursts(new[] { new ParticleSystem.Burst(o.Delay, (short)o.Count) });
            }

            var sh = ps.shape;
            sh.shapeType = o.Shape;
            sh.radius = o.Radius;
            sh.angle = o.ConeAngle;
            sh.rotation = o.ShapeRot;
            sh.scale = o.ShapeScale;
            if (o.Shape == ParticleSystemShapeType.Circle || o.Shape == ParticleSystemShapeType.Donut)
                sh.radiusThickness = 1f;

            if (Mathf.Abs(o.OrbitalY) > 0.01f || Mathf.Abs(o.UpVel) > 0.01f || Mathf.Abs(o.RadialVel) > 0.01f)
            {
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                vel.x = new ParticleSystem.MinMaxCurve(0f);
                vel.y = new ParticleSystem.MinMaxCurve(o.UpVel * spd);
                vel.z = new ParticleSystem.MinMaxCurve(0f);
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(o.OrbitalY * spd);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
                vel.radial = new ParticleSystem.MinMaxCurve(o.RadialVel * spd);
            }
            if (o.Dampen > 0.001f)
            {
                var lim = ps.limitVelocityOverLifetime;
                lim.enabled = true;
                lim.dampen = o.Dampen;
                lim.limit = 0.6f;
            }
            if (o.Noise > 0.001f)
            {
                var ns = ps.noise;
                ns.enabled = true;
                ns.strength = o.Noise;
                ns.frequency = 1.3f;
                ns.scrollSpeed = 0.7f;
            }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(1f, 0.82f, 0.58f), 0.55f),
                    new GradientColorKey(new Color(1f, 0.50f, 0.26f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.08f),
                    new GradientAlphaKey(0.92f, 0.62f),
                    new GradientAlphaKey(0f, 1f),
                });
            col.color = grad;

            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f), new Keyframe(0.12f, 1f), new Keyframe(1f, 0.30f)));

            ps.Play();
            return ps;
        }

        // =====================================================================
        // 设计稿（1344 × 756）到舞台的尺寸换算
        private const float AfRefH = 756f;
        private static readonly Vector2[] AfEx1RefFeet = { new Vector2(223.8f, 445.7f), new Vector2(353.3f, 464.4f), new Vector2(487.2f, 429.6f), new Vector2(618f, 492.6f) };
        private static readonly Vector2[] AfEx2RefFeet = { new Vector2(255.4f, 480.4f), new Vector2(444.9f, 447.7f), new Vector2(591.8f, 490.1f) };
        private static readonly Vector2[] AfMxRefFeet = { new Vector2(216.9f, 481.4f), new Vector2(410.9f, 448.2f), new Vector2(557.8f, 490.1f) };

        private sealed class AfProjector
        {
            public Vector2 AnchorScreen, AnchorRef;
            public float K;
            public Vector3 Foot;
            public Vector3 Fwd, Right;
            public Vector3 CamPos, CF, CR, CU;
            public float TanX, TanY, W, H;
            public bool Ortho;
            public float OrthoH;

            /// <summary>定稿图像素 → 承载面（离锚点 plane 远的竖直立面；射到地面以下时落在立面前方的地面上）上的世界坐标。</summary>
            public Vector3 Unproject(Vector2 refPx, float plane)
            {
                float sx = AnchorScreen.x + (refPx.x - AnchorRef.x) * K;
                float sy = AnchorScreen.y - (refPx.y - AnchorRef.y) * K;
                float nx = sx / W * 2f - 1f, ny = sy / H * 2f - 1f;
                Vector3 o = CamPos, dir;
                if (Ortho)
                {
                    o = CamPos + CR * (nx * OrthoH * W / H) + CU * (ny * OrthoH);
                    dir = CF;
                }
                else
                {
                    dir = CF + CR * (nx * TanX) + CU * (ny * TanY);
                }
                Vector3 p0 = Foot + Fwd * plane;
                float dn = Vector3.Dot(dir, Fwd);
                Vector3 hit = dn > 1e-4f ? o + dir * (Vector3.Dot(p0 - o, Fwd) / dn) : o + dir * 10f;
                float g = Foot.y + 0.012f;
                if (hit.y < g && dir.y < -1e-4f) hit = o + dir * ((g - o.y) / dir.y);
                return hit;
            }

        }

        private static AfProjector AfMakeProjector(Vector3 anchorWorld, Vector2 anchorRef, Vector3 footWorld)
        {
            Camera cam = Camera.main;
            if (cam == null) return null;
            Vector3 s = cam.WorldToScreenPoint(anchorWorld);
            Vector3 f = cam.transform.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            f.Normalize();
            return new AfProjector
            {
                AnchorScreen = new Vector2(s.x, s.y),
                AnchorRef = anchorRef,
                K = cam.pixelHeight / AfRefH,
                Foot = footWorld,
                Fwd = f,
                Right = Vector3.Cross(Vector3.up, f).normalized,
                CamPos = cam.transform.position,
                CF = cam.transform.forward,
                CR = cam.transform.right,
                CU = cam.transform.up,
                TanY = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad),
                TanX = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect,
                W = Mathf.Max(1f, cam.pixelWidth),
                H = Mathf.Max(1f, cam.pixelHeight),
                Ortho = cam.orthographic,
                OrthoH = cam.orthographicSize,
            };
        }

        /// <summary>
        /// 定稿图里各目标“特效脚点”（= 定稿图血条位置 + 实机里同一只怪的脚点相对血条的偏移，飞行怪的脚点偏高）
        /// → 用实机脚点估算其在定稿图里的位置，选取最近的设计锚点。
        /// </summary>
        private static int AfPickNearestRefFoot(Vector3 footWorld, Vector2[] refFeet)
        {
            Camera cam = Camera.main;
            if (cam == null || refFeet == null || refFeet.Length == 0) return 0;
            Vector3 s = cam.WorldToScreenPoint(footWorld);
            float k = cam.pixelHeight / AfRefH;
            var approx = new Vector2(s.x / k + 10f, (cam.pixelHeight - s.y) / k + 3f);
            int best = 0;
            float bd = float.MaxValue;
            for (int i = 0; i < refFeet.Length; i++)
            {
                float d = (refFeet[i] - approx).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        private static float AfEaseOut3(float u)
        {
            u = Mathf.Clamp01(u);
            return 1f - (1f - u) * (1f - u) * (1f - u);
        }

        // =====================================================================
        // 通用小工具
        // =====================================================================

        private Vector3 ResolveFireCasterStaffOriginWorldPos(
            HD2DBattleStage stage, Vector3 targetCenterWorldPos, bool reverseDirection, float scl)
        {
            float sideSign = reverseDirection ? -1f : 1f;
            Vector3 staffOffset = new Vector3(sideSign * 0.04f, 0.48f, -0.10f);

            if (TryGetActiveCasterCenter(out Vector3 trackedCenter, 3.0f))
            {
                if (Mathf.Abs(trackedCenter.x - targetCenterWorldPos.x) > 1.2f)
                    return trackedCenter + staffOffset;
            }

            if (stage != null)
            {
                var list = reverseDirection ? stage.EnemyViews : stage.HeroViews;
                if (list != null && list.Count > 0)
                {
                    HD2DBattleActorView chosen = (!reverseDirection && list.Count > 1 && list[1] != null) ? list[1] : list[0];
                    if (chosen != null) return chosen.CenterWorldPos + staffOffset;
                }
            }

            return targetCenterWorldPos + new Vector3(sideSign * 6.8f * scl, 0.35f * scl, -0.10f);
        }

        private AoeExplosionWaveState RegisterAoeBlastTarget(
            string key, Vector3 footWorldPos, Vector3 centerWorldPos, float windowSec, out int slotIndex, out bool isFirstInWave)
        {
            float now = Time.time;
            if (!_aoeBlastWaves.TryGetValue(key, out var st) || now - st.StartTime > windowSec)
            {
                st = new AoeExplosionWaveState { StartTime = now, SlotCount = 0 };
                _aoeBlastWaves[key] = st;
            }
            slotIndex = st.SlotCount++;
            isFirstInWave = (slotIndex == 0);
            st.TargetFeet.Add(footWorldPos);
            st.TargetCenters.Add(centerWorldPos);
            return st;
        }

        private static Vector3 AfWaveCentroid(AoeExplosionWaveState wave, bool feet)
        {
            var list = feet ? wave.TargetFeet : wave.TargetCenters;
            if (list.Count == 0) return Vector3.zero;
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < list.Count; i++) sum += list[i];
            return sum / list.Count;
        }

        private static void AfDestroy(HD2DBattleStage stage, GameObject root, List<Material> owned, bool clearLights)
        {
            if (clearLights && stage != null)
            {
                stage.ClearDynamicVfxLight(0);
                stage.ClearDynamicVfxLight(1);
            }
            for (int i = 0; i < owned.Count; i++) if (owned[i] != null) Destroy(owned[i]);
            if (root != null) Destroy(root);
        }

        /// <summary>
        /// 竖直立面朝向（只跟随镜头水平转角）。垫在角色身后的柔光必须用它：
        /// 完全朝向镜头的片子因为镜头俯视会向前倾，下半截探到角色身前，把角色洗成一片白。
        /// </summary>
        private static Quaternion AfUpright()
        {
            Camera cam = Camera.main;
            return Quaternion.Euler(0f, cam != null ? cam.transform.eulerAngles.y : 0f, 0f);
        }

        /// <summary>快起慢落的包络：u∈[0,1]，attack 之前升到 1，之后按 pow 衰减。</summary>
        private static float AfPunch(float u, float attack, float decayPow)
        {
            if (u <= 0f || u >= 1f) return 0f;
            float a = Mathf.Clamp01(u / Mathf.Max(0.0001f, attack));
            float d = Mathf.Pow(1f - Mathf.Clamp01((u - attack) / Mathf.Max(0.0001f, 1f - attack)), decayPow);
            return a * d;
        }

        // =====================================================================
        // 01. 一级火焰 fire_ball —— 纤细金弧弹道 → 爆点四瓣月牙火花 + 星芒
        //     0.86s，命中 0.24s
        // =====================================================================
        private IEnumerator PlayFlagshipFireBall3DRoutine(
            Vector3 footWorldPos, Vector3 centerWorldPos, bool reverseDirection,
            float scaleMultiplier, float speedScale, float targetWorldHeight)
        {
            EnsureBatchAFireExplosionResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float scl = Mathf.Clamp(scaleMultiplier * ComputeTargetFitMultiplier(targetWorldHeight, 1.15f, 0.30f, 0.85f, 1.15f), 0.80f, 1.18f);
            float totalDur = 0.86f / spd;
            float launchAt = 0.03f / spd;
            float hitAt = 0.24f / spd;

            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            var root = new GameObject("BattleVFX_BatchA_FireBallLv1");
            root.transform.SetParent(transform, false);
            root.transform.position = footWorldPos;
            var owned = new List<Material>(16);

            Quaternion camFacing = GetCameraFacingRotation(centerWorldPos);
            Vector3 impact = new Vector3(0f, Mathf.Max(0.46f, centerWorldPos.y - footWorldPos.y), 0f);
            Vector3 staffWorld = ResolveFireCasterStaffOriginWorldPos(stage, centerWorldPos, reverseDirection, scl);
            Vector3 staff = root.transform.InverseTransformPoint(staffWorld);
            staff.z = -0.12f;
            Vector3 impactFront = impact + new Vector3(0f, 0.18f * scl, -0.14f);
            float horizDist = Mathf.Abs(impactFront.x - staff.x);
            Vector3 arcCtrl = Vector3.Lerp(staff, impactFront, 0.56f)
                + new Vector3(0f, Mathf.Clamp(horizDist * 0.24f, 1.2f, 2.0f), 0f);

            Vector3 EvalArc(float t)
            {
                float omt = 1f - t;
                return omt * omt * staff + 2f * omt * t * arcCtrl + t * t * impactFront;
            }

            // ---- 弹道：细金芯线 + 橙色柔边（定稿图里是一根很细的金弧，不是粗光带） ----
            const int arcSegs = 48;
            var arcPts = new Vector3[arcSegs];
            LineRenderer BuildArc(string name, float w0, float w1, int queue)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root.transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.alignment = LineAlignment.View;
                lr.textureMode = LineTextureMode.Stretch;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.numCapVertices = 3;
                lr.positionCount = 0;
                lr.widthCurve = new AnimationCurve(
                    new Keyframe(0f, w0 * scl), new Keyframe(0.55f, Mathf.Lerp(w0, w1, 0.5f) * scl), new Keyframe(1f, w1 * scl));
                // 横截面用一条窄金线和连续衰减的橙晕，弧线长度变化时不拉伸纹理。
                var mat = LfMaterial("Lf_FireTrail", 6f, queue, spd, owned);
                mat.SetVector(AfP0Id, new Vector4(0f, 0f, 0f, 2f));
                lr.sharedMaterial = mat;
                return lr;
            }
            // 定稿图里光带的宽度 = 24 个定稿图像素（含两侧辉光）
            Camera cam = Camera.main;
            Vector3 impactW = root.transform.TransformPoint(impactFront);
            float px1 = cam == null ? 0.006f * scl
                : 2f * Mathf.Max(0.5f, cam.WorldToScreenPoint(impactW).z) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * scl / AfRefH;
            float trailW = cam != null ? 24f * px1 / scl : 0.22f;
            var arcCore = BuildArc("ArcGold", trailW * 0.78f, trailW, (int)RenderQueue.Transparent + 37);

            // 弹头：小柔光
            var headGlowMat = AfAddGlow(root.transform, "HeadGlow", staff, camFacing, Vector3.one * (0.60f * scl),
                AfGoldGlow, 2.2f, 1.2f, (int)RenderQueue.Transparent + 38, owned, out var headGlowTf);
            var staffGlowMat = AfAddGlow(root.transform, "StaffGlint", staff, camFacing, Vector3.one * (0.50f * scl),
                AfGoldGlow, 2.6f, 1.6f, (int)RenderQueue.Transparent + 38, owned, out _);

            // ---- 爆点光影：贴地暖光池 + 身后柔光 ----
            var groundGlowMat = AfAddGlow(root.transform, "GroundPool", new Vector3(0f, 0.04f, 0f), Quaternion.Euler(90f, 0f, 0f),
                Vector3.one * (4.1f * scl), AfWarmGlow, 1.7f, 0.2f, (int)RenderQueue.Transparent + 19, owned, out _);
            var backGlowMat = AfAddGlow(root.transform, "BackGlow", impact + new Vector3(0f, 0f, 0.20f), AfUpright(),
                Vector3.one * (2.2f * scl), AfWarmGlow, 2.0f, 0.4f, (int)RenderQueue.Transparent + 24, owned, out _);

            // 命中点同时驱动四道独立的月牙火刃、火舌和光针。
            var meshes = new List<Mesh>(6);
            var crescents = new List<LfRibbon>(4);
            var crescentMats = new List<Material>(4);
            // 定稿图里四道月牙相对爆心的方位（度，屏幕坐标 y 向上）、半径、弧长
            float[] cAng = { 158f, 74f, 224f, 331f };
            float[] cRad = { 73f, 84f, 68f, 62f };
            float[] crescentRoll = { 44f, 57f, 46f, 61f };
            float[] crescentLag = { 0.016f, 0.055f, 0f, 0.032f };
            int[] shed = new int[4];
            LfRibbon[] wraps = null;
            Vector3 axis = root.transform.TransformPoint(impact);
            var actor = LfFindActor(stage, footWorldPos);
            float wrapRadius = actor != null ? Mathf.Clamp(0.52f * actor.BillboardWidth, 28f * px1, 47f * px1) : 35f * px1;
            LfFlames burst = null;
            LfFlames flecks = null;
            var needle = LfMaterial("Lf_FirePin", 6f, (int)RenderQueue.Transparent + 42, spd, owned);
            needle.SetVector(AfTintId, new Vector4(1.13f, 0.65f, 0.25f, 1f));
            needle.SetVector(AfP0Id, new Vector4(6.3f, 1.38f, 1.68f, 1f));
            needle.SetFloat(AfAlphaId, 0f);
            CreateQuadLayer(root.transform, "FirePin", needle, impactFront, camFacing, new Vector3(394f, 156f, 1f) * px1);
            if (cam != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    var m = LfMaterial("Lf_Crescent" + i, 1f, (int)RenderQueue.Transparent + 36, spd, owned);
                    m.SetVector(AfP0Id, new Vector4(6.0f, 2.6f, 0.85f, 2.4f));
                    m.SetVector(AfP2Id, new Vector4(1.0f, 0.72f, 0f, 0.10f));
                    m.SetVector(LfP3Id, new Vector4(3f, 0f, 0f, 0f));
                    m.SetFloat(AfAlphaId, 0f);
                    crescentMats.Add(m);
                    var rb = LfAddRibbon(root.transform, "Crescent" + i, 40, null, m);
                    crescents.Add(rb);
                    meshes.Add(rb.Mesh);
                }
                var burstMat = LfMaterial("Lf_FireBallBurst", 3f, (int)RenderQueue.Transparent + 37, spd, owned);
                burstMat.SetVector(AfP0Id, new Vector4(0.35f, 1.5f, 1.0f, 0.55f));
                wraps = LfCreateWrap(root.transform, "FireCurl", 32, spd, owned, meshes);
                burst = LfAddFlames(root.transform, "FireBallBurst", burstMat, 48);
                burst.Drag = 3.7f;
                burst.Buoy = 216f * px1;
                meshes.Add(burst.Mesh);
                flecks = LfCinders(root.transform, 72, spd, owned, meshes);
                flecks.Drag = 2.1f;
                flecks.Buoy = -px1 * 310f;
            }

            // 少量圆形余烬 + 向上 / 向后飞的细火星
            var em = AfEmber(19, hitAt);
            em.Radius = 0.16f * scl; em.SpeedMin = 1.0f * scl; em.SpeedMax = 3.0f * scl; em.Gravity = 0.45f;
            em.LifeMin = 0.40f; em.LifeMax = 0.80f; em.SizeMin = 0.035f * scl; em.SizeMax = 0.075f * scl;
            AfSpawnEmbers(root.transform, "PS_Lv1Embers", impact, em, spd, totalDur);
            var sk = AfEmber(20, hitAt);
            sk.Stretched = true; sk.Radius = 0.1f * scl; sk.SpeedMin = 3.0f * scl; sk.SpeedMax = 7.0f * scl; sk.Gravity = 0.9f;
            sk.LifeMin = 0.20f; sk.LifeMax = 0.38f; sk.SizeMin = 0.022f * scl; sk.SizeMax = 0.038f * scl; sk.Noise = 0f;
            AfSpawnEmbers(root.transform, "PS_Lv1Sparks", impact, sk, spd, totalDur);
            var trail = AfEmber(32, launchAt);
            trail.EmitDuration = Mathf.Max(0.05f, hitAt - launchAt);
            trail.Radius = 0.04f; trail.SpeedMin = 0.1f; trail.SpeedMax = 0.4f; trail.Gravity = 0.25f;
            trail.SizeMin = 0.022f * scl; trail.SizeMax = 0.045f * scl; trail.LifeMin = 0.22f; trail.LifeMax = 0.45f;
            var trailPs = AfSpawnEmbers(headGlowTf, "PS_Lv1TrailEmbers", Vector3.zero, trail, spd, totalDur);

            float elapsed = 0f;
            bool impacted = false;
            while (elapsed < totalDur)
            {
                elapsed += Time.deltaTime;

                float su = (elapsed - launchAt * 0.3f) / (0.20f / spd);
                staffGlowMat.SetFloat(AfAlphaId, AfPunch(su, 0.25f, 1.6f) * 0.75f);

                if (elapsed >= launchAt)
                {
                    float headU = Mathf.Clamp01((elapsed - launchAt) / Mathf.Max(0.001f, hitAt - launchAt));
                    float headT = Mathf.Pow(headU, 1.15f);
                    float tailDelay = hitAt + 0.095f / spd;
                    float tailT = elapsed < tailDelay ? 0f : Mathf.Pow(Mathf.Clamp01((elapsed - tailDelay) / (0.20f / spd)), 1.3f);
                    float arcAlpha = elapsed < hitAt ? SmoothStep01(0f, 0.10f, headU) : 1f - SmoothStep01(0.17f / spd, 0.31f / spd, elapsed - hitAt);
                    if (arcAlpha > 0.01f && headT > tailT + 0.02f)
                    {
                        for (int i = 0; i < arcSegs; i++)
                            arcPts[i] = EvalArc(Mathf.Lerp(tailT, headT, (float)i / (arcSegs - 1)));
                        arcCore.positionCount = arcSegs; arcCore.SetPositions(arcPts);
                        arcCore.sharedMaterial.SetFloat(AfAlphaId, arcAlpha);
                    }
                    else
                    {
                        arcCore.positionCount = 0;
                    }

                    if (elapsed < hitAt)
                    {
                        Vector3 hp = EvalArc(headT);
                        headGlowTf.localPosition = hp;
                        headGlowMat.SetFloat(AfAlphaId, 0.70f);
                        if (stage != null)
                            stage.SetDynamicVfxLight(0, root.transform.TransformPoint(hp) + new Vector3(0f, 0f, -0.4f),
                                AfLightGold, Mathf.Lerp(1.2f, 2.2f, headU), 5.5f * scl, 0.12f);
                    }
                }

                if (elapsed >= hitAt)
                {
                    bool firstHit = !impacted;
                    if (firstHit)
                    {
                        impacted = true;
                        headGlowMat.SetFloat(AfAlphaId, 0f);
                        if (trailPs != null) trailPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                        if (stage != null)
                        {
                            stage.TriggerCameraShake(0.05f, 0.10f / spd);
                            stage.PulseVfxRimAround(centerWorldPos, AfLightOrange, 3.0f * scl, 0.40f / spd, 1.15f);
                        }
                    }
                    float pu = Mathf.Clamp01((elapsed - hitAt) / Mathf.Max(0.001f, totalDur - hitAt));
                    backGlowMat.SetFloat(AfAlphaId, AfPunch(pu, 0.17f, 1.35f) * 0.42f);
                    groundGlowMat.SetFloat(AfAlphaId, AfPunch(pu, 0.14f, 1.5f) * 0.74f);
                    float st = (elapsed - hitAt) * spd;
                    float pulse = SmoothStep01(0f, 0.025f, st) * (1f - SmoothStep01(0.17f, 0.345f, st));
                    needle.SetFloat(AfAlphaId, pulse * 0.97f);
                    if (cam != null && burst != null)
                    {
                        Vector3 cr = cam.transform.right, cu = cam.transform.up;
                        Vector3 ray = cam.orthographic ? cam.transform.forward : (impactW - cam.transform.position).normalized;
                        // 命中只触发一次。较慢的火团缠住身体，先行的亮屑射出爆心。
                        if (firstHit)
                        {
                            for (int n = 0; n < 14; n++)
                            {
                                float ang = n / 14f * Mathf.PI * 2f + LfRand(-0.12f, 0.12f);
                                Vector3 dir = LfCamDir(cam, ang, LfRand(-0.2f, 0.2f));
                                Vector3 pos = impactW - ray * (0.18f * scl);
                                LfEmit(flecks, pos, dir * (LfRand(326f, 655f) * px1), LfRand(24f, 43f) * px1, 0.34f,
                                    LfRand(0.29f, 0.50f), 1f, 1f);
                                float len = LfRand(24f, 39f) * px1;
                                LfEmit(burst, pos + dir * (4f * px1), dir * (len * LfRand(2.9f, 4.6f)), len, LfRand(0.47f, 0.77f),
                                    LfRand(0.26f, 0.40f), LfRand(0.86f, 0.96f), 1f);
                            }
                        }
                        for (int i = 0; i < crescents.Count; i++)
                        {
                            float age = st - crescentLag[i];
                            if (age < 0f) continue;
                            float grow = AfEaseOut3(age / 0.15f);
                            float follow = SmoothStep01(0.12f, 0.48f, age);
                            float rad = cRad[i] * px1 * (0.18f + grow * 0.82f + 0.16f * follow);
                            float angle = (cAng[i] + crescentRoll[i] * (1f - grow) - 34f * follow) * Mathf.Deg2Rad;
                            Vector3 radial = cr * Mathf.Cos(angle) + cu * Mathf.Sin(angle);
                            Vector3 tangent = cu * Mathf.Cos(angle) - cr * Mathf.Sin(angle);
                            // 根部由爆心沿身体表面绕出，收梢时弯回另一侧，尖端比根部晚半拍。
                            Vector3 Curl(float u)
                            {
                                float z = 1f - u;
                                float x = 3f*u*z*(1.04f*z + 1.54f*u) + (0.58f - 0.14f * follow)*u*u*u;
                                float y = 3f*u*z*(0.50f*z - 0.58f*u) - (0.32f - 0.29f * follow)*u*u*u;
                                y += u * (0.14f * Mathf.Sin(age * 12f + u * 2.7f) + 0.32f * (1f - grow));
                                float depth = Mathf.Sin(u * 4.1f - age * 5.1f) * (i < 2 ? 0.58f : -0.41f);
                                return impactW + (radial*x + tangent*y) * rad + ray * ((depth * grow - 0.075f) * scl);
                            }
                            float head = AfEaseOut3(age / 0.16f);
                            float erase = SmoothStep01(0.22f, 0.53f, age);
                            LfUpdateRibbon(crescents[i], Curl,
                                u => px1 * (34f + 10f * grow) * (0.065f + (1.72f - 0.51f * u) * Mathf.Sin(u * Mathf.PI) * u),
                                impactW, cam, float.NegativeInfinity, 1f, true);
                            crescentMats[i].SetVector(AfP1Id, new Vector4(head, erase, 0.15f, 0f));
                            crescentMats[i].SetFloat(AfAlphaId, SmoothStep01(0f, 0.032f, age) * (1f - SmoothStep01(0.39f, 0.54f, age)));
                            // 火星沿当时的切线脱离，不跟随下一帧的火刃转动。
                            while (shed[i] < 8 && age >= 0.048f + shed[i] * 0.04f)
                            {
                                int j = shed[i]++;
                                float u = Mathf.Min(head, 0.52f + 0.34f * Mathf.Repeat(j * 0.618f + i * 0.39f, 1f));
                                Vector3 tip = Curl(u);
                                Vector3 dir = (Curl(u + 0.035f) - Curl(u - 0.035f)).normalized;
                                Vector3 vel = (dir * (155f + 17f * j) + radial * (175f - 12f * j)) * px1;
                                LfEmit(flecks, tip, vel, (26f - 1.1f * j) * px1, 0.55f, 0.21f + 0.018f * (j % 3), 1f, 1f);
                                if ((j & 1) == 0)
                                    LfEmit(burst, tip, vel * 0.54f, (23f - j) * px1, 0.49f, 0.18f, 0.94f, 1f);
                            }
                        }
                        // 余焰从爆心下方斜卷到近侧，沿怪物轮廓收尖。最后一截随火星烧尽。
                        for (int j = 0; j < wraps.Length; j++)
                        {
                            float age = st - 0.035f - j * 0.053f;
                            if (age <= 0f) continue;
                            float head = AfEaseOut3(age / 0.22f);
                            float erase = SmoothStep01(0.21f, 0.50f, age);
                            float alpha = SmoothStep01(0f, 0.095f, age) * (1f - SmoothStep01(0.30f, 0.52f, age));
                            float phase = -1.75f + 7.6f * age + j * Mathf.PI;
                            LfUpdateRibbon(wraps[j], u =>
                            {
                                float angle = phase + u * 3.68f;
                                float radius = wrapRadius * (0.52f + 0.46f * head + 0.11f * Mathf.Sin(angle + age * 7f));
                                float rise = (-39f + 53f * u + 39f * age + 6f * Mathf.Sin(angle * 1.9f)) * px1;
                                return axis + radius * (cr * Mathf.Cos(angle) - ray * Mathf.Sin(angle)) + cu * rise;
                            }, u => px1 * (3f + (30f - j * 6f) * Mathf.Sin(u * Mathf.PI)), axis, cam);
                            LfSetWrap(wraps[j], head, erase, alpha);
                        }
                        float fade = 1f - SmoothStep01(0.48f, 0.61f, st);
                        LfUpdateFlames(burst, Time.deltaTime * spd, cam, 0.93f * fade);
                        LfUpdateFlames(flecks, Time.deltaTime * spd, cam, fade);
                    }
                    if (stage != null)
                    {
                        float lEnv = Mathf.Pow(1f - SmoothStep01(0.05f, 0.85f, pu), 1.4f);
                        stage.SetDynamicVfxLight(0, centerWorldPos + new Vector3(0f, 0.3f, -0.55f),
                            Color.Lerp(AfLightGold, AfLightOrange, SmoothStep01(0.1f, 0.5f, pu)), 2.55f * lEnv, 6.5f * scl, 0.14f);
                    }
                }

                yield return null;
            }

            if (stage != null) stage.ClearDynamicVfxLight(0);
            LfDestroyMeshes(meshes);
            AfDestroy(stage, root, owned, false);
        }

    }
}
