using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>
    /// Batch A 活火：火焰主体用真 3D 结构 + 实时燃烧着色器（HD2DLivingFire）+ 自己会扭动冷却的火苗粒子，
    /// 设计图只用来定尺寸、位置、配色和层次（按出招瞬间的镜头把定稿图像素换算成世界尺寸）。
    ///   - 火柱：竖直面片，柱内亮纹和两侧火舌一直往上窜，升起 / 自底向顶断流都是噪声驱动；
    ///   - 火带：沿 3D 路径（螺旋 / 龙卷）生成、始终正对镜头的带子，火流沿带子前进，上沿不断窜出火舌，
    ///           带子在角色身后的半圈画在柱芯后面、身前的半圈盖住角色，真的“缠”在目标身上；
    ///   - 地面火盘：贴在地上的熔岩盘，从中心推开一道冲击前沿，外沿是被火舌撕开的亮环；
    ///   - 火苗粒子：世界空间的粒子，每颗都是一朵会扭动、分叉、由黄变红、最后碎裂熄灭的火舌，
    ///           朝向跟着屏幕上的运动方向，受浮力 / 阻力 / 旋流驱动；
    ///   - 烟团粒子：赛璐璐暗烟，底部被火光照亮。
    /// </summary>
    public sealed partial class HD2DBattleVfxSystem
    {
        private Shader _livingFireShader;
        private Texture2D _lfDetail;
        private static readonly int LfDetailId = Shader.PropertyToID("_FireDetail");
        private static readonly int LfAxisId = Shader.PropertyToID("_UprightAxis");
        private static readonly int LfCullId = Shader.PropertyToID("_Cull");
        private static readonly int LfP3Id = Shader.PropertyToID("_P3");

        private Material LfMaterial(string name, float mode, int queue, float spd, List<Material> owned, float? seed = null)
        {
            if (_livingFireShader == null)
                _livingFireShader = FindOrLoadShader("RainbowEngine/HD2DLivingFire", "HD2DLivingFire", _animeFireShader);
            var m = new Material(_livingFireShader) { name = name, renderQueue = queue };
            if (_lfDetail == null) _lfDetail = Resources.Load<Texture2D>("VFX/LivingFire/lf_detail");
            if (_lfDetail != null) m.SetTexture(LfDetailId, _lfDetail);
            m.SetFloat(AfModeId, mode);
            m.SetFloat(AfSeedId, seed ?? UnityEngine.Random.Range(0f, 40f));
            m.SetFloat(AfAlphaId, 1f);
            m.SetFloat(AfSpeedId, spd);
            owned.Add(m);
            return m;
        }

        // =====================================================================
        // 尺寸换算：定稿图像素 → 世界
        // =====================================================================

        private struct LfScale
        {
            public float H, V;  // 每个定稿图像素对应的世界长度（横向 / 竖向）
        }

        private static LfScale LfScaleOf(AfProjector pj, Vector2 refFoot, float plane)
        {
            Vector3 a = pj.Unproject(refFoot + new Vector2(0f, -40f), plane);
            Vector3 b = pj.Unproject(refFoot + new Vector2(100f, -40f), plane);
            Vector3 c = pj.Unproject(refFoot + new Vector2(0f, -140f), plane);
            return new LfScale { H = (b - a).magnitude / 100f, V = Mathf.Abs(c.y - a.y) / 100f };
        }

        // =====================================================================
        // 火柱：底部为支点、绕竖直轴正对镜头的面片
        // =====================================================================

        private Mesh _lfColumnMesh;

        private Mesh LfColumnMesh()
        {
            if (_lfColumnMesh != null) return _lfColumnMesh;
            const int seg = 12;
            var v = new Vector3[(seg + 1) * 2];
            var uv = new List<Vector4>((seg + 1) * 2);
            var n = new Vector3[(seg + 1) * 2];
            var tri = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float y = (float)i / seg;
                v[i * 2] = new Vector3(-0.5f, y, 0f);
                v[i * 2 + 1] = new Vector3(0.5f, y, 0f);
                uv.Add(new Vector4(0f, y, 0f, 0f));
                uv.Add(new Vector4(1f, y, 0f, 0f));
                n[i * 2] = n[i * 2 + 1] = Vector3.back;
                if (i < seg)
                {
                    int k = i * 6, b = i * 2;
                    tri[k] = b; tri[k + 1] = b + 2; tri[k + 2] = b + 1;
                    tri[k + 3] = b + 1; tri[k + 4] = b + 2; tri[k + 5] = b + 3;
                }
            }
            _lfColumnMesh = new Mesh { name = "LfColumn" };
            _lfColumnMesh.vertices = v;
            _lfColumnMesh.SetUVs(0, uv);
            _lfColumnMesh.normals = n;
            _lfColumnMesh.colors32 = Array.ConvertAll(v, _ => new Color32(255, 255, 255, 255));
            _lfColumnMesh.triangles = tri;
            _lfColumnMesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(1f, 1f, 1f));
            return _lfColumnMesh;
        }

        private Transform LfAddColumn(Transform root, string name, Material mat, Vector3 baseWorld, float width, float height, Camera cam)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = baseWorld;
            mat.SetVector(LfAxisId, new Vector4(baseWorld.x, baseWorld.y, baseWorld.z, 1f));
            Vector3 f = cam != null ? cam.transform.forward : Vector3.forward;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            go.transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
            go.transform.localScale = new Vector3(width, height, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = LfColumnMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        // =====================================================================
        // 火带：沿 3D 路径、正对镜头的带子（一份网格，前后两半各用一个材质画）
        // =====================================================================

        private sealed class LfRibbon
        {
            public Mesh Mesh;
            public int Segs;
            public Vector3[] V;
            public List<Vector4> Uv;
            public Color32[] C;
            public Material Back, Front;
        }

        private LfRibbon LfAddRibbon(Transform root, string name, int segs, Material back, Material front)
        {
            // 同一条火带的前后半段必须采样同一股火流。
            if (back != null && front != null) front.SetFloat(AfSeedId, back.GetFloat(AfSeedId));
            var r = new LfRibbon
            {
                Segs = segs, V = new Vector3[(segs + 1) * 2], Uv = new List<Vector4>((segs + 1) * 2),
                C = new Color32[(segs + 1) * 2], Back = back, Front = front,
            };
            var tri = new int[segs * 6];
            var n = new Vector3[(segs + 1) * 2];
            for (int i = 0; i <= segs; i++)
            {
                float s = (float)i / segs;
                r.Uv.Add(new Vector4(s, 0f, 0f, 0f));
                r.Uv.Add(new Vector4(s, 1f, 0f, 0f));
                n[i * 2] = n[i * 2 + 1] = Vector3.back;
                if (i < segs)
                {
                    int k = i * 6, b = i * 2;
                    tri[k] = b; tri[k + 1] = b + 2; tri[k + 2] = b + 1;
                    tri[k + 3] = b + 1; tri[k + 4] = b + 2; tri[k + 5] = b + 3;
                }
            }
            r.Mesh = new Mesh { name = "LfRibbon_" + name };
            r.Mesh.MarkDynamic();
            r.Mesh.vertices = r.V;
            r.Mesh.normals = n;
            r.Mesh.SetUVs(0, r.Uv);
            r.Mesh.colors32 = r.C;
            r.Mesh.triangles = tri;
            r.Mesh.bounds = new Bounds(root.position, Vector3.one * 100f);
            foreach (var mat in new[] { back, front })
            {
                if (mat == null) continue;
                var go = new GameObject(name + (mat == back ? "_Back" : "_Front"));
                go.transform.SetParent(root, false);
                go.transform.position = Vector3.zero;
                go.transform.rotation = Quaternion.identity;
                go.AddComponent<MeshFilter>().sharedMesh = r.Mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return r;
        }

        /// <summary>
        /// 按路径重建带子：path(s) 为世界坐标，width 为带子总宽（火芯 + 上沿火舌的空间），
        /// axis 为“前后”判定的竖直中轴（带子在轴靠镜头一侧 = 前半）。
        /// </summary>
        private static void LfUpdateRibbon(LfRibbon r, Func<float, Vector3> path, Func<float, float> width, Vector3 axis, Camera cam,
            float keepClearY = float.NegativeInfinity, float keepClearAlpha = 1f, bool outward = false)
        {
            Vector3 camPos = cam.transform.position;
            Vector3 camF = cam.transform.forward;
            camF.y = 0f;
            camF = camF.sqrMagnitude > 1e-4f ? camF.normalized : Vector3.forward;
            // 沿切线保持法线朝向连续，月牙在起点选定外沿。逐点强制向上会在每次转弯时交换两边，切断火带。
            float orientation = 1f;
            float ds = 1f / r.Segs;
            for (int i = 0; i <= r.Segs; i++)
            {
                float s = i * ds;
                Vector3 p = path(s);
                Vector3 tan = path(Mathf.Min(1f, s + ds * 0.5f)) - path(Mathf.Max(0f, s - ds * 0.5f));
                Vector3 view = (p - camPos).normalized;
                Vector3 side = Vector3.Cross(tan, view);
                side = side.sqrMagnitude > 1e-8f ? side.normalized : Vector3.up;
                // 火舌一侧：默认朝上；outward = 朝背离 axis 的方向（月牙火刃的外沿）
                if (i == 0 && outward && Vector3.Dot(side, p - axis) < 0f) orientation = -1f;
                side *= orientation;
                float w = width(s) * (outward ? 1f : 1f - 0.45f * Mathf.Abs(Vector3.Dot(side, cam.transform.right)));
                r.V[i * 2] = p - side * (w * 0.5f);
                r.V[i * 2 + 1] = p + side * (w * 0.5f);
                Vector3 radial = p - new Vector3(axis.x, p.y, axis.z);
                float front = radial.sqrMagnitude > 1e-6f ? 0.5f - 0.5f * Vector3.Dot(radial.normalized, camF) : 0.5f;
                // 身前半圈经过目标身体高度的那一段调淡，目标始终看得清
                float al = 1f;
                if (p.y < keepClearY) al = Mathf.Lerp(1f, keepClearAlpha, SmoothStep01(0.45f, 0.75f, front) * SmoothStep01(keepClearY, keepClearY - 0.25f, p.y));
                var c = new Color32(255, (byte)Mathf.Clamp(Mathf.RoundToInt(front * 255f), 0, 255), 0,
                    (byte)Mathf.Clamp(Mathf.RoundToInt(al * 255f), 0, 255));
                r.C[i * 2] = c;
                r.C[i * 2 + 1] = c;
            }
            r.Mesh.vertices = r.V;
            r.Mesh.colors32 = r.C;
        }

        // =====================================================================
        // 火苗 / 烟团粒子（世界空间，CPU 模拟，一层一个动态网格）
        // =====================================================================

        private struct LfP
        {
            public Vector3 Pos, Vel;
            public float Size, Aspect, Life, Age, Seed, Heat, Lean, Rot, Spin, Grow;
            public bool Alive;
        }

        private sealed class LfFlames
        {
            public Mesh Mesh;
            public Material Mat;
            public LfP[] P;
            public int Cursor;
            public float Buoy;          // 向上加速度（世界单位 / 秒²）
            public float Drag;          // 阻力（1 / 秒）
            public float Swirl;         // 绕 Axis 的角速度（弧度 / 秒，+ 逆时针俯视）
            public float Inward;        // 向轴心收拢的速度（世界单位 / 秒，负值向外）
            public Vector3 Axis;
            public float Turb;          // 横向乱流强度（世界单位 / 秒）
            public bool Smoke, Upright;
            public Vector3[] V;
            public List<Vector4> Uv;
            public Color32[] C;
        }

        private LfFlames LfAddFlames(Transform root, string name, Material mat, int cap)
        {
            var f = new LfFlames
            {
                Mat = mat, P = new LfP[cap], V = new Vector3[cap * 4], Uv = new List<Vector4>(cap * 4), C = new Color32[cap * 4],
                Smoke = mat != null && mat.GetFloat(AfModeId) > 3.5f && mat.GetFloat(AfModeId) < 4.5f,
            };
            var tri = new int[cap * 6];
            var n = new Vector3[cap * 4];
            for (int k = 0; k < cap; k++)
            {
                for (int c = 0; c < 4; c++) { f.Uv.Add(Vector4.zero); n[k * 4 + c] = Vector3.back; }
                tri[k * 6 + 0] = k * 4 + 0; tri[k * 6 + 1] = k * 4 + 2; tri[k * 6 + 2] = k * 4 + 1;
                tri[k * 6 + 3] = k * 4 + 1; tri[k * 6 + 4] = k * 4 + 2; tri[k * 6 + 5] = k * 4 + 3;
            }
            f.Mesh = new Mesh { name = "LfFlames_" + name, indexFormat = IndexFormat.UInt32 };
            f.Mesh.MarkDynamic();
            f.Mesh.vertices = f.V;
            f.Mesh.normals = n;
            f.Mesh.SetUVs(0, f.Uv);
            f.Mesh.colors32 = f.C;
            f.Mesh.triangles = tri;
            f.Mesh.bounds = new Bounds(root.position, Vector3.one * 100f);
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = f.Mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return f;
        }

        /// <summary>size = 火苗长度（世界单位），aspect = 宽 / 长，heat = 初始热度 0..1，lean = 朝向跟随运动方向的程度。</summary>
        private static void LfEmit(LfFlames f, Vector3 pos, Vector3 vel, float size, float aspect, float life, float heat, float lean, float grow = 0.6f)
        {
            var P = f.P;
            for (int n = 0; n < P.Length; n++)
            {
                int i = (f.Cursor + n) % P.Length;
                if (P[i].Alive) continue;
                f.Cursor = (i + 1) % P.Length;
                P[i] = new LfP
                {
                    Alive = true, Pos = pos, Vel = vel, Size = size, Aspect = aspect, Life = Mathf.Max(0.05f, life), Age = 0f,
                    Seed = UnityEngine.Random.value, Heat = heat, Lean = lean, Rot = UnityEngine.Random.Range(-180f, 180f),
                    Spin = UnityEngine.Random.Range(-40f, 40f), Grow = grow,
                };
                return;
            }
        }

        private static void LfUpdateFlames(LfFlames f, float dt, Camera cam, float alphaMul = 1f)
        {
            Vector3 cr = cam.transform.right, cu = cam.transform.up;
            var P = f.P;
            for (int i = 0; i < P.Length; i++)
            {
                int v0 = i * 4;
                if (!P[i].Alive)
                {
                    f.C[v0].a = f.C[v0 + 1].a = f.C[v0 + 2].a = f.C[v0 + 3].a = 0;
                    f.V[v0 + 1] = f.V[v0 + 2] = f.V[v0 + 3] = f.V[v0];
                    continue;
                }
                ref var p = ref P[i];
                p.Age += dt;
                if (p.Age >= p.Life)
                {
                    p.Alive = false;
                    f.C[v0].a = f.C[v0 + 1].a = f.C[v0 + 2].a = f.C[v0 + 3].a = 0;
                    continue;
                }
                float a = p.Age / p.Life;
                p.Vel += Vector3.up * (f.Buoy * dt);
                p.Vel /= 1f + f.Drag * dt;
                if (f.Turb > 0f)
                {
                    float ph = p.Seed * 40f + p.Age * 7f;
                    p.Vel += new Vector3(Mathf.Sin(ph), 0f, Mathf.Cos(ph * 1.3f)) * (f.Turb * dt * 6f);
                }
                Vector3 move = p.Vel;
                if (f.Swirl != 0f || f.Inward != 0f)
                {
                    Vector3 rv = p.Pos - f.Axis;
                    rv.y = 0f;
                    if (rv.sqrMagnitude > 1e-6f)
                    {
                        Vector3 tang = Vector3.Cross(Vector3.up, rv);
                        move += tang * f.Swirl - rv.normalized * f.Inward;
                    }
                }
                p.Pos += move * dt;
                p.Rot += p.Spin * dt;

                float sz;
                float ang;
                if (f.Smoke)
                {
                    sz = p.Size * (0.75f + p.Grow * a * 0.6f);
                    ang = f.Upright ? 0f : p.Rot * Mathf.Deg2Rad;
                }
                else
                {
                    sz = p.Size * (0.5f + 0.5f * SmoothStep01(0f, 0.22f, a)) * (1f - 0.3f * SmoothStep01(0.65f, 1f, a));
                    float vx = Vector3.Dot(move, cr), vy = Vector3.Dot(move, cu);
                    float va = (vx * vx + vy * vy) > 1e-6f ? Mathf.Atan2(-vx, vy) : 0f;
                    ang = va * p.Lean + (p.Seed - 0.5f) * 0.3f;
                }
                float hl = sz * 0.5f, hw = hl * p.Aspect;
                float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                float fade = SmoothStep01(0f, 0.06f, a) * (1f - SmoothStep01(0.86f, 1f, a)) * alphaMul;
                byte bh = (byte)Mathf.Clamp(Mathf.RoundToInt(p.Heat * 255f), 0, 255);
                byte ba = (byte)Mathf.Clamp(Mathf.RoundToInt(fade * 255f), 0, 255);
                var col = new Color32(bh, 0, 0, ba);
                for (int c = 0; c < 4; c++)
                {
                    float lx = (c & 1) == 0 ? -1f : 1f;
                    float ly = (c & 2) == 0 ? -1f : 1f;
                    float x = lx * hw, y = ly * hl;
                    float rx = x * cs - y * sn, ry = x * sn + y * cs;
                    // 火苗以根部为中心偏下一点：视觉上火根在发射点，火尖往运动方向伸出去
                    f.V[v0 + c] = p.Pos + cr * rx + cu * ry + (f.Smoke ? Vector3.zero : (cr * (-sn) + cu * cs) * (hl * 0.45f));
                    f.Uv[v0 + c] = new Vector4(lx, ly, p.Seed, a);
                    f.C[v0 + c] = col;
                }
            }
            f.Mesh.vertices = f.V;
            f.Mesh.SetUVs(0, f.Uv);
            f.Mesh.colors32 = f.C;
        }

        private LfFlames LfCinders(Transform root, int capacity, float spd, List<Material> owned, List<Mesh> meshes)
        {
            var mat = LfMaterial("Lf_Cinders", 7f, (int)RenderQueue.Transparent + 39, spd, owned);
            var sparks = LfAddFlames(root, "HotCinders", mat, capacity);
            meshes.Add(sparks.Mesh);
            return sparks;
        }

        // 角色平面向远处倾斜，柱芯必须避开头顶和受击后仰的范围。
        private static float LfRearClearance(HD2DBattleActorView actor, float height, Vector3 fwd)
        {
            float depth = Mathf.Max(0.40f, 0.30f * height);
            if (actor != null)
            {
                float tilt = Mathf.Abs(Vector3.Dot(actor.transform.up, fwd)) * actor.BillboardHeight;
                float yaw = Mathf.Abs(Vector3.Dot(actor.transform.right, fwd)) * actor.BillboardWidth * 0.5f;
                depth = Mathf.Max(depth, tilt + yaw);
            }
            return depth + 0.17f;
        }

        // 贴着目标近侧的弧形火浪。从两侧向身前弯曲，保留角色的深度测试。
        private Material LfAddContactFire(Transform root, Camera cam, Vector3 foot, Vector3 center,
            HD2DBattleActorView actor, float px, float strength, float drift, float spread,
            float spd, List<Material> owned, List<Mesh> meshes)
        {
            float h = actor != null ? actor.BillboardHeight : 2f * (center.y - foot.y);
            h = Mathf.Clamp(h, 56f * px, 163f * px);
            float width = actor != null ? actor.BillboardWidth : h * 0.86f;
            float radius = Mathf.Clamp(Mathf.Max(width * 0.63f, h * 0.46f), 43f * px, 102f * px);
            float depth = Mathf.Min(radius * 0.49f, h * 0.37f);
            float lift = actor != null ? Mathf.Clamp(actor.FootWorldPos.y - foot.y, 0f, h * 0.50f) : 0f;
            float seed = Mathf.Repeat(foot.x * 4.27f + foot.z * 3.69f, 17f);
            var mat = LfMaterial("Lf_ContactFire", 8f, (int)RenderQueue.Transparent + 36, spd, owned, seed);
            mat.SetVector(AfP0Id, new Vector4(1.12f, drift, spread, strength));
            mat.SetFloat(AfAlphaId, 0f);
            var arc = LfAddRibbon(root, "ContactFire", 44, null, mat);
            meshes.Add(arc.Mesh);
            Vector3 toward = cam.orthographic ? -cam.transform.forward : cam.transform.position - foot;
            toward.y = 0f;
            toward = toward.sqrMagnitude > 1e-6f ? toward.normalized : Vector3.back;
            Vector3 side = Vector3.Cross(toward, Vector3.up);
            for (int i = 0; i <= arc.Segs; i++)
            {
                float u = i / (float)arc.Segs;
                float angle = (u - 0.5f) * 2.62f;
                float x = Mathf.Sin(angle), z = Mathf.Cos(angle);
                Vector3 offset = side * (x * radius) + toward * (z * depth);
                // 弧面预留火舌越过头顶的空间。实际波峰和退火由着色器控制。
                float top = lift + h * (1.48f - x * x * 0.11f);
                int j = i * 2;
                arc.V[j] = foot + offset + Vector3.up * (0.012f + h * 0.034f * Mathf.Sin(seed + u * 15f));
                arc.V[j + 1] = foot + offset * (1.0f + spread) + Vector3.up * top;
                arc.C[j] = arc.C[j + 1] = new Color32(255, 255, 255, 255);
            }
            arc.Mesh.vertices = arc.V;
            arc.Mesh.colors32 = arc.C;
            arc.Mesh.RecalculateBounds();
            return mat;
        }

        private static void LfDestroyMeshes(List<Mesh> meshes)
        {
            for (int i = 0; i < meshes.Count; i++) if (meshes[i] != null) Destroy(meshes[i]);
            meshes.Clear();
        }

        private static float LfRand(float a, float b) => UnityEngine.Random.Range(a, b);

        // =====================================================================
        // 03. 三级火焰 fire_pillar —— 熔岩地盘推开 → 白金炎柱冲天 + 双螺旋火带缠身 → 自底向顶断流升烬
        //     1.42s，命中 0.24s
        // =====================================================================
        private IEnumerator PlayLivingFirePillarRoutine(
            Vector3 footWorldPos, Vector3 centerWorldPos, float scaleMultiplier, float speedScale)
        {
            EnsureBatchAFireExplosionResources();
            float spd = Mathf.Max(0.5f, speedScale);
            float scl = Mathf.Clamp(scaleMultiplier, 0.85f, 1.2f);
            const float hit = 0.24f, total = 1.42f;
            float totalDur = total / spd, hitAt = hit / spd;
            Camera cam = Camera.main;
            var stage = UnityEngine.Object.FindAnyObjectByType<HD2DBattleStage>();
            var actor = LfFindActor(stage, footWorldPos);
            footWorldPos = LfBlastFloor(stage, footWorldPos);
            var root = new GameObject("BattleVFX_BatchA_FirePillarLv3");
            root.transform.SetParent(transform, false);
            root.transform.position = footWorldPos;
            var owned = new List<Material>(16);
            var meshes = new List<Mesh>(8);
            if (cam == null) { Destroy(root); yield break; }

            Vector2 refFoot = new Vector2(262.7f, 474f);
            var pj = AfMakeProjector(footWorldPos, refFoot, footWorldPos);
            var u = LfScaleOf(pj, refFoot, 0.15f);
            Vector3 fwd = pj.Fwd, right = pj.Right;
            float actorH = actor != null ? actor.BillboardHeight : 2f * (centerWorldPos.y - footWorldPos.y);
            Vector3 axis = footWorldPos + fwd * 0.15f;
            // 柱芯沿镜头射线后移，屏幕中轴保持在原处。前景火带仍围绕目标旋转。
            Vector3 viewRay = cam.orthographic ? cam.transform.forward : (axis - cam.transform.position).normalized;
            float setback = LfRearClearance(actor, actorH, fwd) / Mathf.Max(0.40f, Vector3.Dot(viewRay, fwd));
            Vector3 coreBase = axis + viewRay * setback;
            var axisWS = new Vector4(axis.x, axis.y, axis.z, 1f);

            // 尺寸（定稿图像素 → 世界）：柱宽约 124px，螺旋自下向上收拢，外沿的冲击波单独扩散
            float colW = 131f * u.H * scl;
            float colH = 600f * u.V;
            float helixR = 94f * u.H * scl;
            float helixH = 435f * u.V;
            float ribbonW = 93f * u.H * scl;
            float discR = 245f * u.H * scl;
            float px = u.H * scl; // 一个定稿图像素的世界长度（粒子尺寸用）

            // ---- 贴地暖光池 + 柱后柔光（照亮石壁与水晶） ----
            var groundGlowMat = AfAddGlow(root.transform, "GroundPool", new Vector3(0f, 0.035f, 0f), Quaternion.Euler(90f, 0f, 0f),
                new Vector3(3.7f, 4.6f, 1f) * discR, new Vector4(1f, 0.132f, 0.026f, 1f), 1.63f, 0.15f, (int)RenderQueue.Transparent + 19, owned, out _);
            var backGlowMat = AfAddGlow(root.transform, "BackGlow", root.transform.InverseTransformPoint(coreBase + fwd * 0.15f + Vector3.up * colH * 0.42f),
                AfUpright(), new Vector3(colW * 4.2f, colH * 1.2f, 1f), AfWarmGlow, 1.4f, 0.15f, (int)RenderQueue.Transparent + 21, owned, out _);

            // ---- 地面熔岩盘 ----
            var discMat = LfMaterial("Lf_PillarDisc", 2f, (int)RenderQueue.Transparent + 22, spd, owned);
            discMat.SetVector(AfP0Id, new Vector4(0.81f, 0.019f, 1.0f, 0.5f));
            discMat.SetVector(LfP3Id, new Vector4(4f, 0f, 0f, 0f));
            discMat.SetVector(AfP2Id, new Vector4(1.35f, 0.70f, 0.27f, 1f));
            CreateQuadLayer(root.transform, "LavaDisc", discMat, new Vector3(0f, 0.018f, 0f), Quaternion.Euler(90f, 0f, 0f),
                new Vector3(1f, 0.70f, 1f) * (discR * 2f / 0.84f));

            // ---- 白金炎柱（在目标身后） ----
            var colMat = LfMaterial("Lf_PillarCore", 0f, (int)RenderQueue.Transparent + 31, spd, owned);
            colMat.SetVector(AfP0Id, new Vector4(colH / colW, 2.6f, 4.6f, 0.045f));
            colMat.SetVector(AfP2Id, new Vector4(1.29f, 0.85f, 0.48f, 0f));
            LfAddColumn(root.transform, "PillarCore", colMat, coreBase, colW, colH, cam);

            // ---- 双螺旋火带（身后半圈在柱芯后，身前半圈盖住目标） ----
            var ribbons = new LfRibbon[2];
            var ribBack = new Material[2];
            var ribFront = new Material[2];
            for (int k = 0; k < 2; k++)
            {
                ribBack[k] = LfMaterial("Lf_HelixBack" + k, 1f, (int)RenderQueue.Transparent + 30, spd, owned);
                ribFront[k] = LfMaterial("Lf_HelixFront" + k, 1f, (int)RenderQueue.Transparent + 35, spd, owned);
                foreach (var m in new[] { ribBack[k], ribFront[k] })
                {
                    m.SetVector(AfP0Id, new Vector4(helixH * 3.0f / ribbonW, 3.4f, 0.80f, 1.9f));
                    m.SetVector(AfP2Id, new Vector4(1.08f, 0.91f, -0.04f, 0.35f));
                    m.SetVector(LfP3Id, new Vector4(4f, 0f, 0f, 0f));
                    m.SetVector(LfAxisId, axisWS);
                }
                ribbons[k] = LfAddRibbon(root.transform, "Helix" + k, 120, ribBack[k], ribFront[k]);
                meshes.Add(ribbons[k].Mesh);
            }
            float turns = 1.36f;
            float helixPhase0 = 0.28f;
            // 镜头偏离目标正面时，沿视线安排火带纵深，避免绕回远侧时投影折返。
            Vector3 depthDir = viewRay;
            float slope = Vector3.Dot(Vector3.up, depthDir);
            depthDir = (depthDir - Vector3.up * slope * 0.37f).normalized;

            // ---- 火苗粒子 ----
            var flameMat = LfMaterial("Lf_PillarFlames", 3f, (int)RenderQueue.Transparent + 33, spd, owned);
            flameMat.SetVector(AfP0Id, new Vector4(0.55f, 1.6f, 1.0f, 0.55f));
            flameMat.SetVector(LfAxisId, axisWS);
            var rise = LfAddFlames(root.transform, "PillarFlames", flameMat, 360);
            rise.Buoy = colH * 0.5f; rise.Drag = 0.8f; rise.Turb = 0.25f;
            rise.Axis = coreBase; rise.Swirl = 1.2f;
            meshes.Add(rise.Mesh);
            var groundMat = LfMaterial("Lf_PillarGroundFlames", 3f, (int)RenderQueue.Transparent + 34, spd, owned);
            groundMat.SetVector(AfP0Id, new Vector4(0.45f, 1.4f, 1.0f, 0.5f));
            groundMat.SetVector(LfP3Id, new Vector4(0.25f, 3f, 0f, 0f));
            var ground = LfAddFlames(root.transform, "GroundFlames", groundMat, 220);
            ground.Drag = 2.2f; ground.Buoy = 1.2f;
            meshes.Add(ground.Mesh);
            var contact = LfAddContactFire(root.transform, cam, footWorldPos, centerWorldPos,
                actor, px, 0.92f, -0.37f, 0.07f, spd, owned, meshes);
            float waist = Mathf.Clamp(actorH * 0.85f, 52f * px, 127f * px);

            // ---- 余烬 / 火星（沿柱身盘旋上升） ----
            var cinders = LfCinders(root.transform, 160, spd, owned, meshes);
            cinders.Mat.SetVector(LfAxisId, axisWS);
            cinders.Axis = axis;
            cinders.Swirl = 1.3f;
            cinders.Drag = 0.78f;
            cinders.Buoy = colH * 0.35f;
            cinders.Turb = 0.32f;
            float cinderEmit = 0f;
            var em = AfEmber(110, hitAt);
            em.EmitDuration = 0.80f / spd;
            em.Shape = ParticleSystemShapeType.Circle; em.Radius = helixR * 1.3f; em.ShapeRot = new Vector3(90f, 0f, 0f);
            em.SpeedMin = 0.2f; em.SpeedMax = 0.7f; em.UpVel = colH * 0.55f; em.OrbitalY = 1.2f;
            em.LifeMin = 0.7f; em.LifeMax = 1.2f; em.SizeMin = 0.045f * scl; em.SizeMax = 0.095f * scl; em.Noise = 0.45f; em.Dampen = 0f;
            em.ColA = new Color(1.00f, 0.84f, 0.40f, 1f); em.ColB = new Color(1.00f, 0.52f, 0.12f, 1f);
            AfSpawnEmbers(root.transform, "PS_PillarEmbers", new Vector3(0f, 0.15f, 0f), em, spd, totalDur);
            var sk = AfEmber(24, hitAt);
            sk.Stretched = true; sk.Shape = ParticleSystemShapeType.Circle; sk.Radius = helixR * 0.6f; sk.ShapeRot = new Vector3(90f, 0f, 0f);
            sk.SpeedMin = 2.4f * scl; sk.SpeedMax = 5.0f * scl; sk.UpVel = 1.4f; sk.Gravity = 0.9f;
            sk.LifeMin = 0.3f; sk.LifeMax = 0.55f; sk.SizeMin = 0.024f * scl; sk.SizeMax = 0.040f * scl; sk.Noise = 0f;
            AfSpawnEmbers(root.transform, "PS_PillarSparks", new Vector3(0f, 0.15f, 0f), sk, spd, totalDur);

            float riseEmit = 0f, groundEmit = 0f, baseEmit = 0f;
            bool splashed = false, erupted = false;
            float elapsed = 0f;
            while (elapsed < totalDur)
            {
                float dt = Time.deltaTime * spd;
                elapsed += Time.deltaTime;
                float t = elapsed * spd;

                // 时间轴：0.00 地盘推开 → 0.08 炎柱冲起、火带缠上去 → 0.30 满火 → 1.00 自底向顶断流 → 1.38 熄灭
                float discReveal = AfEaseOut3(Mathf.Clamp01((t - 0.02f) / 0.20f)) * 1.12f;
                float discEr = SmoothStep01(0.84f, 1.20f, t);
                float colRise = AfEaseOut3(Mathf.Clamp01((t - 0.08f) / 0.20f));
                float colEr = SmoothStep01(0.98f, 1.36f, t);
                float helixHead = AfEaseOut3(Mathf.Clamp01((t - 0.10f) / 0.26f));
                float helixEr = SmoothStep01(0.94f, 1.32f, t);
                float body = SmoothStep01(0.08f, 0.26f, t) * (1f - SmoothStep01(1.0f, 1.38f, t));
                float on = t >= 0.02f && t < 1.40f ? 1f : 0f;

                discMat.SetVector(AfP1Id, new Vector4(discReveal, discEr, 1.4f, 0.9f * (1f - SmoothStep01(0.20f, 0.36f, t))));
                discMat.SetFloat(AfAlphaId, on);
                colMat.SetVector(AfP1Id, new Vector4(colRise, colEr, 0.55f, 0.78f));
                colMat.SetFloat(AfAlphaId, t >= 0.08f && t < 1.40f ? 1f : 0f);

                // 柱脚先喷起，火线随螺旋回旋一次后转弱。
                float engulf = SmoothStep01(0.13f, 0.28f, t) * (1f - SmoothStep01(0.39f, 0.68f, t))
                             + 0.56f * SmoothStep01(0.65f, 0.78f, t) * (1f - SmoothStep01(0.79f, 1.06f, t));
                contact.SetVector(AfP1Id, new Vector4(engulf, 0.96f, 0f, 0f));
                contact.SetFloat(AfAlphaId, SmoothStep01(0.09f, 0.24f, t) * (1f - SmoothStep01(0.91f, 1.27f, t)));

                // 柱脚加密转弯，前弧横过怪物下身，柱芯上方仍保留原螺距。
                float phase = helixPhase0 + t * 3.2f;
                for (int k = 0; k < 2; k++)
                {
                    float ph = phase + k * Mathf.PI;
                    LfUpdateRibbon(ribbons[k],
                        s =>
                        {
                            float low = 1f - SmoothStep01(0f, 0.34f, s);
                            float a = ph + (s * turns - 0.28f * low) * Mathf.PI * 2f;
                            float r = helixR * (1.10f - 0.38f * s - 0.30f * low + 0.036f * Mathf.Sin(3f * a + 6f * t));
                            return axis + (right * Mathf.Cos(a) - depthDir * Mathf.Sin(a) * (1f - 0.40f * low)) * r
                                + Vector3.up * (0.03f + s * helixH);
                        },
                        s => ribbonW * (1.30f - 0.47f * s) * Mathf.Lerp(0.39f, 1f, SmoothStep01(0.13f, 0.35f, s)),
                        axis, cam, footWorldPos.y + waist, 0.57f);
                    foreach (var m in new[] { ribBack[k], ribFront[k] })
                    {
                        m.SetVector(AfP1Id, new Vector4(helixHead, helixEr, 0.08f, m == ribFront[k] ? 1f : -1f));
                        m.SetFloat(AfAlphaId, t >= 0.10f && t < 1.36f ? (m == ribFront[k] ? 1f : 0.85f) * (1f - SmoothStep01(1.12f, 1.34f, t)) : 0f);
                    }
                }

                // 柱身火苗：在柱芯所在的立面里从下往上窜（目标身后），燃尽期从柱身各处脱落上飘
                if (t >= 0.10f && t < 1.30f)
                {
                    float rate = Mathf.Lerp(0f, 95f, SmoothStep01(0.10f, 0.28f, t)) * (1f + 0.6f * colEr);
                    riseEmit += rate * dt;
                    while (riseEmit >= 1f)
                    {
                        riseEmit -= 1f;
                        float side = LfRand(0f, 1f) < 0.5f ? -1f : 1f;
                        float lateral = side * Mathf.Lerp(0.21f, 0.40f, Mathf.Sqrt(LfRand(0f, 1f))) * colW;
                        float h0 = colEr > 0.02f ? LfRand(0.05f, 0.85f) * colH : Mathf.Pow(LfRand(0f, 1f), 2.2f) * colH * 0.55f * colRise;
                        Vector3 p0 = coreBase + right * lateral + Vector3.up * (h0 + 0.05f) + fwd * LfRand(-0.05f, 0.05f);
                        float edge = Mathf.Abs(lateral) / (colW * 0.42f);
                        LfEmit(rise, p0, Vector3.up * (colH * LfRand(0.75f, 1.2f)) + right * (lateral * LfRand(0.9f, 1.8f)),
                            LfRand(56f, 100f) * px * (1.1f - 0.3f * edge), LfRand(0.42f, 0.67f), LfRand(0.26f, 0.42f),
                            Mathf.Lerp(1f, 0.78f, edge) * (1f - 0.35f * colEr), 1f);
                    }
                }
                // 地面：起手一圈火舌顺地面向外泼开，之后火盘外沿一圈小火苗
                if (!splashed && t >= 0.10f)
                {
                    splashed = true;
                    for (int n = 0; n < 46; n++)
                    {
                        float a = n / 46f * Mathf.PI * 2f + LfRand(-0.06f, 0.06f);
                        Vector3 dir = right * Mathf.Cos(a) + fwd * Mathf.Sin(a);
                        Vector3 p0 = footWorldPos + dir * (helixR * LfRand(0.19f, 0.40f)) + Vector3.up * 0.04f;
                        LfEmit(ground, p0, dir * (discR * LfRand(1.75f, 2.43f)) + Vector3.up * LfRand(0.4f, 1.2f),
                            LfRand(50f, 80f) * px, LfRand(0.55f, 0.7f), LfRand(0.22f, 0.34f), LfRand(0.9f, 1f), 0.85f);
                    }
                }
                if (t >= 0.22f && t < 1.10f)
                {
                    groundEmit += 34f * dt;
                    while (groundEmit >= 1f)
                    {
                        groundEmit -= 1f;
                        float a = LfRand(0f, Mathf.PI * 2f);
                        Vector3 dir = right * Mathf.Cos(a) + fwd * Mathf.Sin(a);
                        Vector3 p0 = footWorldPos + dir * (discR * LfRand(0.82f, 0.95f)) + Vector3.up * 0.03f;
                        LfEmit(ground, p0, Vector3.up * LfRand(0.8f, 1.5f) + dir * 0.3f,
                            LfRand(26f, 42f) * px, LfRand(0.6f, 0.75f), LfRand(0.22f, 0.36f), LfRand(0.75f, 0.95f), 0.6f);
                    }
                }
                // 柱脚：一圈白金火芒贴着地面持续向外喷
                if (t >= 0.14f && t < 1.05f)
                {
                    baseEmit += 215f * dt;
                    while (baseEmit >= 1f)
                    {
                        baseEmit -= 1f;
                        float a = LfRand(-0.25f, Mathf.PI + 0.25f);   // 只往身后和两侧喷，不糊在目标脸上
                        Vector3 dir = right * Mathf.Cos(a) + fwd * Mathf.Sin(a) * 0.8f;
                        Vector3 p0 = axis + dir * (colW * 0.25f) + Vector3.up * 0.05f;
                        LfEmit(ground, p0, dir * (helixR * LfRand(1.6f, 3.45f)) + Vector3.up * (colH * LfRand(0.12f, 0.47f)),
                            LfRand(43f, 85f) * px, LfRand(0.35f, 0.6f), LfRand(0.18f, 0.30f), 1f, 1f);
                    }
                }
                // 火柱外的余烬在不同高度脱落，部分顺着上升气流冲出画面。
                if (t > 0.11f && t < 1.15f)
                {
                    cinderEmit += dt * (300f - 110f * colEr);
                    while (cinderEmit >= 1f)
                    {
                        cinderEmit -= 1f;
                        float a = LfRand(0f, Mathf.PI * 2f);
                        Vector3 dir = right * Mathf.Cos(a) + fwd * Mathf.Sin(a);
                        float height = LfRand(0f, 0.54f) * colH * colRise;
                        Vector3 p = axis + dir * (helixR * LfRand(0.67f, 1.48f)) + Vector3.up * height;
                        LfEmit(cinders, p, dir * (helixR * LfRand(0.2f, 1.8f)) + Vector3.up * (colH * LfRand(0.32f, 0.97f)),
                            LfRand(21f, 39f) * px, LfRand(0.58f, 1f), LfRand(0.27f, 0.74f), LfRand(0.7f, 1f), 1f);
                    }
                }
                LfUpdateFlames(cinders, dt, cam, 1f - SmoothStep01(1.15f, 1.41f, t));
                LfUpdateFlames(rise, dt, cam, 0.51f);
                LfUpdateFlames(ground, dt, cam);

                groundGlowMat.SetFloat(AfAlphaId, body * 0.69f);
                backGlowMat.SetFloat(AfAlphaId, body * 0.61f);

                if (!erupted && elapsed >= hitAt)
                {
                    erupted = true;
                    if (stage != null)
                    {
                        stage.TriggerCameraShake(0.11f, 0.24f / spd);
                        stage.PulseVfxRimAround(centerWorldPos, AfLightOrange, 5.0f * scl, 1.0f / spd, 1.85f);
                        stage.PulseCinematicPostFx(0.06f, 0.008f, 0.03f, 0.03f, 0.40f / spd);
                    }
                }
                if (stage != null)
                {
                    stage.SetDynamicVfxLight(0, footWorldPos + new Vector3(0f, 0.4f, -0.9f), AfLightOrange, 7.5f * body, 9.5f * scl, 0.14f);
                    stage.SetDynamicVfxLight(1, footWorldPos + new Vector3(0f, 3.0f * scl, -0.6f), AfLightGold, 6.5f * body, 10.5f * scl, 0.14f);
                }
                yield return null;
            }
            LfDestroyMeshes(meshes);
            AfDestroy(stage, root, owned, true);
        }
    }
}
