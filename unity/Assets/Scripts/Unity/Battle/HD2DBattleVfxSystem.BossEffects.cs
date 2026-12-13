using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RainbowEngine.Unity.Battle
{
    public sealed partial class HD2DBattleVfxSystem
    {
        private const string WitchArt = "VFX/BossWitch3D/";
        private const string ParticleArt = "VFX/Particles/";

        // One dynamic mesh per brush. Each particle has a 3D position and two independent
        // axes. Preallocate the lists once, including the two articulated wings per moth.
        private sealed class BrushBatch : System.IDisposable
        {
            private readonly GameObject root;
            private readonly Mesh mesh;
            private readonly Material mat;
            private readonly List<Vector3> pos = new List<Vector3>(640);
            private readonly List<Vector2> uv = new List<Vector2>(640);
            private readonly List<Color> colors = new List<Color>(640);
            private readonly List<int> indices = new List<int>(960);
            private readonly int cols;

            public BrushBatch(Transform parent, string path, int tiles, bool add, int queue)
            {
                root = new GameObject(path.Substring(path.LastIndexOf('/') + 1));
                root.transform.SetParent(parent, false);
                cols = tiles;
                Texture2D tex = Resources.Load<Texture2D>(path);
                var shader = Resources.Load<Shader>("Shaders/HD2DParticleUnlit");
                if (!tex || !shader) return; // Never substitute an untextured quad.
                mat = new Material(shader) { renderQueue = queue };
                mat.SetTexture("_BaseMap", tex);
                mat.SetFloat("_Recolor", path.EndsWith("tex_cel_flame") ? -1f : 1f);
                mat.SetFloat("_DstBlend", (float)(add ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                mesh = new Mesh { name = "Boss " + root.name };
                mesh.MarkDynamic();
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = root.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = mat;
                renderer.receiveShadows = false;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            public void Draw(Vector3 center, Vector3 width, Vector3 height, Color tint, float alpha, int tile = 0)
            {
                if (alpha < 0.004f || mesh == null) return;
                int i = pos.Count;
                width *= 0.5f;
                height *= 0.5f;
                pos.Add(center - width - height);
                pos.Add(center - width + height);
                pos.Add(center + width + height);
                pos.Add(center + width - height);
                float l = ((tile % cols) + 0.004f) / cols;
                float r = ((tile % cols) + 0.996f) / cols;
                uv.Add(new Vector2(l, 0)); uv.Add(new Vector2(l, 1));
                uv.Add(new Vector2(r, 1)); uv.Add(new Vector2(r, 0));
                tint.a = Mathf.Clamp01(alpha);
                for (int j = 0; j < 4; j++) colors.Add(tint);
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }

            public void Stamp(Vector3 center, float w, float h, float roll, Color tint, float alpha, int tile = 0)
            {
                Vector3 axis = new Vector3(Mathf.Cos(roll), Mathf.Sin(roll), 0);
                Draw(center, axis * w, new Vector3(-axis.y, axis.x, 0) * h, tint, alpha, tile);
            }

            // A tapered, bending strip in world space. The central painted flame is
            // sampled at different heights along each tongue, without tiling its edges.
            public void Flame(Vector3 basePoint, float h, float w, float lean, float seed, float t, float opacity)
            {
                if (!mesh || h <= 0.01f || opacity <= 0.01f) return;
                const int knots = 15;
                for (int k = 0; k <= knots; k++)
                {
                    float u = k / (float)knots;
                    float phase = u * 7.3f - t * 12f + seed;
                    float wave = Mathf.Sin(phase) * 0.123f + Mathf.Sin(phase * 1.92f) * 0.043f;
                    float lateral = u * (lean * u + wave);
                    Vector3 center = basePoint + new Vector3(lateral * h, u * h, 0.12f * u * Mathf.Cos(phase));
                    float taper = Mathf.Pow(1f-u, 0.66f) * (0.8f + 0.21f * Mathf.Cos(phase * 1.3f));
                    Vector3 axis = new Vector3(w * taper, 0f, 0.064f * taper);
                    int i = pos.Count;
                    pos.Add(center - axis); pos.Add(center + axis);
                    float scroll = u * 0.57f + 0.21f + 0.20f * Mathf.Sin(seed - 5f * t);
                    uv.Add(new Vector2(0.235f, scroll)); uv.Add(new Vector2(0.796f, scroll));
                    var color = new Color(1.0f, 1.0f, 1.0f, opacity * Mathf.Clamp01(6f * (1-u)));
                    colors.Add(color); colors.Add(color);
                    if (k == 0) continue;
                    indices.Add(i-2); indices.Add(i); indices.Add(i+1);
                    indices.Add(i-2); indices.Add(i+1); indices.Add(i-1);
                }
            }

            public void Flush()
            {
                if (!mesh) return;
                mesh.Clear();
                if (pos.Count == 0) return;
                mesh.SetVertices(pos); mesh.SetUVs(0, uv); mesh.SetColors(colors);
                mesh.SetTriangles(indices, 0);
                pos.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
            }

            public void Dispose()
            {
                if (mesh) Object.Destroy(mesh);
                if (mat) Object.Destroy(mat);
            }
        }

        private static readonly Color ThornInk = new Color(0.11f, 0.018f, 0.22f);
        private static readonly Color Orchid = new Color(1.03f, 0.34f, 2.0f);
        private static readonly Color Mint = new Color(0.32f, 1.8f, 0.88f);

        // Independent, deterministic trajectories. Never consume the gameplay RNG.
        private static float Scatter(int i, int salt)
        {
            uint h = unchecked((uint)(i * 1597334677 + salt * 3812011));
            h = unchecked((h ^ (h >> 16)) * 2246822519u);
            return ((h ^ (h >> 13)) & 65535) / 65535f;
        }

        private static Vector3 Orbit(float a, float r, float y)
            => new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);

        private static float Envelope(float t, float peak = 0.16f)
            => Mathf.SmoothStep(0, 1, t / peak) * Mathf.SmoothStep(1, 0, (t - peak) / (1f - peak));

        private Transform EffectOrigin(string label, Vector3 at)
        {
            var root = new GameObject("VFX_" + label).transform;
            root.SetParent(transform, false);
            root.position = at;
            return root;
        }

        public Coroutine PlayBossDefeat(BossCinemaTheme theme, Vector3 foot, float height, float duration)
        {
            float h = Mathf.Clamp(height, 0.65f, 5f);
            // The effect browser has no live actor or camera controller.
            if (theme.Defeat.Motion == BossExit.NightMoths)
                return StartCoroutine(WitchFarewell.Preview(transform, foot, h, duration));
            return StartCoroutine(DefeatFragments(theme, foot, h, duration));
        }

        private static string BrushFor(BossExit kind)
        {
            switch (kind)
            {
                case BossExit.CovenReturn:
                case BossExit.ForestBreath:
                case BossExit.ForsakenGale: return "atlas_cursed_leaf_4x1";
                case BossExit.ShadowRetreat:
                case BossExit.NightVeil:
                case BossExit.CavernEcho:
                case BossExit.Eclipse: return "atlas_violet_wisp_4x1";
                case BossExit.WarPyre:
                case BossExit.EmberWake: return "atlas_witch_fire_4x1";
                default: return "atlas_crystal_shard_4x1";
            }
        }

        // The front of the cloak unwinds into moths. Each wing pivots about its root
        // and folds in depth so the silhouette changes even at a fixed camera angle.
        private static void Moth(BrushBatch body, BrushBatch glow, Vector3 p, float size, float phase, float alpha, int id)
        {
            float sweep = Mathf.Sin(phase);
            float bank = Mathf.Sin(phase * 0.25f) * 0.65f;
            Vector3 up = new Vector3(-Mathf.Sin(bank), Mathf.Cos(bank), 0);
            Vector3 right = new Vector3(up.y, -up.x, 0);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 wing = right * (sign * (0.62f + 0.33f * sweep)) + Vector3.forward * (0.75f * Mathf.Cos(phase));
                Vector3 tip = (wing + up * 0.4f) * size;
                Color edge = id % 5 == 0 ? Mint : Orchid;
                body.Draw(p + tip * 0.38f, wing * size, up * size, edge, alpha * 0.94f);
                body.Draw(p + tip * 0.35f - Vector3.forward * 0.012f, wing * size * 0.93f, up * size * 0.95f, ThornInk, alpha);
                body.Draw(p + (wing * 0.21f - up * 0.13f) * size, wing * size * 0.82f, -up * size * 0.80f, ThornInk, alpha);
            }
            glow.Draw(p - Vector3.forward * 0.02f, right * size * 0.15f, up * size * 0.48f, Mint, alpha * 0.88f);
        }

        // Positions in body heights. Use different trajectories, gravity and timing,
        // so encounters with the same fighter texture can end differently.
        private static Vector3 ExitPoint(BossExit kind, Vector3 start, float u, int i, float a, float r, float v)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            float travel = u * (0.45f + r);
            float angle = a + u * 5f;
            float floor = Mathf.Max(0.025f, start.y - 1.9f * u * u);
            switch (kind)
            {
                case BossExit.CovenReturn:
                    return Vector3.Lerp(start, Vector3.up * 0.42f, u) + Orbit(angle * 1.8f, Mathf.Sin(u * Mathf.PI) * (0.27f + r * 0.46f), u * (1f - u));
                case BossExit.FallenGuard:
                    float after = Mathf.Max(0, u - Mathf.Sqrt(start.y / 1.9f));
                    return new Vector3(start.x + side * travel * 0.57f, floor + Mathf.Abs(Mathf.Sin(after * 16f)) * 0.19f * Mathf.Exp(-after * 5f), start.z + travel * (v - 0.5f));
                case BossExit.StandardFall:
                    return new Vector3(start.x + side * (0.1f * u + u * travel), floor, start.z - travel * 0.36f);
                case BossExit.BrokenOath:
                    return start + new Vector3(side * travel * 0.53f, Mathf.Max(0.02f - start.y, side * 0.44f * u + u * 0.44f - 1.7f * u * u), -u * v * 0.4f);
                case BossExit.EmberWake:
                    return start + new Vector3(-1.1f * travel, u * (v + 0.15f) - 0.78f * u * u, Mathf.Sin(angle) * u * 0.3f);
                case BossExit.WarPyre:
                    return start + Orbit(angle, 0.42f * u, travel * 1.36f);
                case BossExit.ForestBreath:
                    return start + new Vector3(travel * 0.92f, u * (v * 0.86f + 0.21f * Mathf.Cos(angle)), u * Mathf.Sin(angle) * 0.38f);
                case BossExit.ForsakenGale:
                    return start * (1f-u) + Orbit(a + side * u * 8f, travel * 0.8f, u * (0.58f + v));
                case BossExit.ShadowRetreat:
                    return start + new Vector3(-travel * 1.42f, u * Mathf.Cos(angle) * 0.18f, u * 0.42f);
                case BossExit.NightVeil:
                    return new Vector3(start.x + side * travel * 0.88f, Mathf.Max(0.04f, start.y + u * 0.38f - travel * u), start.z + 0.26f * u * Mathf.Sin(a));
                case BossExit.TowerRuin:
                    return new Vector3(start.x + u * 0.7f * Mathf.Cos(a), Mathf.Max(0.02f, start.y + travel * 0.94f - 2.1f * u * u), start.z + Mathf.Sin(a) * u * 0.5f);
                case BossExit.PrismSplit:
                    float ray = i * Mathf.PI / 3f + 0.27f;
                    return start + new Vector3(Mathf.Cos(ray), Mathf.Sin(ray), v - 0.5f) * travel * 0.86f;
                case BossExit.TrialStars:
                    return start * (1f-u) + Orbit(side * (u * 5.1f + 1.5f) + v * 0.32f, 0.64f * Mathf.Sin(u * 2.9f), 1.68f * u);
                case BossExit.PrayerBreak:
                    float step = Mathf.Floor(u * 9);
                    return start + new Vector3(side * travel * 0.6f + 0.12f * Mathf.Sin(a + step * 2f) * u, u * 0.78f, v * u * 0.34f);
                case BossExit.CavernEcho:
                    return start * (1f-u) + Orbit(angle * 1.6f, Mathf.Sin(u * Mathf.PI) * (0.27f + (i % 3) * 0.24f), 0.52f * u);
                case BossExit.Eclipse:
                    float d = Mathf.Clamp01(u * 1.5f);
                    float radius = Mathf.Sin(d * Mathf.PI) * (0.41f + 0.52f * r) + Mathf.Max(0, u - 0.67f) * 3.3f;
                    return start * (1f-d) + new Vector3(Mathf.Cos(angle * 2f) * radius, d * 0.52f + Mathf.Sin(angle * 2f) * radius * 0.63f, -u * v * 0.5f);
                default: return start + Vector3.up * travel;
            }
        }

        private IEnumerator DefeatFragments(BossCinemaTheme theme, Vector3 foot, float h, float duration)
        {
            var cue = theme.Defeat;
            var kind = cue.Motion;
            bool moths = kind == BossExit.CovenReturn;
            var root = EffectOrigin("BossExit_" + kind, foot);
            root.localScale = Vector3.one * h;
            var fragments = new BrushBatch(root, WitchArt + BrushFor(kind), 4, false, 3102);
            var glint = new BrushBatch(root, ParticleArt + "p_star4", 1, true, 3106);
            var curl = new BrushBatch(root, WitchArt + "atlas_violet_wisp_4x1", 4, false, 3100);
            try
            {
                for (float t = 0; t < duration && root; t += Time.unscaledDeltaTime)
                {
                    float time = t / duration;
                    for (int i = 0; i < (moths ? 108 : 142); i++)
                    {
                        float x = (Scatter(i, 1) - 0.5f) * 0.62f;
                        float y = 0.07f + Scatter(i, 2) * 0.86f;
                        float a = Scatter(i, 3) * 6.283f;
                        float r = Scatter(i, 4);
                        float v = Scatter(i, 5);
                        float threshold = 0.5f + cue.Front.x * x + cue.Front.y * (y - 0.5f)
                            + cue.Front.z * (Mathf.Sqrt(x*x + (y-0.5f)*(y-0.5f)) - 0.28f);
                        float begin = Mathf.Clamp(0.035f + threshold * 0.58f + (v - 0.5f) * 0.11f, 0, 0.61f);
                        float u = (time - begin) / ((0.84f + r * 0.16f) * (1f - begin));
                        if (u <= 0f || u >= 1f) continue;
                        var start = new Vector3(x, y, Mathf.Sin(a) * 0.09f - 0.09f);
                        Vector3 point = ExitPoint(kind, start, u, i, a, r, v);
                        float gain = Envelope(u, 0.19f);
                        Color tint = Color.Lerp(theme.PrimaryColor, theme.RimShiftColor, v);
                        if (moths && i < 29)
                        {
                            Moth(fragments, glint, point, (0.089f + v * 0.132f) * Mathf.Sqrt(gain),
                                t * (18f + 13f * r) + a, Mathf.Min(1, gain * 2.65f), i);
                        }
                        else if (!moths && i < 66)
                        {
                            float size = (0.065f + v * 0.16f) * Mathf.Sqrt(gain);
                            bool fire = kind == BossExit.WarPyre || kind == BossExit.EmberWake;
                            Vector3 travel = point - ExitPoint(kind, start, Mathf.Max(0, u - 0.065f), i, a, r, v);
                            float roll = fire ? Mathf.Sin(a + time * 9) * 0.34f : a + u * (r * 9f - 4.5f);
                            float width = 0.68f;
                            if (kind == BossExit.PrayerBreak || kind == BossExit.PrismSplit || kind == BossExit.ShadowRetreat)
                            {
                                roll = Mathf.Atan2(travel.y, travel.x) - Mathf.PI * 0.5f;
                                width = 0.32f;
                                size *= 1.85f;
                            }
                            if (kind == BossExit.WarPyre) size *= 1.9f;
                            if (kind == BossExit.Eclipse) size *= 2.15f;
                            fragments.Stamp(point, width * size, size, roll, tint * (i % 4 == 0 ? 0.38f : 1.95f), gain, i);
                        }
                        else
                        {
                            float size = (0.011f + v*v * 0.033f) * gain;
                            glint.Stamp(point, size, size * 1.44f, a + u * 5, moths && i % 3 == 0 ? Mint : tint * 2f, gain);
                        }
                    }
                    // Short, independently moving brush sweeps under the pieces. Keep the face open.
                    for (int j = 0; j < (moths ? 4 : 0); j++)
                    {
                        float u = (time - j * 0.042f) / 0.67f;
                        if (u <= 0 || u >= 1) continue;
                        float phase = j * 2.4f + u * 4.8f;
                        var start = new Vector3(0.19f * Mathf.Sin(phase), 0.13f + j * 0.089f, j % 2 == 0 ? 0.28f : -0.13f);
                        var center = ExitPoint(kind, start, u, j, j * 1.2f, 0.47f, 0.49f);
                        float scale = (moths ? 0.42f : 0.35f) * Envelope(u, 0.33f);
                        curl.Stamp(center, scale, scale * 0.81f, phase, moths ? ThornInk : theme.PrimaryColor, 0.54f * Envelope(u), j);
                    }
                    fragments.Flush(); glint.Flush(); curl.Flush();
                    yield return null;
                }
            }
            finally
            {
                fragments.Dispose(); glint.Dispose(); curl.Dispose();
                if (root) Destroy(root.gameObject);
            }
        }

        private static Vector3 ThornPoint(Vector3 delta, float u)
            => delta * u + new Vector3(0, 0.44f, -0.36f) * Mathf.Sin(u * Mathf.PI);

        public IEnumerator PlayWitchThorn(Vector3 start, Vector3 target, float speed, bool missed)
        {
            var root = EffectOrigin("WitchThorn", start);
            var tail = new BrushBatch(root, WitchArt + "atlas_violet_wisp_4x1", 4, false, 3101);
            var tip = new BrushBatch(root, WitchArt + "brush_fissure_lance", 1, true, 3102);
            var light = new BrushBatch(root, ParticleArt + "p_star4", 1, true, 3103);
            var delta = target - start;
            if (missed) delta += new Vector3(0.46f, 0.64f, 0);
            try
            {
                for (float t = 0; t < 0.34f; t += Time.deltaTime * speed)
                {
                    float u = Mathf.Pow(t / 0.34f, 1.42f);
                    Vector3 head = ThornPoint(delta, u);
                    Vector3 dir = (ThornPoint(delta, u + 0.01f) - head).normalized;
                    Vector3 normal = Vector3.Cross(Vector3.forward, dir).normalized;
                    for (int i = 0; i < 14; i++)
                    {
                        float back = i * 0.024f;
                        if (u < back) break;
                        Vector3 p = ThornPoint(delta, u - back);
                        float q = 1f - i / 14f;
                        float angle = i * 0.39f + t * 10;
                        Vector3 radial = normal * Mathf.Cos(angle) + Vector3.forward * Mathf.Sin(angle);
                        tail.Draw(p + radial * 0.10f, dir * q * 0.98f, normal * 0.47f * q, ThornInk, q);
                        tail.Draw(p - radial * 0.075f, dir * q * 0.78f, normal * 0.34f * q, Orchid * 1.6f, q * 0.94f, 3);
                        light.Draw(p + radial * 0.19f, dir * 0.17f, normal * 0.04f, Mint, q);
                    }
                    tip.Draw(head - dir * 0.48f, dir * 1.06f, normal * 0.26f, Mint * 2f, 1);
                    light.Stamp(head, 0.20f, 0.32f, t * 8, Mint * 2f, 0.93f);
                    tail.Flush(); tip.Flush(); light.Flush();
                    yield return null;
                }
                if (!missed) StartCoroutine(ThornBurst(target, speed));
            }
            finally
            {
                tail.Dispose(); tip.Dispose(); light.Dispose();
                if (root) Destroy(root.gameObject);
            }
        }

        private IEnumerator ThornBurst(Vector3 at, float speed)
        {
            var root = EffectOrigin("ThornHit", at - Vector3.forward * 0.15f);
            var leaves = new BrushBatch(root, WitchArt + "atlas_cursed_leaf_4x1", 4, false, 3103);
            var split = new BrushBatch(root, ParticleArt + "ult_void_spatial_rift_1024", 1, false, 3102);
            var glow = new BrushBatch(root, ParticleArt + "p_star4", 1, true, 3104);
            try
            {
                for (float t = 0; t < 1f; t += Time.deltaTime * speed / 0.49f)
                {
                    float flash = Mathf.Max(0, 1f - t * 3f);
                    split.Stamp(Vector3.zero, 1.24f, 1.24f, -0.36f, Orchid * 1.7f, 1f - t);
                    glow.Stamp(Vector3.zero, 1.13f * flash, 0.50f * flash, 0.32f, Mint * 2, flash);
                    for (int i = 0; i < 40; ++i)
                    {
                        float a = i * 2.4f, r = Scatter(i, 7);
                        Vector3 p = new Vector3(Mathf.Cos(a), Mathf.Sin(a), Scatter(i, 11)-0.5f) * (Mathf.Sqrt(t) * (r + 0.36f));
                        p.y -= t * t * 0.38f;
                        p.x += 0.44f * t;
                        if (i < 16) leaves.Stamp(p, 0.16f, 0.24f, t * 7f + a, i % 2 == 0 ? Orchid : Mint, 1-t, i);
                        else glow.Stamp(p, 0.15f, 0.05f, a, Mint * 1.6f, 1-t);
                    }
                    leaves.Flush(); split.Flush(); glow.Flush();
                    yield return null;
                }
            }
            finally
            {
                leaves.Dispose(); split.Dispose(); glow.Dispose();
                if (root) Destroy(root.gameObject);
            }
        }

        public Coroutine PlayWitchSpell(Vector3 foot, float h, float speed, float hit, bool heal, int targetIndex)
            => StartCoroutine(WitchSpellRoutine(foot, h, speed, hit, heal, targetIndex));

        private IEnumerator WitchSpellRoutine(Vector3 foot, float h, float speed, float hit, bool heal, int targetIndex)
        {
            var root = EffectOrigin(heal ? "WitchMend" : "Hellfire", foot);
            root.localScale = Vector3.one * Mathf.Clamp(h, 0.76f, 2.3f);
            var brush = new BrushBatch(root, heal ? WitchArt + "atlas_cursed_leaf_4x1" : ParticleArt + "tex_cel_flame", heal ? 4 : 1, false, 3102);
            var sparks = new BrushBatch(root, ParticleArt + "p_star4", 1, true, 3104);
            var wake = new BrushBatch(root, heal ? WitchArt + "atlas_violet_wisp_4x1" : ParticleArt + "ult_void_spatial_rift_1024", heal ? 4 : 1, false, 3100);
            try
            {
                Color hot = new Color(2.60f, 0.32f, 0.64f);

                for (float t = 0; t < hit + 0.80f; t += Time.deltaTime * speed)
                {
                    float seed = targetIndex * 2.38f;
                    float peak = t - hit;
                    if (heal)
                    {
                        for (int i = 0; i < 88; i++)
                        {
                            float u = (t - Scatter(i, 3) * 0.48f) / 0.72f;
                            if (u < 0 || u >= 1) continue;
                            float angle = i * 2.4f + u * 4.8f;
                            Vector3 p = Orbit(angle, 0.46f * (1f - u * 0.77f), u * (0.58f + Scatter(i, 5) * 0.58f));
                            float g = Envelope(u, 0.36f);
                            if (i < 21) brush.Stamp(p, 0.14f, 0.18f, angle, Mint * 1.3f, g, i);
                            else sparks.Stamp(p, 0.04f, 0.078f, 0f, i % 4 == 0 ? Orchid : Mint, g);
                        }
                        for (int i = 0; i < 3; i++)
                        {
                            float u = (t - i * 0.13f) / 0.91f;
                            if (u < 0 || u >= 1) continue;
                            wake.Stamp(Orbit(u * 5 + i * 2, 0.28f, u * 0.8f), 0.54f, 0.48f, u * 4f, Mint * 1.5f, Envelope(u), i);
                        }
                    }
                    else
                    {
                        // A fissure opens under each hero before contact. Tongues break through
                        // at hitTime, with staggered sides so the silhouettes remain separate.
                        float open = Mathf.SmoothStep(0, 1, t / hit) * Mathf.Clamp01(1 - peak * 1.4f);
                        float tilt = seed * 0.7f - 0.58f;
                        wake.Draw(Vector3.up * 0.015f, Orbit(tilt, 1.72f * open, 0), Orbit(tilt + 1.57f, 0.78f, 0), hot, open);
                        for (int i = 0; i < 10; i++)
                        {
                            int id = i + 19 * targetIndex;
                            float r = Scatter(id, 2);
                            float u = (peak + 0.125f - 0.20f * r) / (0.49f + 0.16f * Scatter(id, 8));
                            if (u <= 0 || u >= 1) continue;
                            bool behind = i < 7;
                            float x = (Scatter(id, 4) - 0.5f) * 1.42f;
                            float g = Envelope(u, 0.29f);
                            float hgt = behind ? 0.67f + 1.03f * Scatter(id, 13) : 0.24f + 0.41f * r;
                            float lean = 0.31f + x * 0.28f - 0.16f * targetIndex;
                            var anchor = new Vector3(x, 0.015f + u*u*u * 0.42f, behind ? 0.17f + 0.13f * r : -0.22f);
                            brush.Flame(anchor, hgt * g, (0.30f + 0.40f * r) * Mathf.Sqrt(g), lean, seed + i * 2.2f, t,
                                Mathf.Min(1, g*2f));
                        }
                        for (int i = 0; i < 68; i++)
                        {
                            float u = (peak + 0.06f - Scatter(i, 7) * 0.26f) / 0.54f;
                            if (u < 0 || u > 1) continue;
                            float v = Scatter(i, 9);
                            var p = Orbit(seed + i * 2.4f, 0.18f + u * 0.80f, u * (v * 2f + 1.4f) - 1.47f * u * u);
                            sparks.Stamp(p, 0.044f, 0.13f, Mathf.Cos(i) * u, i % 3 == 0 ? Orchid : hot, Envelope(u));
                        }
                    }
                    brush.Flush(); sparks.Flush(); wake.Flush();
                    yield return null;
                }
            }
            finally
            {
                brush.Dispose(); sparks.Dispose(); wake.Dispose();
                if (root) Destroy(root.gameObject);
            }
        }
    }
}
