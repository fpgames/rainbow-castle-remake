using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>
    /// Batch A 活火：二级火焰龙卷、一 / 二 / 三级爆炸（结构说明见 BatchALivingFire.cs）。
    /// </summary>
    public sealed partial class HD2DBattleVfxSystem
    {
        // =====================================================================
        // 通用小件
        // =====================================================================

        /// <summary>贴地 / 水平的火环片（Mode 2）。inner = 盘内熔岩强度（0 = 只有外沿亮环）。</summary>
        private Material LfAddRing(Transform root, string name, Vector3 worldCenter, float radius, int queue, float spd, List<Material> owned,
            float rimW, float inner, float lick, float heat, float glow, float hotCenter = 0f, bool cracks = false, float depthScale = 1f)
        {
            var mat = LfMaterial("Lf_" + name, 2f, queue, spd, owned);
            mat.SetVector(AfP0Id, new Vector4(0.86f, rimW, inner, lick));
            mat.SetVector(AfP1Id, new Vector4(0f, 0f, 1.4f, 0f));
            mat.SetVector(AfP2Id, new Vector4(heat, glow, hotCenter, cracks ? 1f : 0f));
            mat.SetFloat(AfAlphaId, 0f);
            var tf = CreateQuadLayer(root, name, mat, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(1f, depthScale, 1f) * (radius * 2f / 0.86f));
            tf.position = worldCenter;
            return mat;
        }

        private Mesh _lfDomeMesh;

        /// <summary>半球网格：uv.x = 经度 0..1，uv.y = 纬度 0（赤道）..1（顶），法线朝外。</summary>
        private Mesh LfDomeMesh()
        {
            if (_lfDomeMesh != null) return _lfDomeMesh;
            const int lon = 40, lat = 16;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector4>();
            var tri = new List<int>();
            for (int j = 0; j <= lat; j++)
            {
                float b = (float)j / lat * Mathf.PI * 0.5f;
                for (int i = 0; i <= lon; i++)
                {
                    float a = (float)i / lon * Mathf.PI * 2f;
                    var d = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
                    v.Add(d);
                    n.Add(d);
                    uv.Add(new Vector4((float)i / lon, (float)j / lat, 0f, 0f));
                }
            }
            for (int j = 0; j < lat; j++)
            {
                for (int i = 0; i < lon; i++)
                {
                    int a0 = j * (lon + 1) + i, a1 = a0 + 1, b0 = a0 + lon + 1, b1 = b0 + 1;
                    tri.Add(a0); tri.Add(b0); tri.Add(a1);
                    tri.Add(a1); tri.Add(b0); tri.Add(b1);
                }
            }
            _lfDomeMesh = new Mesh { name = "LfDome" };
            _lfDomeMesh.SetVertices(v);
            _lfDomeMesh.SetNormals(n);
            _lfDomeMesh.SetUVs(0, uv);
            _lfDomeMesh.SetColors(v.ConvertAll(_ => Color.white));
            _lfDomeMesh.SetTriangles(tri, 0);
            _lfDomeMesh.RecalculateBounds();
            return _lfDomeMesh;
        }

        private static Vector3 LfCamDir(Camera cam, float angleRad, float depth = 0f)
        {
            return cam.transform.right * Mathf.Cos(angleRad) + cam.transform.up * Mathf.Sin(angleRad) + cam.transform.forward * depth;
        }

        // =====================================================================
        // 02. 二级火焰 fire_ring —— 贴地亮环点燃 → 两股主火带与金色星轨绕目标卷成上宽下窄的火焰龙卷 → 甩散燃尽
        //     1.16s，命中 0.26s
        // =====================================================================
        private IEnumerator PlayLivingFireTornadoRoutine(
            Vector3 footWorldPos, Vector3 centerWorldPos, float scaleMultiplier, float speedScale)
        {
            EnsureBatchAFireExplosionResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float scl = Mathf.Clamp(scaleMultiplier, 0.85f, 1.2f);
            const float total = 1.16f, hit = 0.26f;
            float totalDur = total / spd, hitAt = hit / spd;
            Camera cam = Camera.main;
            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            footWorldPos = LfBlastFloor(stage, footWorldPos);
            var root = new GameObject("BattleVFX_BatchA_FireTornadoLv2");
            root.transform.SetParent(transform, false);
            root.transform.position = footWorldPos;
            var owned = new List<Material>(24);
            var meshes = new List<Mesh>(16);
            if (cam == null) { Destroy(root); yield break; }

            Vector2 refFoot = new Vector2(258.9f, 474f);
            var pj = AfMakeProjector(footWorldPos, refFoot, footWorldPos);
            var u = LfScaleOf(pj, refFoot, 0f);
            Vector3 fwd = pj.Fwd, right = pj.Right;
            Vector3 axis = footWorldPos;
            float px = u.H * scl;
            float rBot = 42f * px, rTop = 112f * px, height = 249f * u.V * scl;
            float ringR = 118f * px;

            var groundGlowMat = AfAddGlow(root.transform, "GroundPool", new Vector3(0f, 0.035f, 0f), Quaternion.Euler(90f, 0f, 0f),
                Vector3.one * (ringR * 3.0f), AfWarmGlow, 1.6f, 0.2f, (int)RenderQueue.Transparent + 19, owned, out _);
            var ringMat = LfAddRing(root.transform, "GroundRing", footWorldPos + Vector3.up * 0.018f, ringR, (int)RenderQueue.Transparent + 22, spd, owned,
                0.024f, 0.39f, 0.90f, 0.89f, 1.20f, depthScale: 0.73f);
            ringMat.SetVector(LfP3Id, new Vector4(1f, 0f, 0f, 0f));
            var funnelLight = AfAddGlow(root.transform, "FunnelLight", Vector3.up * (height * 0.46f) + fwd * 0.18f,
                AfUpright(), new Vector3(rTop * 3.1f, height * 1.38f, 1f),
                new Vector4(1f, 0.088f, 0.014f, 1f), 1.8f, 0.20f, (int)RenderQueue.Transparent + 25, owned, out _);

            // 火丝：每股是一段螺旋，半径随高度从 rBot 张到 rTop（漏斗）
            // 两条主带、两缕轻薄的伴流和一条反向流动的金色粒子轨迹。
            const int strands = 5;
            var rib = new LfRibbon[strands];
            var ribB = new Material[strands];
            var ribF = new Material[strands];
            float[] h0 = { 0.015f, 0.055f, 0.06f, 0.38f, 0.035f };
            float[] h1 = { 1.02f, 0.95f, 0.92f, 1.06f, 0.71f };
            float[] turn = { -1.64f, -1.51f, -1.33f, -1.08f, -1.40f };
            float[] ph0 = { 0.2f, 2.68f, 0.49f, 4.6f, 0.9f };
            float[] wid = { 69f * px, 45f * px, 16f * px, 20f * px, 12f * px };
            float[] rs = { 1f, 0.89f, 1.08f, 1.02f, 1.26f };
            float[] delay = { 0f, 0.034f, 0.052f, 0.085f, 0.025f };
            for (int k = 0; k < strands; k++)
            {
                ribB[k] = LfMaterial("Lf_TornadoB" + k, 1f, (int)RenderQueue.Transparent + 30, spd, owned);
                ribF[k] = LfMaterial("Lf_TornadoF" + k, 1f, (int)RenderQueue.Transparent + 35, spd, owned);
                float len = (h1[k] - h0[k]) * height * 2.6f / wid[k];
                float heat = k == 0 ? 1.05f : k == 1 ? 0.91f : 0.75f;
                foreach (var m in new[] { ribB[k], ribF[k] })
                {
                    m.SetVector(AfP0Id, new Vector4(len, 4.6f, 0.95f, 2.6f));
                    m.SetVector(AfP2Id, new Vector4(heat, 0.95f, 0f, 0.10f));
                    m.SetVector(LfP3Id, new Vector4(k == 4 ? 2f : 1f, 0f, 0f, 0f));
                }
                rib[k] = LfAddRibbon(root.transform, "Strand" + k, 112, ribB[k], ribF[k]);
                meshes.Add(rib[k].Mesh);
            }

            var flameMat = LfMaterial("Lf_TornadoFlames", 3f, (int)RenderQueue.Transparent + 33, spd, owned);
            flameMat.SetVector(AfP0Id, new Vector4(0.5f, 1.6f, 1.0f, 0.5f));
            var fl = LfAddFlames(root.transform, "TornadoFlames", flameMat, 220);
            fl.Axis = axis; fl.Swirl = 5.5f; fl.Inward = 0f; fl.Buoy = height * 0.6f; fl.Drag = 1.0f;
            meshes.Add(fl.Mesh);

            var sparks = LfCinders(root.transform, 90, spd, owned, meshes);
            var beads = LfCinders(root.transform, 136, spd, owned, meshes);
            // 用固定种子保持每颗金星的大小和偏移连续，不改变战斗的随机序列。
            for (int i = 0; i < beads.P.Length; i++)
            {
                float seed = Mathf.Repeat((i + 1) * 0.618034f, 1f);
                beads.P[i] = new LfP { Seed = seed, Size = px * (7f + 10f * seed), Aspect = 1f, Life = 1f, Age = 0.35f };
            }
            sparks.Axis = axis;
            sparks.Swirl = 2.15f;
            sparks.Buoy = 0.35f * height;
            sparks.Drag = 0.9f;
            var em = AfEmber(110, hitAt * 0.7f);
            em.EmitDuration = 0.60f / spd;
            em.Shape = ParticleSystemShapeType.Circle; em.Radius = rTop * 0.9f; em.ShapeRot = new Vector3(90f, 0f, 0f);
            em.SpeedMin = 0.05f; em.SpeedMax = 0.25f; em.UpVel = height * 0.6f; em.OrbitalY = 3.4f; em.RadialVel = 0.25f;
            em.LifeMin = 0.50f; em.LifeMax = 0.90f; em.SizeMin = 0.034f * scl; em.SizeMax = 0.070f * scl; em.Noise = 0.10f; em.Dampen = 0f;
            em.ColA = new Color(1.00f, 0.86f, 0.46f, 1f); em.ColB = new Color(1.00f, 0.62f, 0.18f, 1f);
            AfSpawnEmbers(root.transform, "PS_TornadoEmbers", new Vector3(0f, 0.16f, 0f), em, spd, totalDur);

            float flEmit = 0f;
            float elapsed = 0f;
            bool ignited = false;
            while (elapsed < totalDur)
            {
                float dt = Time.deltaTime * spd;
                elapsed += Time.deltaTime;
                float t = elapsed * spd;
                float body = SmoothStep01(0.10f, 0.34f, t) * (1f - SmoothStep01(0.86f, 1.12f, t));

                ringMat.SetVector(AfP1Id, new Vector4(AfEaseOut3(Mathf.Clamp01((t - 0.04f) / 0.18f)) * 1.1f, SmoothStep01(0.84f, 1.12f, t), 1.6f,
                    0.8f * (1f - SmoothStep01(0.16f, 0.30f, t))));
                ringMat.SetFloat(AfAlphaId, t >= 0.04f && t < 1.14f ? 1f : 0f);

                float spin = t * 5.6f + t * t * 1.8f;
                for (int k = 0; k < strands; k++)
                {
                    int kk = k;
                    float head = AfEaseOut3(Mathf.Clamp01((t - 0.10f - delay[k]) / 0.26f));
                    float er = SmoothStep01(0.78f + delay[k], 1.10f, t);
                    // 燃尽时整股往外甩开
                    float fling = 1f + 0.35f * er;
                    LfUpdateRibbon(rib[k],
                        s =>
                        {
                            float hh = Mathf.Lerp(h0[kk], h1[kk], s);
                            float r = Mathf.Lerp(rBot, rTop, Mathf.Pow(hh, 1.25f)) * fling * rs[kk];
                            float a = ph0[kk] + (kk == 4 ? -spin * 0.76f : spin) + s * turn[kk] * Mathf.PI * 2f;
                            r *= 1f + 0.046f * Mathf.Sin(a * 2f + hh * 4f - t * 3f);
                            // 龙卷身子微微往一侧弯、随时间摆动（不是一根直弹簧）
                            Vector3 bend = right * (Mathf.Sin(t * 3.1f + hh * 2.2f) * 0.10f * rTop * hh) + fwd * (Mathf.Cos(t * 2.3f + hh * 1.7f) * 0.06f * rTop * hh);
                            return axis + bend + (right * Mathf.Cos(a) - fwd * (0.67f * Mathf.Sin(a))) * r + Vector3.up * (0.04f + hh * height);
                        },
                        s => wid[kk] * (kk == 4 ? 1f : 0.50f + 0.53f * SmoothStep01(0f, 0.55f, s)),
                        axis, cam, footWorldPos.y + height * 0.44f, kk == 4 ? 0.67f : 0.46f);
                    float opacity = (k == 4 ? 1f : k == 0 ? 0.95f : k == 1 ? 0.63f : 0.52f) * SmoothStep01(0.10f, 0.16f, t) * (1f - SmoothStep01(0.96f, 1.12f, t));
                    ribF[k].SetVector(AfP1Id, new Vector4(head, er, 0.10f, 1f));
                    ribB[k].SetVector(AfP1Id, new Vector4(head, er, 0.10f, -1f));
                    ribF[k].SetFloat(AfAlphaId, opacity);
                    ribB[k].SetFloat(AfAlphaId, opacity * 0.47f);
                }

                // 逐颗沿更新后的网格中线移动。转弯时保持圆点轮廓，不随带子的透视横向拉伸。
                LfRibbon orbit = rib[4];
                float reach = AfEaseOut3(Mathf.Clamp01((t - 0.10f - delay[4]) / 0.26f));
                for (int i = 0; i < beads.P.Length; i++)
                {
                    var bead = beads.P[i];
                    float u0 = Mathf.Repeat((i + bead.Seed * 0.62f) / beads.P.Length + 0.23f * t, 1f);
                    float uSeg = u0 * orbit.Segs;
                    int j = Mathf.Min((int)uSeg, orbit.Segs - 1);
                    int v = j * 2;
                    float f = uSeg - j;
                    Vector3 lo = Vector3.Lerp(orbit.V[v], orbit.V[v + 2], f);
                    Vector3 hi = Vector3.Lerp(orbit.V[v + 1], orbit.V[v + 3], f);
                    bead.Pos = Vector3.Lerp(lo, hi, 0.5f + (bead.Seed - 0.5f) * 0.52f);
                    bead.Heat = (0.38f + 0.62f * bead.Seed) * SmoothStep01(0f, 0.13f, u0)
                        * (1f - SmoothStep01(reach - 0.18f, reach, u0));
                    bead.Alive = bead.Heat > 0.01f;
                    beads.P[i] = bead;
                }
                LfUpdateFlames(beads, 0f, cam, body * 0.72f);
                // 被卷起的火苗：贴着漏斗壁边转边升
                if (t >= 0.11f && t < 0.98f)
                {
                    flEmit += 78f * dt;
                    while (flEmit >= 1f)
                    {
                        flEmit -= 1f;
                        float hh = LfRand(0.10f, 0.75f);
                        float a = LfRand(0f, Mathf.PI * 2f);
                        float r = Mathf.Lerp(rBot, rTop, Mathf.Pow(hh, 1.25f)) * LfRand(0.85f, 1.05f);
                        Vector3 p0 = axis + (right * Mathf.Cos(a) - fwd * Mathf.Sin(a)) * r + Vector3.up * (0.05f + hh * height);
                        if (hh < 0.4f)
                        {
                            Vector3 edge = right * Mathf.Cos(a) - fwd * (0.77f * Mathf.Sin(a));
                            LfEmit(sparks, axis + edge * ringR * LfRand(0.86f, 1.04f), Vector3.up * height * 0.5f,
                                LfRand(24f, 41f) * px, 0.83f, 0.34f, 1f, 0.65f);
                        }
                        LfEmit(sparks, p0, Vector3.up * height * LfRand(0.42f, 1f), LfRand(23f, 42f) * px, 0.97f,
                            LfRand(0.25f, 0.57f), 1f, 1f);
                        LfEmit(fl, p0, Vector3.up * (height * LfRand(0.5f, 0.9f)), LfRand(20f, 36f) * px, LfRand(0.5f, 0.66f),
                            LfRand(0.22f, 0.36f), LfRand(0.72f, 0.86f), 0.8f);
                    }
                }
                LfUpdateFlames(fl, dt, cam, 0.43f);
                funnelLight.SetFloat(AfAlphaId, body * 0.45f);
                LfUpdateFlames(sparks, dt, cam, body);
                groundGlowMat.SetFloat(AfAlphaId, body * 0.44f);

                if (!ignited && elapsed >= hitAt)
                {
                    ignited = true;
                    if (stage != null)
                    {
                        stage.TriggerCameraShake(0.06f, 0.14f / spd);
                        stage.PulseVfxRimAround(centerWorldPos, AfLightOrange, 3.6f * scl, 0.80f / spd, 1.30f);
                    }
                }
                if (stage != null)
                {
                    stage.SetDynamicVfxLight(0, footWorldPos + new Vector3(0f, 0.35f, -0.7f), AfLightOrange, 4.0f * body, 7.0f * scl, 0.14f);
                    stage.SetDynamicVfxLight(1, footWorldPos + new Vector3(0f, 1.7f * scl, -0.5f), AfLightGold, 3.0f * body, 7.5f * scl, 0.14f);
                }
                yield return null;
            }
            LfDestroyMeshes(meshes);
            AfDestroy(stage, root, owned, true);
        }

        // 地面波纹取站位的高度，空中命中仍按当前目标中心计算。
        private static HD2DBattleActorView LfFindActor(HD2DBattleStage stage, Vector3 foot)
        {
            if (stage == null) return null;
            float best = 0.45f * 0.45f;
            HD2DBattleActorView target = null;
            void Match(List<HD2DBattleActorView> actors)
            {
                foreach (var actor in actors)
                {
                    if (actor == null || !actor.gameObject.activeInHierarchy) continue;
                    Vector3 delta = actor.FootWorldPos - foot;
                    float d = delta.x * delta.x + delta.z * delta.z;
                    if (d >= best) continue;
                    best = d;
                    target = actor;
                }
            }
            Match(stage.EnemyViews);
            Match(stage.HeroViews);
            return target;
        }

        private static Vector3 LfBlastFloor(HD2DBattleStage stage, Vector3 foot)
        {
            var actor = LfFindActor(stage, foot);
            if (actor != null) foot.y = actor.HomePosition.y + 0.012f;
            return foot;
        }

        // =====================================================================
        // 04. 一级爆炸 explosion_lv1 —— 每个目标：白金星爆 + 一圈尖火舌向外炸开 + 几团圆火球上翻 + 贴地细亮环
        //     0.98s，命中 0.14s + 逐个错峰
        // =====================================================================
        private IEnumerator PlayLivingExplosionLv1Routine(
            Vector3 footWorldPos, Vector3 centerWorldPos, float scaleMultiplier, float speedScale)
        {
            EnsureBatchAFireExplosionResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float scl = Mathf.Clamp(scaleMultiplier, 0.82f, 1.15f);
            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            footWorldPos = LfBlastFloor(stage, footWorldPos);
            var wave = RegisterAoeBlastTarget("explosion_lv1", footWorldPos, centerWorldPos, 0.30f, out int slot, out bool isFirst);
            float hit = 0.14f + slot * 0.022f;
            float totalDur = 0.98f / spd, hitAt = hit / spd;
            Camera cam = Camera.main;
            var root = new GameObject("BattleVFX_BatchA_ExplosionLv1");
            root.transform.SetParent(transform, false);
            root.transform.position = footWorldPos;
            var owned = new List<Material>(8);
            var meshes = new List<Mesh>(4);
            if (cam == null) { Destroy(root); yield break; }

            int pick = AfPickNearestRefFoot(footWorldPos, AfEx1RefFeet);
            var pj = AfMakeProjector(footWorldPos, AfEx1RefFeet[pick], footWorldPos);
            var u = LfScaleOf(pj, AfEx1RefFeet[pick], 0f);
            float px = u.H * scl;
            Vector3 core = new Vector3(footWorldPos.x, Mathf.Max(footWorldPos.y + 0.42f, centerWorldPos.y), footWorldPos.z) - pj.Fwd * 0.25f;
            float ringR = 69f * px;
            // 大火团在目标身后翻开，两侧保留短促的小火团，中心仍可见。
            Vector3 rearCore = core + (cam.orthographic ? cam.transform.forward :
                (core - cam.transform.position).normalized) * 0.57f;

            var ringMat = LfAddRing(root.transform, "GroundRing", footWorldPos + Vector3.up * 0.018f, ringR, (int)RenderQueue.Transparent + 22, spd, owned,
                0.023f, 0.18f, 0.20f, 0.87f, 0.8f, depthScale: 0.76f);
            ringMat.SetVector(LfP3Id, new Vector4(5f, 0f, 0f, 0f));
            var flashMat = AfAddGlow(root.transform, "CoreFlash", root.transform.InverseTransformPoint(core), AfUpright(),
                Vector3.one * (84f * px), AfGoldGlow, 2.4f, 1.6f, (int)RenderQueue.Transparent + 40, owned, out var flashTf);

            var glint = LfMaterial("Lf_ImpactGlint", 6f, (int)RenderQueue.Transparent + 41, spd, owned);
            glint.SetVector(AfTintId, new Vector4(1f, 0.60f, 0.30f, 1f));
            glint.SetVector(AfP0Id, new Vector4(7.2f, 1.50f, 4.32f, 0f));
            var ray = CreateQuadLayer(root.transform, "ImpactGlint", glint, root.transform.InverseTransformPoint(core),
                AfUpright(), Vector3.one * (128f * px));
            ray.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, LfRand(6f, 26f));
            var spikeMat = LfMaterial("Lf_Ex1Spikes", 3f, (int)RenderQueue.Transparent + 37, spd, owned);
            spikeMat.SetVector(AfP0Id, new Vector4(0.30f, 1.4f, 1.1f, 0.6f));
            var shrapnel = LfCinders(root.transform, 22, spd, owned, meshes);
            shrapnel.Drag = 2.6f;
            shrapnel.Buoy = -230f * px;
            var spikes = LfAddFlames(root.transform, "Ex1Spikes", spikeMat, 64);
            spikes.Drag = 6.0f;
            meshes.Add(spikes.Mesh);
            var puffMat = LfMaterial("Lf_Ex1Puffs", 3f, (int)RenderQueue.Transparent + 30, spd, owned);
            puffMat.SetVector(AfP0Id, new Vector4(0.55f, 1.8f, 1.0f, 0.55f));
            puffMat.SetVector(LfP3Id, new Vector4(0.74f, 1f, 0f, 0f));
            var puffs = LfAddFlames(root.transform, "Ex1Puffs", puffMat, 40);
            puffs.Drag = 5.0f; puffs.Buoy = 0.5f;
            meshes.Add(puffs.Mesh);

            var em = AfEmber(10, hitAt);
            em.Radius = 0.16f * scl; em.SpeedMin = 1.2f * scl; em.SpeedMax = 3.0f * scl; em.Gravity = 0.6f;
            em.LifeMin = 0.35f; em.LifeMax = 0.7f; em.SizeMin = 0.030f * scl; em.SizeMax = 0.060f * scl;
            AfSpawnEmbers(root.transform, "PS_Lv1BoomEmbers", root.transform.InverseTransformPoint(core), em, spd, totalDur);
            var sk = AfEmber(14, hitAt);
            sk.Stretched = true; sk.Radius = 0.1f * scl; sk.SpeedMin = 3.2f * scl; sk.SpeedMax = 6.6f * scl; sk.Gravity = 1.1f;
            sk.LifeMin = 0.2f; sk.LifeMax = 0.36f; sk.SizeMin = 0.022f * scl; sk.SizeMax = 0.034f * scl; sk.Noise = 0f;
            AfSpawnEmbers(root.transform, "PS_Lv1BoomSparks", root.transform.InverseTransformPoint(core), sk, spd, totalDur);

            float elapsed = 0f;
            bool boomed = false;
            while (elapsed < totalDur)
            {
                float dt = Time.deltaTime * spd;
                elapsed += Time.deltaTime;
                float t = elapsed * spd;
                if (!boomed && t >= hit)
                {
                    boomed = true;
                    // 细火刺：一圈向外炸开的星芒（短、细、偏橙）
                    for (int n = 0; n < 10; n++)
                    {
                        float a = n / 10f * Mathf.PI * 2f + LfRand(-0.15f, 0.15f);
                        Vector3 d = LfCamDir(cam, a, LfRand(-0.3f, 0.3f));
                        LfEmit(shrapnel, core, d * (LfRand(230f, 460f) * px), LfRand(27f, 52f) * px, 0.29f,
                            LfRand(0.25f, 0.41f), 1f, 1f);
                        float len = LfRand(27f, 48f) * px * (Mathf.Sin(a) > 0f ? 1.1f : 0.8f);
                        LfEmit(spikes, core + d * (5f * px), d * (len * LfRand(1.0f, 1.8f)), len, LfRand(0.24f, 0.36f),
                            LfRand(0.25f, 0.34f), LfRand(0.84f, 0.94f), 1f);
                    }
                    // 每个目标周围的爆裂瓣略有相位差，瓣间留空，中央的十字光针独立衰减。
                    for (int n = 0; n < 5; n++)
                    {
                        float angle = (n + 0.27f + slot * 0.21f) * Mathf.PI * 0.4f + LfRand(-0.19f, 0.19f);
                        Vector3 dir = LfCamDir(cam, angle, LfRand(-0.12f, 0.12f));
                        float size = Mathf.Sin(angle) > 0f ? LfRand(40f, 58f) : LfRand(29f, 41f);
                        size *= 0.88f + 0.21f * Mathf.Cos(slot * 2.5f + n * 0.42f);
                        // 两翼卷焰位于近侧，遇到宽体目标也能看见火光。下半圈收短，避免切入地板。
                        bool forward = Mathf.Abs(Mathf.Cos(angle)) > 0.72f || Mathf.Sin(angle) < -0.42f;
                        float travel = Mathf.Lerp(0.54f, 1f, Mathf.Clamp01(1f + Mathf.Sin(angle)));
                        Vector3 origin = forward ? core : rearCore;
                        LfEmit(puffs, origin + dir * ((forward ? 9f : 10f) * px), dir * (LfRand(113f, 177f) * px * travel),
                            size * px * (forward ? 0.90f : 1f), 0.96f, LfRand(0.38f, 0.49f), 1f, 1f);
                    }
                    if (stage != null)
                    {
                        if (isFirst) stage.TriggerCameraShake(0.06f, 0.12f / spd);
                        stage.PulseVfxRimAround(centerWorldPos, AfLightOrange, 1.6f * scl, 0.21f / spd, 0.56f);
                    }
                }
                float st = t - hit;
                ringMat.SetVector(AfP1Id, new Vector4(AfEaseOut3(Mathf.Clamp01(st / 0.16f)) * 1.1f, SmoothStep01(0.30f, 0.62f, st), 1.6f,
                    0.8f * (1f - SmoothStep01(0.10f, 0.22f, st))));
                ringMat.SetFloat(AfAlphaId, st >= 0f && st < 0.7f ? 1f : 0f);
                flashTf.localScale = Vector3.one * (84f * px * Mathf.Lerp(0.5f, 1.15f, AfEaseOut3(Mathf.Clamp01(st / 0.08f))));
                flashMat.SetFloat(AfAlphaId, st < 0f ? 0f : AfPunch(st / 0.29f, 0.10f, 1.7f) * 0.75f);
                glint.SetFloat(AfAlphaId, SmoothStep01(0f, 0.042f, st) * (1f - SmoothStep01(0.16f, 0.31f, st)));
                LfUpdateFlames(shrapnel, dt, cam);
                LfUpdateFlames(spikes, dt, cam);
                LfUpdateFlames(puffs, dt, cam);

                if (isFirst && stage != null)
                {
                    float pu = Mathf.Clamp01((t - hit) / 0.84f);
                    float lEnv = t < hit ? 0f : Mathf.Pow(1f - SmoothStep01(0.05f, 0.8f, pu), 1.4f);
                    Vector3 cw = AfWaveCentroid(wave, false);
                    stage.SetDynamicVfxLight(0, cw + new Vector3(0f, 0.4f, -0.8f), AfLightOrange, 2.25f * lEnv, 9f, 0.14f);
                }
                yield return null;
            }
            if (isFirst && stage != null) stage.ClearDynamicVfxLight(0);
            LfDestroyMeshes(meshes);
            AfDestroy(stage, root, owned, false);
        }

        // =====================================================================
        // 05. 二级爆炸 explosion —— 每个目标：脚下炸起一扇冲天火舌 + 几根细长火刺 + 身后暗烟翻滚 + 贴地亮环
        //     1.28s，命中 0.18s + 逐个错峰
        // 同一条绕身火流切成前后两面，共用顶点、火纹种子和燃尽进度。
        private LfRibbon[] LfCreateWrap(Transform root, string name, int segments, float spd, List<Material> owned, List<Mesh> meshes)
        {
            var sweeps = new LfRibbon[2];
            for (int k = 0; k < sweeps.Length; k++)
            {
                var farArc = LfMaterial(name + "Back", 1f, (int)RenderQueue.Transparent + 28, spd, owned);
                var nearArc = LfMaterial(name + "Front", 1f, (int)RenderQueue.Transparent + 37, spd, owned);
                foreach (var arc in new[] { farArc, nearArc })
                {
                    arc.SetVector(LfP3Id, new Vector4(6f, 0f, 0f, 0f));
                    arc.SetFloat(AfAlphaId, 0f);
                }
                sweeps[k] = LfAddRibbon(root, name + k, segments, farArc, nearArc);
                meshes.Add(sweeps[k].Mesh);
            }
            return sweeps;
        }

        private static void LfSetWrap(LfRibbon ribbon, float head, float erase, float alpha)
        {
            ribbon.Back.SetFloat(AfAlphaId, alpha * 0.77f);
            ribbon.Back.SetVector(AfP1Id, new Vector4(head, erase, 0f, -1f));
            ribbon.Front.SetFloat(AfAlphaId, alpha * 0.88f);
            ribbon.Front.SetVector(AfP1Id, new Vector4(head, erase, 0f, 1f));
        }

        // =====================================================================
        private IEnumerator PlayLivingExplosionLv2Routine(
            Vector3 footWorldPos, Vector3 centerWorldPos, float scaleMultiplier, float speedScale)
        {
            EnsureBatchAFireExplosionResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float scl = Mathf.Clamp(scaleMultiplier, 0.86f, 1.2f);
            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            footWorldPos = LfBlastFloor(stage, footWorldPos);
            var wave = RegisterAoeBlastTarget("explosion", footWorldPos, centerWorldPos, 0.30f, out int slot, out bool isFirst);
            float hit = 0.18f + slot * 0.03f;
            float totalDur = 1.28f / spd, hitAt = hit / spd;
            Camera cam = Camera.main;
            var root = new GameObject("BattleVFX_BatchA_ExplosionLv2");
            root.transform.SetParent(transform, false);
            root.transform.position = footWorldPos;
            var owned = new List<Material>(10);
            var meshes = new List<Mesh>(6);
            if (cam == null) { Destroy(root); yield break; }

            int pick = AfPickNearestRefFoot(footWorldPos, AfEx2RefFeet);
            var pj = AfMakeProjector(footWorldPos, AfEx2RefFeet[pick], footWorldPos);
            var u = LfScaleOf(pj, AfEx2RefFeet[pick], 0f);
            float px = u.H * scl, pv = u.V * scl;
            Vector3 fwd = pj.Fwd, right = pj.Right;
            float ringR = 99f * px;
            float H = 175f * pv;

            var groundGlowMat = AfAddGlow(root.transform, "GroundPool", new Vector3(0f, 0.04f, 0f), Quaternion.Euler(90f, 0f, 0f),
                Vector3.one * (ringR * 2.8f), AfWarmGlow, 1.7f, 0.2f, (int)RenderQueue.Transparent + 19, owned, out _);
            var ringMat = LfAddRing(root.transform, "GroundRing", footWorldPos + Vector3.up * 0.018f, ringR, (int)RenderQueue.Transparent + 22, spd, owned,
                0.030f, 0.55f, 0.50f, 0.99f, 0.95f, depthScale: 0.76f);
            ringMat.SetVector(LfP3Id, new Vector4(6f, 0f, 0f, 0f));

            var smokeMat = LfMaterial("Lf_Ex2Smoke", 4f, (int)RenderQueue.Transparent + 27, spd, owned);
            var smoke = LfAddFlames(root.transform, "Ex2Smoke", smokeMat, 24);
            smoke.Buoy = 0.3f; smoke.Drag = 1.5f;
            smoke.Upright = true;
            smokeMat.SetVector(LfP3Id, new Vector4(2f, 0f, 0f, 0f));
            meshes.Add(smoke.Mesh);
            var backMat = LfMaterial("Lf_Ex2FireBack", 3f, (int)RenderQueue.Transparent + 31, spd, owned);
            backMat.SetVector(AfP0Id, new Vector4(0.45f, 1.5f, 1.0f, 0.6f));
            backMat.SetVector(LfP3Id, new Vector4(0.61f, 2f, 0f, 0f));
            var back = LfAddFlames(root.transform, "Ex2FireBack", backMat, 160);
            back.Buoy = H * 0.9f; back.Drag = 4.0f;
            meshes.Add(back.Mesh);
            var frontMat = LfMaterial("Lf_Ex2FireFront", 3f, (int)RenderQueue.Transparent + 36, spd, owned);
            frontMat.SetVector(AfP0Id, new Vector4(0.45f, 1.5f, 1.0f, 0.6f));
            frontMat.SetVector(LfP3Id, new Vector4(0.39f, 2f, 0f, 0f));
            var sparks = LfCinders(root.transform, 60, spd, owned, meshes);
            sparks.Drag = 1.8f;
            sparks.Buoy = -H * 1.4f;
            var front = LfAddFlames(root.transform, "Ex2FireFront", frontMat, 80);
            front.Buoy = H * 0.9f; front.Drag = 4.0f;
            meshes.Add(front.Mesh);

            var em = AfEmber(30, hitAt);
            em.Shape = ParticleSystemShapeType.Hemisphere; em.ShapeRot = new Vector3(-90f, 0f, 0f);
            em.Radius = 0.5f * scl; em.SpeedMin = 1.4f * scl; em.SpeedMax = 4.0f * scl; em.Gravity = 0.45f;
            em.LifeMin = 0.5f; em.LifeMax = 1.0f; em.SizeMin = 0.035f * scl; em.SizeMax = 0.075f * scl;
            AfSpawnEmbers(root.transform, "PS_Lv2Embers", new Vector3(0f, 0.3f, 0f), em, spd, totalDur);
            var sk = AfEmber(12, hitAt);
            sk.Stretched = true; sk.Shape = ParticleSystemShapeType.Hemisphere; sk.ShapeRot = new Vector3(-90f, 0f, 0f);
            sk.Radius = 0.3f * scl; sk.SpeedMin = 3.6f * scl; sk.SpeedMax = 6.8f * scl; sk.Gravity = 1.3f;
            sk.LifeMin = 0.25f; sk.LifeMax = 0.45f; sk.SizeMin = 0.024f * scl; sk.SizeMax = 0.040f * scl; sk.Noise = 0f;
            AfSpawnEmbers(root.transform, "PS_Lv2Sparks", new Vector3(0f, 0.3f, 0f), sk, spd, totalDur);

            // 远侧烟焰给角色留出深度。两侧翻出的火团和前弧共用同一个目标轴。
            var actor = LfFindActor(stage, footWorldPos);
            float actorH = actor != null ? actor.BillboardHeight : 2f * (centerWorldPos.y - footWorldPos.y);
            float actorW = actor != null ? actor.BillboardWidth : actorH * 0.88f;
            float hover = actor != null ? Mathf.Clamp(actor.FootWorldPos.y - footWorldPos.y, 0f, actorH * 0.54f) : 0f;
            float waist = Mathf.Clamp(actorH, 62f*pv, 162f*pv);
            float shell = Mathf.Clamp(actorW * 0.59f, ringR * 0.49f, ringR * 0.80f);
            Vector3 viewRay = cam.orthographic ? cam.transform.forward : (footWorldPos - cam.transform.position).normalized;
            Vector3 depthAxis = new Vector3(viewRay.x, 0f, viewRay.z).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, depthAxis);
            Vector3 burstC = footWorldPos + Vector3.up * (14f * pv + hover * 0.68f) + viewRay * LfRearClearance(actor, actorH, fwd);
            Vector3 cR = cam.transform.right, cU = cam.transform.up;
            void EmitFan(float sizeMul, float speedMul)
            {
                float a = LfRand(-0.45f, Mathf.PI + 0.45f);
                float upness = Mathf.Sin(a);
                float side = Mathf.Cos(a);
                Vector3 dir = (cR * side + cU * upness).normalized;
                bool isFront = upness < 0.77f && LfRand(0f, 1f) < 0.48f;
                Vector3 p0 = isFront
                    ? footWorldPos + across * (side * shell * 0.49f) - depthAxis * (shell * 0.57f)
                        + Vector3.up * (waist * 0.18f + hover * 0.70f)
                    : burstC + dir * (LfRand(6f, 16f) * px) + viewRay * LfRand(0f, 0.15f);
                float len = LfRand(104f, 143f) * px * sizeMul * (0.62f + 0.55f * Mathf.Max(0f, upness));
                Vector3 v = dir * (LfRand(140f, 230f) * px * speedMul) + Vector3.up * (60f * pv);
                if (isFront)
                {
                    v = across * (side * shell * 1.53f) + Vector3.up * (waist * (1.08f + upness * 0.38f));
                    len = Mathf.Min(len * 0.66f, waist * 0.64f);
                }
                LfEmit(sparks, p0, dir * (LfRand(270f, 485f) * px) + cU * 0.45f * H, LfRand(16f, 34f) * px,
                    LfRand(0.24f, 0.81f), LfRand(0.22f, 0.49f), 1f, 1f);
                LfEmit(isFront ? front : back, p0, v, len, LfRand(0.69f, 0.89f), LfRand(0.43f, 0.61f), LfRand(0.93f, 1f), 1f);
            }

            // 火带在身后先起，绕到身前，过腰后断裂。分开渲染近侧与远侧。
            var sweeps = LfCreateWrap(root.transform, "BurstArc", 48, spd, owned, meshes);
            var contact = LfAddContactFire(root.transform, cam, footWorldPos, centerWorldPos,
                actor, px, 0.90f, 0.35f, 0.23f, spd, owned, meshes);
            float fanEmit = 0f, smokeEmit = 0f;
            float elapsed = 0f;
            bool boomed = false;
            while (elapsed < totalDur)
            {
                float dt = Time.deltaTime * spd;
                elapsed += Time.deltaTime;
                float t = elapsed * spd;
                float st = t - hit;
                if (!boomed && st >= 0f)
                {
                    boomed = true;
                    // 火焰花的实心芯：几朵大胖火舌基本朝上，撑起中间的亮团
                    for (int n = 0; n < 5; n++)
                    {
                        float a = Mathf.PI * 0.5f + LfRand(-0.6f, 0.6f);
                        Vector3 d = (cR * Mathf.Cos(a) + cU * Mathf.Sin(a)).normalized;
                        LfEmit(back, burstC + d * (LfRand(0f, 10f) * px) + fwd * 0.05f, d * (LfRand(90f, 150f) * px), LfRand(92f, 118f) * px,
                            LfRand(1.0f, 1.15f), LfRand(0.42f, 0.56f), LfRand(0.86f, 0.96f), 0.4f);
                    }
                    for (int n = 0; n < 14; n++) EmitFan(0.92f, 0.98f);
                    // 三根细长火刺冲得最高（定稿图里每个目标头顶那几根尖）
                    for (int n = 0; n < 3; n++)
                    {
                        float a = Mathf.PI * 0.5f + Mathf.Lerp(-0.42f, 0.42f, n / 2f) + LfRand(-0.08f, 0.08f);
                        Vector3 d = (cR * Mathf.Cos(a) + cU * Mathf.Sin(a)).normalized;
                        LfEmit(back, burstC + d * (12f * px) + fwd * 0.08f, d * (LfRand(300f, 380f) * px), LfRand(182f, 213f) * px,
                            LfRand(0.17f, 0.27f), LfRand(0.40f, 0.53f), 0.84f, 1f);
                    }
                    // 暗烟：火焰花上方 / 身后翻起几团积云
                    for (int n = 0; n < 4; n++)
                    {
                        float sx = Mathf.Lerp(-1f, 1f, n / 3f) + LfRand(-0.2f, 0.2f);
                        Vector3 p0 = burstC + cR * (sx * 32f * px) + cU * ((LfRand(111f, 132f) - 46f * Mathf.Abs(sx)) * pv) + fwd * LfRand(0.25f, 0.38f);
                        LfEmit(smoke, p0, cU * (LfRand(30f, 55f) * pv) + cR * (sx * 13f * px), LfRand(92f, 119f) * px, 1f,
                            LfRand(0.73f, 0.93f), LfRand(0.82f, 1.0f), 0f, 0.5f);
                    }
                    if (stage != null)
                    {
                        if (isFirst)
                        {
                            stage.TriggerCameraShake(0.10f, 0.20f / spd);
                            stage.PulseCinematicPostFx(0.05f, 0.006f, 0.03f, 0.02f, 0.30f / spd);
                        }
                        stage.PulseVfxRimAround(centerWorldPos, AfLightOrange, 1.8f * scl, 0.70f / spd, 1.4f);
                    }
                }
                if (st >= 0f && st < 0.56f)
                {
                    fanEmit += 36f * dt * (1f - 0.7f * st / 0.56f);
                    while (fanEmit >= 1f) { fanEmit -= 1f; EmitFan(0.85f, 0.85f); }
                }
                if (st >= 0.14f && st < 0.30f)
                {
                    smokeEmit += 10f * dt;
                    while (smokeEmit >= 1f)
                    {
                        smokeEmit -= 1f;
                        Vector3 p0 = burstC + cR * (LfRand(-26f, 26f) * px) + cU * (LfRand(98f, 127f) * pv) + fwd * 0.45f;
                        LfEmit(smoke, p0, cU * (LfRand(30f, 50f) * pv), LfRand(80f, 100f) * px, 1f, LfRand(0.85f, 1.0f), LfRand(0.45f, 0.65f), 0f, 0.5f);
                    }
                }
                ringMat.SetVector(AfP1Id, new Vector4(AfEaseOut3(Mathf.Clamp01(st / 0.18f)) * 1.1f, SmoothStep01(0.50f, 0.98f, st), 1.6f,
                    0.9f * (1f - SmoothStep01(0.12f, 0.26f, st))));
                ringMat.SetFloat(AfAlphaId, st >= 0f && st < 1.04f ? 1f : 0f);
                for (int k = 0; k < sweeps.Length; k++)
                {
                    float age = st - k * 0.072f;
                    if (age < 0f) continue;
                    float expand = AfEaseOut3(age / 0.21f);
                    float phase = -1.90f + k * Mathf.PI + age * 6.10f + slot * 0.70f;
                    float climb = SmoothStep01(0.07f, 0.77f, age);
                    LfUpdateRibbon(sweeps[k], u =>
                    {
                        float angle = phase + u * 3.91f;
                        float radius = shell * (0.76f + 0.30f * u + climb * 0.17f) * (0.54f + 0.46f * expand);
                        float lift = 0.13f + 0.56f * u + 0.13f * climb
                            + 0.15f * Mathf.Cos(angle + k * 1.5f) + 0.057f * Mathf.Sin(angle * 2f + slot + age * 3.5f);
                        return footWorldPos + (across * Mathf.Cos(angle) - depthAxis * (0.71f * Mathf.Sin(angle))) * radius
                            + Vector3.up * (waist * lift + hover);
                    }, u => waist * (0.048f + 0.29f * Mathf.Sin(u * Mathf.PI)), footWorldPos, cam);
                    float alpha = SmoothStep01(0f, 0.10f, age) * (1f - SmoothStep01(0.41f, 0.73f, age));
                    float erase = SmoothStep01(0.40f, 0.78f, age);
                    LfSetWrap(sweeps[k], expand, erase, alpha);
                }
                // 爆心掠过胸口之后，裹在下半身的火随外焰一起衰减。
                float engulf = SmoothStep01(0.01f, 0.12f, st) * (1f - 0.48f * SmoothStep01(0.17f, 0.43f, st))
                             * (1f - SmoothStep01(0.49f, 0.85f, st));
                contact.SetVector(AfP1Id, new Vector4(engulf, 0.89f, 0f, 0f));
                contact.SetFloat(AfAlphaId, SmoothStep01(0f, 0.11f, st) * (1f - SmoothStep01(0.57f, 0.94f, st)));
                LfUpdateFlames(smoke, dt, cam, 0.96f * (1f - SmoothStep01(0.46f, 0.87f, st)));
                LfUpdateFlames(back, dt, cam, 1f - SmoothStep01(0.49f, 0.87f, st));
                LfUpdateFlames(front, dt, cam, 0.73f * (1f - SmoothStep01(0.57f, 0.92f, st)));
                LfUpdateFlames(sparks, dt, cam);
                float body = SmoothStep01(hit - 0.03f, hit + 0.10f, t) * (1f - SmoothStep01(hit + 0.55f, hit + 1.0f, t));
                groundGlowMat.SetFloat(AfAlphaId, body * 0.74f);

                if (isFirst && stage != null)
                {
                    Vector3 cw = AfWaveCentroid(wave, true);
                    stage.SetDynamicVfxLight(0, cw + new Vector3(0f, 0.5f, -0.9f), AfLightOrange, 4.6f * body, 10f, 0.14f);
                    stage.SetDynamicVfxLight(1, cw + new Vector3(0f, 2.2f, -0.4f), AfLightGold, 3.4f * body, 10f, 0.14f);
                }
                yield return null;
            }
            LfDestroyMeshes(meshes);
            AfDestroy(stage, root, owned, isFirst);
        }

        // =====================================================================
        // 06. 三级爆炸 mega_explosion —— 吸气蓄力 → 起爆：火焰穹顶撑开罩住全体 + 中轴火柱冲出蘑菇云 + 两道水平冲击环 + 熔岩裂地
        //     → 穹顶由薄到厚燃尽、蘑菇云化烟。1.92s，起爆 0.42s
        // =====================================================================
        private IEnumerator PlayLivingMegaExplosionRoutine(
            Vector3 footWorldPos, Vector3 centerWorldPos, float scaleMultiplier, float speedScale)
        {
            EnsureBatchAFireExplosionResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float scl = Mathf.Clamp(scaleMultiplier, 0.92f, 1.15f);
            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            footWorldPos = LfBlastFloor(stage, footWorldPos);
            var wave = RegisterAoeBlastTarget("mega_explosion", footWorldPos, centerWorldPos, 0.30f, out _, out bool isFirst);
            if (!isFirst) yield break;
            yield return null; // 等同帧其余目标登记完毕

            Camera cam = Camera.main;
            Vector3 centroidFoot = AfWaveCentroid(wave, true);
            Vector3 centroidCenter = AfWaveCentroid(wave, false);
            float minX = float.MaxValue, maxX = float.MinValue;
            for (int i = 0; i < wave.TargetFeet.Count; i++)
            {
                minX = Mathf.Min(minX, wave.TargetFeet[i].x);
                maxX = Mathf.Max(maxX, wave.TargetFeet[i].x);
            }
            float span = wave.TargetFeet.Count > 1 ? Mathf.Clamp(maxX - minX, 1.6f, 5.2f) : 1.8f;

            const float boom = 0.42f;
            float totalDur = 1.92f / spd, boomAt = boom / spd;
            if (stage != null) stage.RequestVfxArenaDim(0.44f, totalDur * 0.86f);
            var root = new GameObject("BattleVFX_BatchA_MegaExplosionLv3");
            root.transform.SetParent(transform, false);
            root.transform.position = centroidFoot;
            var owned = new List<Material>(16);
            var meshes = new List<Mesh>(8);
            if (cam == null) { Destroy(root); yield break; }

            Vector2 refC = Vector2.zero;
            for (int i = 0; i < AfMxRefFeet.Length; i++) refC += AfMxRefFeet[i];
            refC /= AfMxRefFeet.Length;
            var pj = AfMakeProjector(centroidFoot, refC, centroidFoot);
            var u = LfScaleOf(pj, refC, 0f);
            float px = u.H * scl, pv = u.V * scl;
            Vector3 fwd = pj.Fwd, right = pj.Right;
            // 定稿图：穹顶半宽 ~440px、高 ~300px；蘑菇云顶在画面上沿
            float domeR = Mathf.Max(292f * px, span * 0.5f + 0.67f);
            float domeH = 259f * pv;
            float domeDepth = domeR * 0.57f;
            Vector3 domeC = centroidFoot + fwd * 0.2f;

            // ---- 蓄力：爆心金光由小变大 + 火星被吸进去 ----
            var coreMat = AfAddGlow(root.transform, "ChargeCore", new Vector3(0f, 0.9f * scl, 0.15f), AfUpright(),
                Vector3.one * (1.6f * scl), AfGoldGlow, 2.2f, 0.6f, (int)RenderQueue.Transparent + 29, owned, out var coreTf);
            var groundGlowMat = AfAddGlow(root.transform, "GroundPool", new Vector3(0f, 0.04f, 0f), Quaternion.Euler(90f, 0f, 0f),
                Vector3.one * (domeR * 2.6f), AfWarmGlow, 1.6f, 0.2f, (int)RenderQueue.Transparent + 19, owned, out _);
            var suck = AfEmber(60, 0.04f / spd);
            suck.EmitDuration = 0.30f / spd;
            suck.Shape = ParticleSystemShapeType.Circle; suck.Radius = domeR * 1.5f; suck.ShapeRot = new Vector3(90f, 0f, 0f);
            suck.SpeedMin = 0f; suck.SpeedMax = 0.2f; suck.RadialVel = -7.5f; suck.UpVel = 1.6f;
            suck.LifeMin = 0.30f; suck.LifeMax = 0.42f; suck.SizeMin = 0.04f; suck.SizeMax = 0.08f; suck.Noise = 0.1f; suck.Dampen = 0f;
            AfSpawnEmbers(root.transform, "PS_MegaSuck", new Vector3(0f, 0.2f, 0f), suck, spd, totalDur);

            // ---- 熔岩裂地 ----
            var crackMat = LfAddRing(root.transform, "LavaGround", centroidFoot + Vector3.up * 0.016f, domeR * 1.47f, (int)RenderQueue.Transparent + 21, spd, owned,
                0.012f, 1.0f, 0.2f, 1.25f, 0.40f, 0.19f, true, 0.59f);
            crackMat.SetVector(LfP3Id, new Vector4(3f, 0f, 0f, 0f));

            // ---- 火焰穹顶 ----
            var domeMat = LfMaterial("Lf_Dome", 5f, (int)RenderQueue.Transparent + 35, spd, owned);
            domeMat.SetVector(AfP0Id, new Vector4(0.9f, 1f, 1.14f, 0.14f));
            var domeGo = new GameObject("FireDome");
            domeGo.transform.SetParent(root.transform, false);
            domeGo.transform.position = domeC;
            domeGo.AddComponent<MeshFilter>().sharedMesh = LfDomeMesh();
            var domeMr = domeGo.AddComponent<MeshRenderer>();
            domeMr.sharedMaterial = domeMat;
            domeMr.shadowCastingMode = ShadowCastingMode.Off;
            domeMr.receiveShadows = false;
            // 同一个半球网格分两次绘制，避免远侧火壁覆盖穹顶内的烟和火。
            domeMat.SetInt(LfCullId, (int)CullMode.Back);
            var farDomeMat = new Material(domeMat) { name = "Lf_DomeFar", renderQueue = (int)RenderQueue.Transparent + 24 };
            farDomeMat.SetInt(LfCullId, (int)CullMode.Front);
            owned.Add(farDomeMat);
            var farDome = new GameObject("FireDomeFar");
            farDome.transform.SetParent(domeGo.transform, false);
            farDome.AddComponent<MeshFilter>().sharedMesh = LfDomeMesh();
            var rear = farDome.AddComponent<MeshRenderer>();
            rear.sharedMaterial = farDomeMat;
            rear.shadowCastingMode = ShadowCastingMode.Off;
            rear.receiveShadows = false;
            domeGo.SetActive(false);

            // ---- 中轴火柱 + 蘑菇云 ----
            var colMat = LfMaterial("Lf_MegaColumn", 0f, (int)RenderQueue.Transparent + 31, spd, owned);
            float colW = 148f * px, colH = 330f * pv;
            colMat.SetVector(AfP0Id, new Vector4(colH / colW, 2.6f, 5.2f, 0.035f));
            colMat.SetVector(AfP2Id, new Vector4(0.99f, 0.8f, 0.25f, 0f));
            colMat.SetFloat(AfAlphaId, 0f);
            colMat.SetVector(LfP3Id, new Vector4(1f, 0f, 0f, 0f));
            // 阵型的中间位置可能比两翼更深，将柱芯推到最后一排之后。
            float backDepth = 0.5f;
            var frontHeights = new float[wave.TargetFeet.Count];
            for (int i = 0; i < wave.TargetFeet.Count; i++)
            {
                Vector3 target = wave.TargetFeet[i];
                var actor = LfFindActor(stage, target);
                float height = actor != null ? actor.BillboardHeight : 2f * (wave.TargetCenters[i].y - target.y);
                float lift = actor != null ? Mathf.Max(0f, actor.FootWorldPos.y - target.y) : 0f;
                frontHeights[i] = Mathf.Clamp(height + lift, domeH * 0.32f, domeH * 0.72f);
                backDepth = Mathf.Max(backDepth, Vector3.Dot(target - domeC, fwd) + LfRearClearance(actor, height, fwd));
            }
            // 透视下，柱芯和云层的纵深不同，共用世界 X 会让它们在屏幕上分离。
            // 用完整展开的穹顶底面前后沿投影的中点作中轴，保留每一层的高度和遮挡深度。
            Vector3 halfDepth = fwd * domeDepth;
            float axisX = (cam.WorldToViewportPoint(domeC - halfDepth).x + cam.WorldToViewportPoint(domeC + halfDepth).x) * 0.5f;
            Vector3 OnAxis(Vector3 point)
            {
                Vector3 viewport = cam.WorldToViewportPoint(point);
                viewport.x = axisX;
                return cam.ViewportToWorldPoint(viewport);
            }
            Vector3 columnBase = OnAxis(domeC + fwd * backDepth);
            Vector3 capBase = OnAxis(domeC + fwd * 0.42f);
            Vector3 fireBase = OnAxis(domeC + fwd * 0.22f);
            LfAddColumn(root.transform, "MegaColumn", colMat, columnBase, colW, colH, cam);
            var capSmokeMat = LfMaterial("Lf_CapSmoke", 4f, (int)RenderQueue.Transparent + 28, spd, owned);
            capSmokeMat.SetVector(LfAxisId, new Vector4(capBase.x, capBase.y, capBase.z, 1f));
            capSmokeMat.SetVector(LfP3Id, new Vector4(1f, 0f, 0f, 0f));
            var capSmoke = LfAddFlames(root.transform, "CapSmoke", capSmokeMat, 40);
            capSmoke.Drag = 2.55f;
            capSmoke.Upright = true;
            meshes.Add(capSmoke.Mesh);
            var capFireMat = LfMaterial("Lf_CapFire", 3f, (int)RenderQueue.Transparent + 29, spd, owned);
            capFireMat.SetVector(LfAxisId, new Vector4(fireBase.x, fireBase.y, fireBase.z, 1f));
            capFireMat.SetVector(AfP0Id, new Vector4(0.5f, 1.6f, 1.0f, 0.6f));
            capFireMat.SetVector(LfP3Id, new Vector4(0.92f, 0f, 0f, 0f));
            var capFire = LfAddFlames(root.transform, "CapFire", capFireMat, 120);
            capFire.Drag = 2.5f;
            meshes.Add(capFire.Mesh);

            // ---- 两道水平冲击环（土星环一样横穿穹顶） ----
            // 远弧先画，随后绘制穹顶背面、烟、柱芯、内焰、穹顶正面，最后画近弧。
            (Material far, Material near) AddShock(string name, float elevation, float radius, float depth, float width)
            {
                var center = domeC + Vector3.up * (domeH * elevation);
                Material Half(string suffix, int order, float sign)
                {
                    var m = LfAddRing(root.transform, name + suffix, center, domeR * radius,
                        (int)RenderQueue.Transparent + order, spd, owned, 0.013f, 0f, 0.1f, 1.2f, 0.8f, depthScale: depth);
                    m.SetVector(LfP3Id, new Vector4(2f, width, sign, 0f));
                    return m;
                }
                return (Half("Far", 23, -1f), Half("Near", 37, 1f));
            }
            void SetShock((Material far, Material near) ring, float growth, float erase, bool visible)
            {
                var state = new Vector4(growth * 1.1f, erase, 1.8f, 0.9f);
                ring.far.SetVector(AfP1Id, state);
                ring.near.SetVector(AfP1Id, state);
                ring.far.SetFloat(AfAlphaId, visible ? 1f : 0f);
                ring.near.SetFloat(AfAlphaId, visible ? 1f : 0f);
            }
            var shock1 = AddShock("ShockRingHigh", 0.74f, 1.08f, 0.34f, 0.74f);
            var shock2 = AddShock("ShockRingLow", 0.48f, 1.36f, 0.33f, 1.10f);

            // ---- 穹顶脚下一圈火苗 + 余烬 ----
            var baseMat = LfMaterial("Lf_DomeBaseFlames", 3f, (int)RenderQueue.Transparent + 33, spd, owned);
            baseMat.SetVector(AfP0Id, new Vector4(0.45f, 1.5f, 1.0f, 0.55f));
            baseMat.SetVector(LfP3Id, new Vector4(0.32f, 0f, 0f, 0f));
            // 另起一股低矮的金色火浪，从爆心贴地冲向两翼，前排脚下仍能看到地裂。
            var groundFire = LfAddFlames(root.transform, "GroundSurge", baseMat, 96);
            groundFire.Drag = 4.2f;
            groundFire.Buoy = domeH * 0.75f;
            meshes.Add(groundFire.Mesh);
            var sparks = LfCinders(root.transform, 240, spd, owned, meshes);
            sparks.Drag = 1.35f;
            sparks.Buoy = -domeH * 0.32f;
            var baseFl = LfAddFlames(root.transform, "DomeBaseFlames", baseMat, 200);
            baseFl.Buoy = domeH * 0.8f; baseFl.Drag = 1.6f;
            meshes.Add(baseFl.Mesh);
            var em = AfEmber(160, boomAt);
            em.EmitDuration = 0.6f / spd;
            em.Shape = ParticleSystemShapeType.Hemisphere; em.ShapeRot = new Vector3(-90f, 0f, 0f); em.Radius = domeR * 0.9f;
            em.SpeedMin = 1.2f; em.SpeedMax = 4.6f; em.UpVel = 1.2f; em.Gravity = 0.12f;
            em.LifeMin = 0.7f; em.LifeMax = 1.35f; em.SizeMin = 0.035f; em.SizeMax = 0.085f; em.Noise = 0.5f;
            AfSpawnEmbers(root.transform, "PS_MegaEmbers", new Vector3(0f, 0.3f, 0f), em, spd, totalDur);
            var sk = AfEmber(36, boomAt);
            sk.Stretched = true; sk.Shape = ParticleSystemShapeType.Hemisphere; sk.ShapeRot = new Vector3(-90f, 0f, 0f); sk.Radius = domeR * 0.5f;
            sk.SpeedMin = 5.0f; sk.SpeedMax = 10.0f; sk.Gravity = 1.0f;
            sk.LifeMin = 0.3f; sk.LifeMax = 0.6f; sk.SizeMin = 0.026f; sk.SizeMax = 0.045f; sk.Noise = 0f;
            AfSpawnEmbers(root.transform, "PS_MegaSparks", new Vector3(0f, 0.4f, 0f), sk, spd, totalDur);

            // 火浪横贯穹顶近侧，前沿越过整个阵型，不能在每个目标脚下重复生成一根火柱。
            var front = LfMaterial("Lf_MegaFront", 8f, (int)RenderQueue.Transparent + 34, spd, owned, 5.31f);
            front.SetVector(AfP0Id, new Vector4(1.1f, 0f, 0f, 0.94f));
            front.SetFloat(AfAlphaId, 0f);
            var frontArc = LfAddRibbon(root.transform, "MegaFront", 80, null, front);
            meshes.Add(frontArc.Mesh);
            Vector3 toward = cam.orthographic ? -fwd : cam.transform.position - centroidFoot;
            toward.y = 0f;
            toward.Normalize();
            for (int j = 0; j <= frontArc.Segs; j++)
            {
                float x = 2f * j / frontArc.Segs - 1f;
                // 局部跟随队列纵深。相邻目标之间平滑衔接，避免整排在镜头里变成一道直墙。
                float near = 0f, height = 0.32f * domeH;
                for (int i = 0; i < wave.TargetFeet.Count; i++)
                {
                    Vector3 delta = wave.TargetFeet[i] - centroidFoot;
                    float dx = (x * domeR - Vector3.Dot(delta, right)) / domeR;
                    float weight = Mathf.Exp(-5.7f * dx * dx);
                    near = Mathf.Max(near, -Vector3.Dot(delta, fwd) * weight);
                    height = Mathf.Max(height, frontHeights[i] * (0.67f + weight * 0.33f));
                }
                float bend = (0.11f + 0.23f * (1f - x * x)) * height;
                Vector3 baseP = centroidFoot + right * (x * domeR) + toward * (near + bend);
                int k = 2 * j;
                frontArc.V[k] = baseP + Vector3.up * 0.014f;
                frontArc.V[k + 1] = baseP + Vector3.up * (height * 1.44f);
                frontArc.C[k] = frontArc.C[k + 1] = new Color32(255, 255, 255, 255);
            }
            frontArc.Mesh.vertices = frontArc.V;
            frontArc.Mesh.colors32 = frontArc.C;
            frontArc.Mesh.RecalculateBounds();
            float capEmit = 0f, capFireEmit = 0f, baseEmit = 0f, groundEmit = 0f;
            float elapsed = 0f;
            bool boomed = false;
            while (elapsed < totalDur)
            {
                float dt = Time.deltaTime * spd;
                elapsed += Time.deltaTime;
                float t = elapsed * spd;
                float st = t - boom;
                float pre = SmoothStep01(0.02f, boom, t) * (1f - SmoothStep01(boom, boom + 0.10f, t));
                float post = SmoothStep01(boom - 0.02f, boom + 0.12f, t) * (1f - SmoothStep01(1.30f, 1.88f, t));
                coreTf.localScale = Vector3.one * (Mathf.Lerp(0.4f, 1.6f, pre) * scl);
                coreMat.SetFloat(AfAlphaId, pre * 0.7f);
                groundGlowMat.SetFloat(AfAlphaId, (pre * 0.4f + post) * 0.34f);

                if (st >= 0f)
                {
                    if (!domeGo.activeSelf) domeGo.SetActive(true);
                    float grow = AfEaseOut3(Mathf.Clamp01(st / 0.30f));
                    domeGo.transform.localScale = new Vector3(domeR, domeH, domeDepth) * Mathf.Lerp(0.12f, 1f, grow) * (1f + 0.04f * SmoothStep01(0.3f, 1.3f, st));
                    float der = SmoothStep01(0.88f, 1.44f, st);
                    var domeState = new Vector4(grow, der, 1.08f, 0.7f);
                    float domeAlpha = 1f - SmoothStep01(1.36f, 1.46f, st);
                    domeMat.SetVector(AfP1Id, domeState);
                    domeMat.SetFloat(AfAlphaId, domeAlpha);
                    farDomeMat.SetVector(AfP1Id, domeState);
                    farDomeMat.SetFloat(AfAlphaId, domeAlpha * 0.84f);
                    colMat.SetVector(AfP1Id, new Vector4(AfEaseOut3(Mathf.Clamp01(st / 0.22f)), SmoothStep01(0.55f, 1.05f, st), 0.6f, 0.55f));
                    colMat.SetFloat(AfAlphaId, st < 1.10f ? 1f : 0f);
                    crackMat.SetVector(AfP1Id, new Vector4(AfEaseOut3(Mathf.Clamp01(st / 0.32f)) * 1.15f, SmoothStep01(0.95f, 1.44f, st), 1.0f,
                        0.9f * (1f - SmoothStep01(0.25f, 0.45f, st))));
                    crackMat.SetFloat(AfAlphaId, st < 1.46f ? 1f : 0f);
                    float sw1 = AfEaseOut3(Mathf.Clamp01((st - 0.02f) / 0.40f));
                    SetShock(shock1, sw1, SmoothStep01(0.30f, 0.70f, st), st > 0.02f && st < 0.75f);
                    float sw2 = AfEaseOut3(Mathf.Clamp01((st - 0.08f) / 0.44f));
                    SetShock(shock2, sw2, SmoothStep01(0.36f, 0.80f, st), st > 0.08f && st < 0.85f);

                    // 蘑菇云：柱顶翻出一大朵积云（被下方火柱照成橙红），云里裹着火舌往两侧卷
                    Vector3 capRise = Vector3.up * (colH * Mathf.Lerp(0.86f, 0.97f, SmoothStep01(0f, 0.7f, st)));
                    if (st >= 0.12f && st < 0.60f)
                    {
                        capEmit += (st < 0.25f ? 96f : 22f) * dt;
                        while (capEmit >= 1f)
                        {
                            capEmit -= 1f;
                            float sx = (capSmoke.Cursor % 2 == 0 ? -1f : 1f) * LfRand(0.03f, 1f);
                            Vector3 p0 = capBase + capRise + right * (sx * 122f * px) + Vector3.up * ((LfRand(-15f, 31f) - sx * sx * 19f) * pv);
                            LfEmit(capSmoke, p0, right * (sx * 70f * px) + Vector3.up * (LfRand(20f, 60f) * pv), LfRand(155f, 193f) * px, 1.14f,
                                LfRand(1.0f, 1.3f), LfRand(0.85f, 1.0f) * (1f - 0.3f * Mathf.Abs(sx)), 0f, 0.6f);
                        }
                    }
                    if (st >= 0.10f && st < 0.90f)
                    {
                        capFireEmit += 45f * dt;
                        while (capFireEmit >= 1f)
                        {
                            capFireEmit -= 1f;
                            float sx = LfRand(-1f, 1f);
                            Vector3 d = (right * (sx * 0.6f) + Vector3.up).normalized;
                            LfEmit(capFire, fireBase + capRise + right * (sx * 130f * px) - Vector3.up * (LfRand(40f, 83f) * pv), d * (LfRand(100f, 170f) * px),
                                LfRand(56f, 97f) * px, LfRand(1.06f, 1.4f), LfRand(0.30f, 0.44f), LfRand(0.57f, 0.77f), 0.5f);
                        }
                    }
                    if (st < 0.96f)
                    {
                        groundEmit += (190f - 75f * st) * dt;
                        while (groundEmit >= 1f)
                        {
                            groundEmit -= 1f;
                            float side = (groundFire.Cursor & 1) == 0 ? -1f : 1f;
                            Vector3 dir = right * side + fwd * LfRand(-0.35f, 0.28f);
                            Vector3 p = domeC + dir * (domeR * LfRand(0.04f, 0.20f)) + Vector3.up * 0.045f;
                            var v = dir * (domeR * LfRand(0.68f, 1.62f)) + Vector3.up * (domeH * LfRand(0.06f, 0.29f));
                            LfEmit(groundFire, p, v, px * LfRand(58f, 132f), LfRand(0.46f, 0.84f),
                                LfRand(0.18f, 0.34f), LfRand(0.78f, 1f), 1f);
                        }
                    }
                    // 穹顶脚下：一圈火苗沿穹壁往上舔
                    if (st >= 0.06f && st < 1.10f)
                    {
                        baseEmit += 238f * dt;
                        while (baseEmit >= 1f)
                        {
                            baseEmit -= 1f;
                            float a = LfRand(0f, Mathf.PI * 2f);
                            Vector3 d = right * Mathf.Cos(a) + fwd * Mathf.Sin(a) * 0.62f;
                            bool inside = LfRand(0f, 1f) < 0.83f;
                            float rr = inside ? LfRand(0.11f, 0.39f) : LfRand(0.91f, 1.0f);
                            Vector3 p0 = domeC + d * (domeR * grow * rr) + Vector3.up * 0.05f;
                            bool fr = Mathf.Sin(a) < -0.3f;
                            LfEmit(sparks, p0, (Vector3.up * LfRand(0.75f, 2.6f) + d * LfRand(0.42f, 1.72f)) * domeH,
                                LfRand(23f, 52f) * px, LfRand(0.32f, 0.95f), LfRand(0.35f, 0.82f), 1f, 1f);
                            if (inside)
                            {
                                // 热流从最后排背后向两翼翻开，中轴处保持低矮，前景只飞溅小火星。
                                float x = Mathf.Cos(a);
                                Vector3 fan = right * (x * LfRand(0.74f, 1.68f)) + Vector3.up * (LfRand(0.16f, 0.88f) * Mathf.Abs(x));
                                Vector3 origin = domeC + fwd * (backDepth * (1f - 0.76f * Mathf.Abs(x)) + 0.08f) + right * (x * domeR * rr * grow);
                                LfEmit(baseFl, origin, fan * domeH, LfRand(78f, 155f) * px,
                                    LfRand(0.57f, 0.78f), LfRand(0.26f, 0.43f), LfRand(0.81f, 0.99f), 1f);
                            }
                            else
                                LfEmit(baseFl, p0, Vector3.up * (domeH * LfRand(1.0f, 1.8f)) - d * (domeH * 0.5f),
                                    LfRand(40f, 72f) * px * (fr ? 0.7f : 1f), LfRand(0.48f, 0.6f), LfRand(0.24f, 0.36f), LfRand(0.78f, 0.90f), 1f);
                        }
                    }
                }
                front.SetVector(AfP1Id, new Vector4(0f, 0.98f, 1f, st));
                front.SetFloat(AfAlphaId, SmoothStep01(0f, 0.09f, st) * (1f - SmoothStep01(0.76f, 1.10f, st)));
                LfUpdateFlames(capSmoke, dt, cam, 0.95f);
                LfUpdateFlames(capFire, dt, cam, 0.70f);
                LfUpdateFlames(baseFl, dt, cam, 0.91f);
                LfUpdateFlames(groundFire, dt, cam, 0.86f * post);
                LfUpdateFlames(sparks, dt, cam, 1f - SmoothStep01(1.12f, 1.46f, st));

                if (!boomed && elapsed >= boomAt)
                {
                    boomed = true;
                    if (stage != null)
                    {
                        stage.TriggerCameraShake(0.20f, 0.42f / spd);
                        stage.PulseVfxRimAround(centroidCenter, AfLightOrange, domeR * 2.2f, 1.2f / spd, 1.6f);
                        stage.PulseCinematicPostFx(0.10f, 0.012f, 0.06f, 0.05f, 0.55f / spd);
                        stage.PulseSkyFlash(new Color(1f, 0.62f, 0.32f, 1f), 0.16f, 0.14f / spd);
                    }
                }
                if (stage != null)
                {
                    stage.SetDynamicVfxLight(0, centroidFoot + new Vector3(0f, 0.5f, -1.0f), AfLightOrange, 4.6f * (pre + post), 13f, 0.14f);
                    stage.SetDynamicVfxLight(1, centroidFoot + new Vector3(0f, 2.0f * scl, -1.6f), AfLightGold, 4.6f * post, 13f, 0.14f);
                }
                yield return null;
            }
            LfDestroyMeshes(meshes);
            AfDestroy(stage, root, owned, true);
        }
    }
}
