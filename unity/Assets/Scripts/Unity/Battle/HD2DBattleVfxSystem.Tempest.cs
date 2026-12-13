using System;
using System.Collections;
using System.Collections.Generic;
using RainbowEngine.Unity.HD2D;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace RainbowEngine.Unity.Battle
{
    public sealed partial class HD2DBattleVfxSystem
    {
        internal static int WeatherIndex(string key)
        {
            switch (key)
            {
                case "wind_cutter": return 0;
                case "storm_lv2": return 1;
                case "storm": return 2;
                case "thunder_bolt": return 3;
                case "thunder_lv2": return 4;
                case "thunder": return 5;
                default: return -1;
            }
        }

        // One field per cast, including misses. The combat log itself stays in simulation order.
        internal static float WeatherDelay(int skill, int rank, int count)
        {
            if (count <= 1) return 0;
            if (skill == 3) return .085f * rank;
            if (skill == 4) return (rank % 2 == 0 ? .063f : 0f) + (rank / 2) * .024f;
            return 0;
        }

        internal void PlayWeather(int skill, HD2DBattleActorView caster, HD2DBattleActorView[] actors,
            float speed, float hit, float scale, HD2DBattleStage stage, Action<int> impactCue)
        {
            StartCoroutine(WeatherRoutine(skill, caster, actors, speed, hit, scale, stage, default, 1f, false, impactCue));
        }

        private static readonly float[] WeatherDurations = { 1.4f, 1.30f, 2.42f, 1.33f, 1.55f, ThunderRoll.Opening + ThunderRoll.Finish + 1.094f };
        private static readonly float[] WeatherHits = { .31f, .30f, .34f, .20f, .384f, ThunderRoll.Opening };
        private static readonly float[] WeatherScale = { .92f, .96f, 1.18f, .94f, .96f, 1.16f };

        internal IEnumerator ChargeChain(HD2DBattleActorView caster, float duration)
        {
            var camera = Camera.main;
            var shader = FindOrLoadShader("RainbowEngine/HD2DTempest", "HD2DTempest", null);
            if (!caster || !camera || !shader) yield break;
            using (var field = new Tempest(transform, shader, camera, 3, caster, null, caster.CenterWorldPos,
                       caster.FootWorldPos, caster.BillboardHeight, 1))
                for (float t = 0; t < duration && caster && camera; t += Time.deltaTime)
                {
                    field.Draw(-.42f * (1 - t / duration));
                    yield return null;
                }
        }

        private IEnumerator WeatherRoutine(int skill, HD2DBattleActorView caster, HD2DBattleActorView[] targets,
            float speed, float hit, float scale, HD2DBattleStage stage, Vector3 fallback, float height, bool reverse,
            Action<int> impactCue = null)
        {
            var camera = Camera.main;
            var shader = FindOrLoadShader("RainbowEngine/HD2DTempest", "HD2DTempest", null);
            if (!camera || !shader) yield break;
            if (!TryGetActiveCasterCenter(out Vector3 source))
                source = fallback + Vector3.up * height * .6f + camera.transform.right * (reverse ? -3 : 3);
            using (var field = new Tempest(transform, shader, camera, skill, caster, targets, source, fallback,
                       height, Clamp(scale / WeatherScale[skill], .7f, 1.5f)))
            {
                int lastStroke = -1;
                var light = skill < 3 ? new Color(.17f, 1f, .59f)
                    : skill == 5 ? new Color(.63f, .22f, 1f) : new Color(.24f, .71f, 1f);
                // Keep first contact locked to the casting pose. Only the level II
                // wind's recovery runs 10% longer, including its leaf trajectories.
                float tail = skill == 1 ? 1.10f : 1f;
                float duration = hit + (WeatherDurations[skill] - WeatherHits[skill]) * tail;
                for (float t = 0; camera && t < duration; t += Time.deltaTime * speed)
                {
                    float dt = t - hit;
                    // Shorter enemy casts still begin with a clear sky. Only
                    // scale the wind-up, keeping all thunder contacts on the same clock.
                    float phase = dt > 0 ? dt / tail : dt;
                    if (skill == 5 && dt < 0 && hit > 0)
                        phase *= ThunderRoll.Opening / hit;
                    float energy = field.Draw(phase + WeatherHits[skill]);
                    if (stage)
                    {
                        int stroke = skill == 5 ? ThunderRoll.StrokeAt(dt)
                            : skill == 2 ? StormHitSequence.WindBeatAt(dt) : dt >= 0 ? 0 : -1;
                        if (stroke > lastStroke)
                        {
                            lastStroke = stroke;
                            impactCue?.Invoke(stroke);
                            bool rapid = skill == 5 && stroke < ThunderRoll.Count-1;
                            float rimDuration = rapid ? .14f : skill == 1 || skill == 2 || skill == 5 ? .36f : .56f;
                            float rimPower = skill == 2 ? .83f + stroke*.31f :
                                skill == 5 ? ThunderRoll.Strength(stroke) : 1.18f;
                            stage.PulseVfxRimAround(field.Center, light, 4.6f, rimDuration * tail / speed, rimPower);
                        }
                        float power = (skill % 3 + 1) * 2.6f * energy;
                        stage.SetDynamicVfxLight(0, field.Center + new Vector3(0, .48f, -.65f), light, power, 7.5f, .10f);
                        stage.SetDynamicVfxLight(1, field.Center + Vector3.up * 2.8f, light, power * .81f, 9f, .12f);
                    }
                    yield return null;
                }
            }
        }

        // Camera-oriented cross section. Keep authored distances in a common metric, project
        // back along the viewing ray at the real front/rear depth to let sprites occlude the far side.
        private sealed partial class Tempest : IDisposable
        {
            private const float Tau = PI * 2, Units = 154;
            private const int Silk = 0, Mist = 1, White = 2, Blue = 3, Violet = 4, Leaf = 5, Cloud = 6, Star = 7;
            private static float Ease(float a, float b, float x) => SmoothStep(0, 1, (x - a) / (b - a));
            private static float Bell(float x, float a, float b, float c, float d) => Ease(a,b,x) * Ease(d,c,x);
            private static float Rand(float x) => Repeat(Sin(x * 77.891f + 43.347f) * 7123.835f, 1);
            private static Vector2 V(float x, float y) => new Vector2(x,y);
            private static Vector2 Dir(float a) => V(Cos(a),Sin(a));
            private static Vector2 Normal(Vector2 d) => V(-d.y,d.x);
            private struct Body
            {
                public Vector2 foot;
                public float height, width, depth, lift;
                public Vector2 Chest => foot - V(0, height * .52f + lift);
                public Vector2 Crown => foot - V(0, height * .86f + lift);
            }

            private readonly int skill, count;
            private readonly Camera camera;
            private readonly HD2DBattleActorView caster;
            private readonly HD2DBillboardSprite sprite;
            private readonly Vector3 source;
            private readonly Body[] actors;
            private readonly Material mat;
            private readonly Material skyMat;
            private int skyIndexCount;
            private readonly GameObject root;
            private readonly Mesh mesh;
            private readonly List<Vector3> positions = new List<Vector3>(10500);
            private readonly List<Vector4> uv = new List<Vector4>(10500);
            private readonly List<Color32> colors = new List<Color32>(10500);
            private readonly List<int> triangles = new List<int>(31500);
            private readonly Vector2[] path = new Vector2[384];
            private readonly float[] width = new float[384], depth = new float[384];
            public readonly Vector3 Center;
            private readonly float unit, radius, high, span, near, far;
            private readonly Vector3 right, down, forward, ray;
            private float plane, time;
            private static readonly Color Mint = new Color(.32f,1,.63f);
            private static readonly Color Ice = new Color(.32f,.75f,1);
            private static readonly Color Lilac = new Color(.63f,.27f,1);

            public Tempest(Transform parent, Shader shader, Camera cam, int index, HD2DBattleActorView caster,
                HD2DBattleActorView[] targets, Vector3 origin, Vector3 fallback, float height, float scale, bool charging = false)
            {
                camera = cam;
                skill = index;
                this.caster = caster;
                if (caster) sprite = caster.GetComponent<HD2DBillboardSprite>();
                source = origin;
                count = targets?.Length ?? 1;
                actors = new Body[count];
                right = cam.transform.right;
                down = -cam.transform.up;
                forward = cam.transform.forward;
                unit = scale / Units;
                Center = targets == null ? fallback : Vector3.zero;
                if (targets != null)
                    foreach (var target in targets) Center += target.transform.position / count;
                plane = Vector3.Dot(Center - cam.transform.position,forward);
                ray = cam.orthographic ? forward : (Center - cam.transform.position) / plane;
                float extent = 0, top = 0;
                near = -.42f;
                far = .46f;
                for (int i = 0; i < count; ++i)
                {
                    var tv = targets?[i];
                    Vector3 basePos = tv ? tv.transform.position : fallback;
                    float z = Vector3.Dot(basePos - Center, forward);
                    float s = (cam.orthographic ? 1 : plane / (plane + z)) * Units;
                    var actor = new Body {
                        foot = Project(basePos), depth = z,
                        width = (tv ? tv.BillboardWidth : height * .84f) * s,
                        height = (tv ? tv.BillboardHeight : height) * s,
                        lift = tv ? Max(0, tv.transform.position.y - tv.HomePosition.y) * s : 0
                    };
                    actors[i] = actor;
                    extent = Max(extent, Abs(actor.foot.x) + actor.width * .54f);
                    top = Max(top, actor.height - actor.foot.y);
                    near = Min(near,z - .52f);
                    far = Max(far,z + .42f);
                }
                span = Max(140, extent);
                radius = Clamp(span * 1.09f, 205, 670);
                high = Max(370, Min(695, Max(top + 178, radius * 1.62f)));
                root = new GameObject("BattleVFX_Tempest_" + index);
                root.transform.SetParent(parent, true);
                root.transform.position = Center;
                mat = new Material(shader) { renderQueue = 3035 };
                mesh = new Mesh { name = "TempestField" };
                mesh.MarkDynamic();
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = root.AddComponent<MeshRenderer>();
                if (Purple && !charging)
                {
                    // The canopy already wrote depth. Only the cloud and descending
                    // channels bypass it. Ground arcs still wrap around the actors.
                    skyMat = new Material(shader) { renderQueue = 3035 };
                    skyMat.SetInt("_ZTest", (int)CompareFunction.Always);
                    mat.renderQueue = 3036;
                    mr.sharedMaterials = new[] { skyMat, mat };
                }
                else mr.sharedMaterial = mat;
                mr.receiveShadows = false;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                if (skill < 3) SeedLeaves();
            }

            private Vector2 Project(Vector3 world)
            {
                var d = world - Center;
                if (!camera.orthographic)
                {
                    float z = Vector3.Dot(d,forward);
                    d = (d - z * ray) * (plane / (plane + z));
                }
                return V(Vector3.Dot(right,d),Vector3.Dot(d,down)) / unit;
            }

            private void Vertex(Vector2 p, float z, Vector4 data, Color32 color)
            {
                // At a shallow viewing angle the near arc of the footprint can intersect
                // the floor. Slide it along its own ray until it just clears ground level.
                Vector3 offset = (right * p.x + down * p.y) * unit;
                Vector3 direction = camera.orthographic ? ray : ray + offset / plane;
                if (direction.y < -.04f && offset.y + z * direction.y < .027f)
                    z = (.027f - offset.y) / direction.y;
                positions.Add(offset + direction * z);
                uv.Add(data);
                colors.Add(color);
            }

            private void Join(int i)
            {
                triangles.Add(i); triangles.Add(i+2); triangles.Add(i+1);
                triangles.Add(i+1); triangles.Add(i+2); triangles.Add(i+3);
            }

            private void Quad(Vector2 p, Vector2 u, Vector2 v, float z, int mode, Color ink, float opacity, float detail = 0)
            {
                if (opacity < .006f) return;
                int start = positions.Count;
                ink.a = Clamp01(opacity);
                Color32 c = ink;
                Vertex(p-u-v,z,new Vector4(-1,-1,mode,detail),c);
                Vertex(p+u-v,z,new Vector4(1,-1,mode,detail),c);
                Vertex(p-u+v,z,new Vector4(-1,1,mode,detail),c);
                Vertex(p+u+v,z,new Vector4(1,1,mode,detail),c);
                Join(start);
            }

            private void Glow(Vector2 p, float w, float h, float z, Color color, float a)
                => Quad(p,V(w,0),V(0,h),z,Mist,color,a);
            private void Spark(Vector2 p, float r, float z, float a, float angle = .3f)
            {
                var dir = Dir(angle) * r;
                Quad(p,dir,Normal(dir),z,Star,Color.white,a);
            }

            private void Strip(int n, int mode, float w, float power, float phase = 0, bool taper = false)
            {
                if (power < .006f || n < 1) return;
                // Keep wide lightning cross sections parallel. Rotating both
                // edges through every short kink folds the UVs over the core.
                bool heavyBolt = mode == Violet && !taper && phase > 6f;
                Vector2 across = heavyBolt ? Normal((path[n]-path[0]).normalized) : Vector2.zero;
                int previous = -1;
                for (int j = 0; j <= n; ++j)
                {
                    if (width[j] < .002f && (j == 0 || width[j-1] < .002f) && (j == n || width[j+1] < .002f))
                    { previous = -1; continue; }
                    // A wide glow on an acute corner would fold the strip over itself.
                    // Smooth the normals only. The core still passes through each jagged vertex.
                    int reach = (mode == Blue || mode == Violet) && phase > 3 ? 3 : 1;
                    var normal = heavyBolt ? across : Normal((path[Min(n,j+reach)] - path[Max(0,j-reach)]).normalized);
                    float u = (float)j / n;
                    float r = heavyBolt ? w : Max(.02f, width[j] * w);
                    Vector2 v = normal * r;
                    float a = power * (taper ? 1 - u * .69f : 1);
                    if (mode == Silk) a *= Lerp(.62f,1,Ease(.10f,-.10f,depth[j]));
                    Color32 ink = new Color(1,1,1,Clamp01(a));
                    int first = positions.Count;
                    Vertex(path[j]-v, depth[j], new Vector4(-1,u,mode,phase), ink);
                    Vertex(path[j]+v, depth[j], new Vector4( 1,u,mode,phase), ink);
                    if (previous >= 0) Join(previous);
                    previous = first;
                }
            }

            public float Draw(float t)
            {
                BeginMesh(t);
                float power = skill < 3 ? Wind(t) : Lightning(t);
                UploadMesh();
                return power;
            }

            private void BeginMesh(float t)
            {
                time = t;
                positions.Clear(); colors.Clear(); uv.Clear(); triangles.Clear();
                skyIndexCount = 0;
            }

            private void UploadMesh()
            {
                mesh.Clear(false);
                mesh.SetVertices(positions);
                mesh.SetUVs(0,uv);
                mesh.SetColors(colors);
                if (skyMat)
                {
                    mesh.subMeshCount = 2;
                    mesh.SetTriangles(triangles, 0, skyIndexCount, 0, false);
                    mesh.SetTriangles(triangles, skyIndexCount, triangles.Count - skyIndexCount, 1, true);
                }
                else mesh.SetTriangles(triangles,0,true);
            }

            public void Dispose()
            {
                Destroy(root);
                Destroy(mesh);
                Destroy(mat);
                if (skyMat) Destroy(skyMat);
            }
        }
    }
}
