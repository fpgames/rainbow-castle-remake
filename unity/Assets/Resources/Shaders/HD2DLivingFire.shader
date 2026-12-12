Shader "RainbowEngine/HD2DLivingFire"
{
    // 《彩虹城堡》HD-2D 活火着色器（Batch A 火焰 / 爆炸 6 招的主体）。
    // 不贴任何画好的火：火焰的形状、明暗、火舌全部由沿流向滚动的噪声场实时算出，
    // 细节纹理沿局部流向分层采样，热度连续映射到五个色锚点，局部峰值进入 HDR 泛光。
    // 输出预乘 Alpha（Blend One OneMinusSrcAlpha）：火焰本体是 AlphaBlend 色块，外圈辉光是同一 Pass 里的加色项，叠多少层都不会白糊。
    //   Mode 0 火柱（竖直面片：uv.x 横截面，uv.y 自下而上）
    //   Mode 1 火带（沿路径的带子：uv.x 沿长度，uv.y 横截面；螺旋 / 龙卷 / 弧线）
    //   Mode 2 地面火盘 / 冲击环（uv 为 -1..1 的平铺地面片）
    //   Mode 3 火苗粒子（每颗是一朵会扭动、分叉、冷却、碎裂的火舌）
    //   Mode 4 烟团粒子（赛璐璐暗烟，底部被火光照亮）
    //   Mode 5 爆炸穹顶 / 火球壳（球面网格：菲涅尔亮边 + 外翻火流）
    //   Mode 6 柔光（纯加色） / Mode 7 余烬（白热芯与橙色光晕）
    //   Mode 8 怪物近侧的弧面火舌（从两侧包到身前，火浪沿弧面滚动）
    // 项目后处理未开色调映射：线性值超过 1 直接截断，所以色阶的绿通道按最终颜色给，仅在高热区提供超白亮度。
    Properties
    {
        _FireDetail ("Strands / Turbulence / Fissures / Grain", 2D) = "gray" {}
        _Mode ("Mode", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
        _UprightAxis ("Vertical axis WS / enable", Vector) = (0, 0, 0, 0)
        _Tint ("Tint (linear)", Vector) = (1, 1, 1, 1)
        _Seed ("Seed", Float) = 0
        _Alpha ("Alpha", Float) = 1
        _Speed ("Time scale", Float) = 1
        _P0 ("Param 0", Vector) = (0, 0, 0, 0)
        _P1 ("Param 1", Vector) = (0, 0, 0, 0)
        _P2 ("Param 2", Vector) = (0, 0, 0, 0)
        _P3 ("Param 3", Vector) = (0, 0, 0, 0)
        // 线性色彩空间取值（换算自定稿图 sRGB：猩红 205,38,12 / 橙红 238,78,14 / 橙 255,130,24 / 金 255,196,64 / 白金 255,238,180）
        _C0 ("Ramp 0 scarlet edge", Vector) = (0.70, 0.020, 0.004, 1)
        _C1 ("Ramp 1 red-orange", Vector) = (0.95, 0.075, 0.004, 1)
        _C2 ("Ramp 2 orange", Vector) = (1.10, 0.23, 0.007, 1)
        _C3 ("Ramp 3 gold", Vector) = (1.18, 0.56, 0.050, 1)
        _C4 ("Ramp 4 white-hot", Vector) = (1.22, 0.88, 0.45, 1)
        _GlowColor ("Outer glow (linear)", Vector) = (0.90, 0.12, 0.010, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+30"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HD2DLivingFire"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv         : TEXCOORD0;
                half4  color      : COLOR;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
            };

            TEXTURE2D(_FireDetail);
            SAMPLER(sampler_FireDetail);

            float4 Detail(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_FireDetail, sampler_FireDetail, uv);
            }

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float4 _Tint;
                float _Seed;
                float _Alpha;
                float _Speed;
                float4 _P0;
                float4 _P1;
                float4 _P2;
                float4 _P3;
                float4 _UprightAxis;
                float4 _C0;
                float4 _C1;
                float4 _C2;
                float4 _C3;
                float4 _C4;
                float4 _GlowColor;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.53);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // X 方向按 period 无缝循环（绕圈的角度坐标用）
            float vnoiseTileX(float2 p, float period)
            {
                float px = max(2.0, floor(period + 0.5));
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float x0 = fmod(fmod(i.x, px) + px, px);
                float x1 = fmod(x0 + 1.0, px);
                float a = hash21(float2(x0, i.y));
                float b = hash21(float2(x1, i.y));
                float c = hash21(float2(x0, i.y + 1.0));
                float d = hash21(float2(x1, i.y + 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = vnoise(p) * 0.55;
                v += vnoise(p * 2.03 + 11.7) * 0.30;
                v += vnoise(p * 4.01 + 23.1) * 0.15;
                return v;
            }

            float fbmTileX(float2 p, float period)
            {
                float v = vnoiseTileX(p, period) * 0.55;
                v += vnoiseTileX(p * 2.0 + float2(0.0, 11.7), period * 2.0) * 0.30;
                v += vnoiseTileX(p * 4.0 + float2(0.0, 23.1), period * 4.0) * 0.15;
                return v;
            }

            // 两股火流的速度不同，细丝随大形卷曲，在热区聚成短促亮斑。
            float strands(float2 uv, float time)
            {
                float4 flow = Detail(uv);
                float4 fine = Detail(uv * float2(1.83, 1.41) + float2(0.035 * flow.g, -time * 0.28));
                return (flow.r - 0.42) + (fine.r - 0.42) * 0.61 + (flow.g - 0.5) * 0.45 + (flow.a - 0.5) * 0.14;
            }

            half4 CelFire(float h, float edge, float glowAmt, float hotGain)
            {
                float w = clamp(fwidth(h) * 0.48, 0.035, 0.14);
                float a = smoothstep(edge - w, edge + 0.42 + w, h);
                half3 c = lerp(_C0.rgb, _C1.rgb, smoothstep(0.14, 0.38, h));
                c = lerp(c, _C2.rgb, smoothstep(0.28, 0.56, h));
                c = lerp(c, _C3.rgb, smoothstep(0.48, 0.79, h));
                c = lerp(c, _C4.rgb, smoothstep(0.68, 1.00, h) * hotGain);
                c += half3(1.75, 0.65, 0.47) * smoothstep(0.85, 1.48, h) * hotGain;
                float g = smoothstep(-0.01, edge + 0.25, h);
                half3 glow = _GlowColor.rgb * g * glowAmt * (1.0 - a);
                return half4(c * a * _Tint.rgb + glow, a);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                if (_UprightAxis.w > 0.5)
                {
                    // 俯视镜头会让画面两侧的竖线向外倾斜。只抵消柱轴的水平透视偏移，
                    // 火带相对中轴的半径、前后深度和遮挡关系仍由原始网格决定。
                    float4 foot = TransformWorldToHClip(_UprightAxis.xyz);
                    float4 rise = mul(UNITY_MATRIX_VP, float4(0, posWS.y - _UprightAxis.y, 0, 0));
                    OUT.positionCS.x += foot.x * rise.w / max(foot.w, 0.0001) - rise.x;
                }
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(posWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _Speed;
                float seed = _Seed;
                half4 vc = IN.color;
                float mode = _Mode;

                // Mode 8：近侧弧面。_P1.xy = 吞没进度、浪高。两侧残焰先起，主浪穿过身体后退回脚边。
                if (mode > 7.5)
                {
                    float u = IN.uv.x, side = 2.0 * u - 1.0;
                    float t0 = t * _P0.x;
                    float v = IN.uv.y;
                    // 三级爆炸是一道横向行进的波，火焰从爆心向外卷，越靠两侧越晚抵达。
                    float wide = _P1.z;
                    float age = _P1.w - 0.025 - abs(side) * 0.225;
                    float burst = lerp(_P1.x, smoothstep(0.0, 0.145, age) * (1.0 - smoothstep(0.30, 0.63, age)), wide);
                    float alpha = _Alpha * lerp(1.0, smoothstep(0.0, 0.11, age) * (1.0 - smoothstep(0.45, 0.83, age)), wide);
                    float drift = lerp(_P0.y, side * 1.35, wide);
                    float sweep = lerp(_P0.y * t0, side * saturate(_P1.w) * 1.19, wide);
                    float scale = lerp(1.0, 3.4, wide);
                    float p = (u - 0.5) * scale;
                    // 用弧面高度采样，火纹在浪头退去时继续往上跑。
                    float2 flowUV = float2(p * 1.38 - sweep + seed, v * 0.81 - t0 * 0.92);
                    float4 flow = Detail(flowUV);
                    float bend = (flow.g - 0.5) * (0.09 + v * 0.17);
                    float x = p + bend - v * (drift * 0.36 + side * _P0.z * 0.87);
                    float lobe = vnoise(float2(x * 8.5 - sweep * 3.1 + seed, v * 1.47 - t0 * 2.46));
                    float silk = strands(float2(x * 1.36 + seed - sweep * 0.68, v * 0.83 - t0 * 1.21), t0);
                    float key = abs(side) + (flow.g - 0.50) * 0.24 + (lobe - 0.50) * 0.29;
                    float taper = smoothstep(lerp(0.46, 0.72, wide), 1.0, key);
                    float surge = smoothstep(0.0, 0.99, burst - 0.14 * side * _P0.y);
                    float crest = lerp(0.35 + abs(side) * 0.25, _P1.y, surge);
                    crest += 0.11 * sin(p * 11.0 - sweep * 4.0 + flow.g * 2.0 + seed) * surge;
                    float y = v / max(0.25, crest);
                    float h = 1.01 - y * 1.38 + (lobe - 0.5) * 0.96 + silk * 0.67;
                    h += 0.14 * sin(p * 23.0 - t0 * 5.0 + seed + flow.g * 3.0);
                    h += 0.24 * surge + 0.06 * abs(side);
                    h -= (1.0 - alpha) * (0.65 + 0.55 * flow.g) + taper * 0.96;
                    float edge = smoothstep(0.01, 0.19, v + 0.11 * (flow.r - 0.5) + 0.055 * (lobe - 0.5));
                    edge *= 1.0 - smoothstep(0.70, 1.0, max(v, y));
                    edge *= (1.0 - smoothstep(lerp(0.56, 0.76, wide), 0.98, abs(side))) * (1.0 - 0.82 * taper);
                    half4 fire = CelFire(h, 0.17, 0.47, 0.83);
                    fire.rgb *= lerp(half3(1.40, 0.64, 0.35), half3(1.54, 1.02, 0.60), smoothstep(0.55, 1.19, h));
                    fire.a *= lerp(0.67, 0.99, surge);
                    return fire * (edge * alpha * _P0.w);
                }

                // Mode 7：粒子网格的中央是白炽微粒，周围保留暖光晕，冷却时逐渐熄灭。
                if (mode > 6.5)
                {
                    float r2 = dot(IN.uv.xy, IN.uv.xy);
                    float flicker = 0.83 + 0.17 * sin(IN.uv.z * 85.0 + t * 21.0);
                    float energy = vc.a * vc.r * (1.0 - smoothstep(0.52, 1.0, IN.uv.w)) * flicker;
                    float core = exp(-r2 * 84.0);
                    return half4((half3(5.5, 2.85, 1.19) * core + half3(1.14, 0.22, 0.024) * exp(-r2 * 6.8)) * energy * _Alpha, 0);
                }

                // ---------------- Mode 6: 柔光（纯加色） ----------------
                if (mode > 5.5)
                {
                    // _P0 = (衰减指数, 芯部增亮, 0, 0)
                    float2 q = IN.uv.xy * 2.0 - 1.0;
                    // 一级火焰的横向光带在两端平滑收束，光针在等比例坐标中独立闪烁。
                    if (_P0.w > 1.5)
                    {
                        float across = abs(q.y);
                        float spine = exp(-across * across * 144.0);
                        float halo = exp(-across * 4.4) * (1.0 - smoothstep(0.66, 1.0, across));
                        float ramp = smoothstep(0.0, 0.12, IN.uv.x) * (0.76 + 0.24 * IN.uv.x);
                        half3 beam = half3(2.9, 1.64, 0.79) * spine + half3(1.24, 0.23, 0.032) * halo;
                        return half4(beam * ramp * _Alpha, 0);
                    }
                    float flareLine = 0.0;
                    if (_P0.w > 0.5)
                    {
                        float ax = abs(q.x);
                        float band = exp(-abs(q.y) * 52.0) + 0.19 * exp(-abs(q.y) * 9.0);
                        flareLine = band * (1.0 - smoothstep(0, 1, ax)) * (0.95 - q.x * 0.82);
                        q.x *= 2.526;
                    }
                    float r = length(q);
                    float g = pow(saturate(1.0 - r), max(0.2, _P0.x));
                    g += _P0.y * pow(saturate(1.0 - r), max(0.2, _P0.x) * 4.0);
                    // 爆心光针，沿四条轴向分别衰减，避免放大整片底光。
                    if (_P0.z > 0)
                    {
                        float2 d = abs(q);
                        float axial = min(d.x, d.y);
                        float diag = abs(d.x - d.y) * 0.707;
                        float ray;
                        if (_P0.w > 0.5)
                        {
                            float2 skew = abs(float2(q.x * 0.92 + q.y * 0.39, q.y * 0.92 - q.x * 0.39));
                            ray = exp(-axial * 146.0) + 0.57 * exp(-diag * 125.0);
                            ray += 0.65 * exp(-min(skew.x,skew.y) * 96.0);
                            g += 1.03 * exp(-r * r * 19.0);
                        }
                        else ray = exp(-axial * 135.0) + 0.80 * exp(-diag * 115.0);
                        g += _P0.z * ray * pow(saturate(1.0 - r), 1.55);
                    }
                    return half4((_Tint.rgb * g + half3(1.39, 0.58, 0.15) * flareLine) * _Alpha, 0.0);
                }

                // ---------------- Mode 5: 爆炸穹顶 / 火球壳 ----------------
                if (mode > 4.5)
                {
                    // 球面网格 uv.x = 经度 0..1，uv.y = 纬度 0（底）..1（顶）
                    // _P0 = (火流上窜速度, 火流密度, 轮廓亮边强度, 内腔染色不透明度)
                    // _P1 = (撑开进度 0..1, 燃尽 0..1, 热度, 辉光)
                    // 结构：通透的橙色内腔（平滑低不透明度，透出里面的角色）+ 只在轮廓附近成形的赛璐璐火流（沿壳往上窜）
                    float3 n = normalize(IN.normalWS);
                    float3 v = normalize(IN.viewDirWS);
                    float fres = 1.0 - abs(dot(n, v));
                    float fr = fres * fres;
                    float lat = IN.uv.y;
                    float dens = max(0.5, _P0.y);
                    float n1 = fbmTileX(float2(IN.uv.x * 18.0 * dens, lat * 3.2 - t * _P0.x), 18.0 * dens);
                    float n2 = vnoiseTileX(float2(IN.uv.x * 52.0 * dens, lat * 9.0 - t * _P0.x * 1.8 + 3.1), 52.0 * dens);
                    float er = _P1.y;
                    // 火流：轮廓处成形，正对镜头处低于阈值（只剩通透染色）
                    float hS = fr * _P0.z * (0.85 + 0.30 * n2) + (n1 - 0.55) * 0.95 * (0.30 + 0.70 * fr) + (n2 - 0.5) * 0.22 * fr;
                    hS += strands(float2(IN.uv.x * 5.0, lat * 1.3 - t * 0.74), t) * fr * 0.68;
                    hS *= 0.80 + 0.30 * smoothstep(0.0, 0.6, lat);
                    hS -= er * (0.9 + 0.7 * (1.0 - n1));
                    hS *= 1.0 - smoothstep(0.80, 1.0, er);   // 燃尽到 1 时保证一丝不剩
                    hS *= _P1.z;
                    half4 cel = CelFire(hS, 0.30, _P1.w, 1.0);
                    // 通透内腔：轮廓更浓、中心更淡，带一点流动的明暗
                    float fillA = _P0.w * (0.30 + 0.70 * fr) * (0.70 + 0.45 * n1) * saturate(1.0 - er * 1.4);
                    half3 fillC = lerp(_C2.rgb * 0.92, _C3.rgb, saturate(fr * 0.7 + (n1 - 0.5) * 0.7)) * _Tint.rgb;
                    half4 o = cel + (1.0 - cel.a) * half4(fillC * fillA, fillA);
                    o.rgb *= half3(1.13, 0.87, 0.41);
                    o.rgb += half3(1.90, 0.45, 0.038) * (exp(-lat * 39.0) + fr * 0.17) * (1.0 - er);
                    return o * _Alpha * vc.a;
                }

                // ---------------- Mode 4: 烟团粒子 ----------------
                if (mode > 3.5)
                {
                    // uv.xy = 局部 -1..1，uv.z = 种子，uv.w = 寿命 0..1；顶点色 r = 底部火光 0..1，a = 不透明度
                    // 赛璐璐积云：4~5 个圆鼓包并集，每个鼓包按自己的球面法线分 3 档明暗（左上受光），底部被火光照成橙红
                    float2 q = IN.uv.xy;
                    // 避免插值精度的小误差在 hash 中放大为横穿烟团的切痕。
                    float s = round(IN.uv.z * 4096.0) / 4096.0;
                    float life = IN.uv.w;
                    float grow = 0.78 + 0.22 * saturate(life * 2.5);
                    float best = -9.0;
                    float2 nrm = float2(0.0, 1.0);
                    [unroll] for (int i = 0; i < 5; i++)
                    {
                        float fi = (float)i;
                        float2 c = (float2(hash21(float2(s * 37.0 + fi, 1.3)), hash21(float2(s * 53.0 + fi, 7.9))) - 0.5) * float2(0.70, 0.46);
                        c.y += (fi < 1.5 ? 0.12 : -0.06);
                        c += float2(sin(t * 0.6 + fi * 2.1 + s * 9.0), cos(t * 0.5 + fi * 1.7 + s * 5.0)) * 0.025;
                        float rad = lerp(0.40, 0.58, hash21(float2(s * 71.0 + fi, 3.7))) * grow;
                        float2 dq = (q - c) / rad;
                        float f = 1.0 - length(dq);
                        // 火云内部相邻涡团的法线连续过渡，防止受光在交界处突变。
                        float weight = _P3.x > 0.5 ? smoothstep(-0.19, 0.19, f - best) : step(best, f);
                        nrm = lerp(nrm, dq, weight);
                        best = max(best, f);
                    }
                    // 边缘轻微起伏 + 末期被噪声由外向内吃散
                    float inner = fbm(q * 2.2 + float2(s * 17.0, -life * 1.2));
                    float cloud = Detail(q * 0.84 + float2(s, -life * 0.35)).g - 0.5;
                    float d = best + cloud * 0.36 + (inner - 0.5) * 0.10 - smoothstep(0.40, 1.0, life) * (0.55 + 0.6 * inner);
                    float w = max(fwidth(d) * 1.1, 0.012);
                    float a = smoothstep(-0.10 - w, 0.18 + w, d) * (1.0 - smoothstep(0.82, 1.0, max(abs(q.x), abs(q.y))));
                    float3 n3 = float3(nrm, sqrt(saturate(1.0 - dot(nrm, nrm))));
                    float lit = dot(n3, normalize(float3(-0.45, 0.70, 0.55)));
                    // 线性空间：sRGB 约 (28,20,22) / (52,38,36) / (84,64,56) 的炭烟
                    half3 dark = half3(0.011, 0.007, 0.008);
                    half3 mid = half3(0.034, 0.019, 0.017);
                    half3 hi = half3(0.088, 0.052, 0.040);
                    float wl = max(fwidth(lit), 0.19);
                    half3 c = lerp(dark, mid, smoothstep(0.05 - wl, 0.05 + wl, lit));
                    c = lerp(c, hi, smoothstep(0.62 - wl, 0.62 + wl, lit));
                    // 底部火光：朝下的面被下方火焰照亮（两档：橙红 / 金橙）
                    float under = saturate(-n3.y * 0.9 + 0.25 - q.y * 0.35) * vc.r * (1.0 - life * 0.85);
                    float wu = max(fwidth(under), 0.16);
                    c = lerp(c, half3(0.55, 0.050, 0.006), smoothstep(0.42 - wu, 0.42 + wu, under) * 0.92);
                    c = lerp(c, half3(1.05, 0.26, 0.010), smoothstep(0.72 - wu, 0.72 + wu, under) * 0.90);
                    if (_P3.x > 0.5)
                    {
                        float hot = saturate(0.39 - 0.51 * n3.y - 0.24 * q.y + 0.41 * cloud + 0.18 * inner)
                            * (1.0 - smoothstep(0.27, 0.92, life));
                        c = lerp(half3(0.036, 0.007, 0.008), half3(0.33, 0.023, 0.007), smoothstep(0.06, 0.55, hot));
                        c = lerp(c, half3(1.45, 0.26, 0.014), smoothstep(0.54, 0.96, hot));
                        c += half3(0.66, 0.115, 0.012) * exp(-abs(d)*7.0) * hot;
                    }
                    if (_P3.x > 1.5)
                    {
                        // 爆心的暖光从烟团下方透出，火焰消退时先收掉烟芯的亮带。
                        float heat = saturate(0.40 - 0.49 * n3.y - 0.25 * q.y + 0.27 * cloud - 0.15 * inner)
                            * (1.0 - smoothstep(0.17, 0.73, life));
                        a = smoothstep(-0.03-w, 0.025+w, d + (0.5-inner)*0.1 - 0.25*cloud) * (1.0-smoothstep(0.87, 1.0, max(abs(q.x),abs(q.y))));
                        c = lerp(half3(0.106, 0.045, 0.036), half3(0.31, 0.079, 0.031), smoothstep(0.16, 0.35, heat));
                        c = lerp(c, half3(1.32, 0.32, 0.018), smoothstep(0.43, 0.51, heat));
                        c += half3(0.77, 0.53, 0.11) * smoothstep(0.65, 0.73, heat);
                        c *= 0.40 + 0.60 * smoothstep(0.05, 0.15, d);
                    }
                    c *= (1.0 + 0.78 * cloud);
                    c += half3(0.89, 0.18, 0.015) * exp(-abs(d) * 12.0) * under;
                    c *= _Tint.rgb;
                    float al = a * vc.a * _Alpha;
                    return half4(c * al, al);
                }

                // ---------------- Mode 3: 火苗粒子 ----------------
                if (mode > 2.5)
                {
                    // uv.xy = 局部 -1..1（+y = 火尖），uv.z = 种子，uv.w = 寿命 0..1
                    // 顶点色：r = 初始热度 0..1，g = 额外碎裂 0..1，a = 不透明度
                    // _P0 = (扭动幅度, 扭动频率, 碎裂度, 辉光)
                    float2 q = IN.uv.xy;
                    float s = IN.uv.z;
                    float life = IN.uv.w;
                    float ty = q.y * 0.5 + 0.5;                 // 0 = 火根，1 = 火尖
                    float tf = t * (1.0 + s * 0.6);
                    if (_P3.y > 0.5 && _P3.y < 1.5)
                    {
                        // 低阶爆炸由五个向外滚动的卷焰组成，内侧留一个暗涡。
                        float2 p = q * float2(1.20, 1.12);
                        p.y += 0.17;
                        p.x += 0.18 * sin(4.6 * p.y + s * 9.0 + life * 3.0);
                        float4 roll = Detail(p * 0.34 + float2(s * 3.1, -life * 0.53));
                        float r = length(p + (roll.g - 0.5) * 0.24);
                        float h = 1.38 - r * 1.46 + (roll.r - 0.43) * 0.39;
                        h -= 1.15 * exp(-dot(p - float2(0.04,-0.21),p - float2(0.04,-0.21)) * 23.0);
                        h -= smoothstep(0.51, 0.94, life) * (1.03 + roll.g);
                        half4 o = CelFire(h * vc.r, 0.08, 0.93, 1.0);
                        o.rgb *= lerp(half3(1.50, 0.20, 0.093), half3(1.61, 1.43, 0.91), smoothstep(0.60, 0.99, h));
                        o.rgb += half3(0.55, 0.019, 0.002) * smoothstep(0.12, 0.37, h);
                        return o * vc.a * _Alpha;
                    }
                    // 火舌整体扭动：越往尖端摆得越大，噪声从根部往尖端流（火在往上窜）
                    float wig = vnoise(float2(ty * _P0.y - tf * 6.0 + s * 31.0, s * 17.0)) - 0.5;
                    float wig2 = vnoise(float2(ty * _P0.y * 2.3 - tf * 9.0 + s * 7.0, s * 3.0 + 5.0)) - 0.5;
                    q.x += (wig * 0.95 + wig2 * 0.35) * _P0.x * ty * ty;
                    // 圆底尖头的火舌轮廓
                    float wdt = 0.86 * sqrt(saturate(ty * 2.6)) * pow(saturate(1.0 - ty), 0.95);
                    // 爆炸中卷起的热气团。大涡决定冠部凹凸，小涡掏出暗部，露出后面的烟。
                    float roll = _P3.x;
                    float eddy = 0;
                    if (roll > 0)
                    {
                        float2 uv = float2(q.x * 0.46 + s * 9, ty * 0.88 - life * 0.67);
                        float4 plume = Detail(uv);
                        eddy = plume.g - 0.5 + 0.34 * (plume.r - 0.44);
                        wdt = lerp(wdt, sqrt(saturate(1.0 - q.y * q.y)) * (0.63 - 0.16 * q.y + eddy * 0.55), roll);
                    }
                    float shape = 1.0 - abs(q.x) / max(wdt, 0.001);
                    // 内部碎裂 + 分叉：往上流的噪声把火尖撕成两三股
                    float brk = fbm(float2(q.x * 2.4 + s * 9.0, ty * 3.0 - tf * 5.0 + s * 4.0));
                    float h = shape * 1.18 + (brk - 0.5) * 0.55 * (0.4 + ty);
                    // 尖端被往上流的噪声撕成两三股
                    float fork = vnoise(float2(q.x * 5.0 + s * 3.0, ty * 2.0 - tf * 4.0));
                    h -= smoothstep(0.45, 1.0, ty) * smoothstep(0.45, 0.8, fork) * 0.45;
                    float4 tongues = Detail(float2(q.x * 0.56 + s, ty * 0.50 - tf * 0.74));
                    h += (tongues.r + tongues.g - 0.93) * 0.68;
                    h += roll * (eddy * 1.58 - 0.18 - 0.26 * ty);
                    h *= 1.34 - 0.47 * ty;
                    h *= vc.r * (1.0 - 0.44 * life);
                    h -= (smoothstep(0.45, 1.0, life) * 0.45 + vc.g * 0.3) * (0.5 + brk) * _P0.z;
                    h *= 1.0 - smoothstep(0.78, 1.0, abs(IN.uv.x));
                    h *= smoothstep(0.0, 0.07, ty) * (1.0 - smoothstep(0.87, 1.0, ty));
                    if (_P3.y > 1.5 && _P3.y < 2.5)
                        h = lerp(h, shape * 1.25 * vc.r * (1.0 - 0.48 * life), 0.46) * (1.0 - smoothstep(0.81, 1.0, ty));
                    half4 o = CelFire(h, 0.16, _P0.w, saturate(vc.r * 1.2));
                    if (_P3.y > 2.5) o.rgb *= half3(2.8, 2.3, 2.14);
                    else if (_P3.y > 1.5) o.rgb *= half3(1.57, 1.12, 0.61);
                    return o * vc.a * _Alpha;
                }

                // ---------------- Mode 2: 地面火盘 / 冲击环 ----------------
                if (mode > 1.5)
                {
                    // uv -1..1 平铺在地面
                    // _P0 = (外沿亮环半径, 亮环宽度, 盘内熔岩强度 0..1, 火舌高度)
                    // _P1 = (显现半径 0..1.2, 燃尽 0..1, 外流速度, 冲击前沿亮度)
                    // _P2 = (热度, 辉光, 中心热区半径, 裂地模式：1 = 盘内只亮熔岩裂缝、其余透出地面)
                    float2 q = IN.uv.xy * 2.0 - 1.0;
                    float r = length(q);
                    float ang = atan2(q.y, q.x) / 6.2831853 + 0.5;
                    float tf = t * _P1.z;
                    float aN = fbmTileX(float2(ang * 18.0, r * 3.0 - tf * 1.2 + seed), 18.0);
                    float aN2 = vnoiseTileX(float2(ang * 46.0, r * 6.0 - tf * 2.3 + seed * 2.0), 46.0);
                    float R = _P0.x;
                    float W = max(0.004, _P0.y);
                    // _P3.x 区分龙卷碎火、空中冲击波和穹顶下的熔岩地表。
                    if (_P3.x > 3.5)
                    {
                        float front = _P1.x;
                        float fade = (1.0 - smoothstep(0.02, 0.96, _P1.y)) * _Alpha * vc.a;
                        // 亮环最外侧仍有散射光，需要在地面四边形的边界之内完全淡出。
                        fade *= 1.0 - smoothstep(0.88, 0.995, r);
                        float cover = 1.0 - smoothstep(front - 0.045, front + 0.02, r);
                        float rr = min(R, front);
                        float dist = abs(r - rr);
                        float aa = max(0.006, fwidth(r) * 0.6);
                        if (_P3.x < 4.5)
                        {
                            // 炎柱的两道冲击波之间保留暗金色地面，裂纹固定，热量向外传递。
                            float4 stone = Detail(q * 1.17 + seed);
                            float seam = smoothstep(0.082, 0.49, stone.b);
                            float pulse = exp(-abs(r - rr + 0.164 + (aN - 0.5)*0.014) * 56.0);
                            float rim = exp(-dist / (aa + 0.005)) + 0.11 * exp(-dist * 23.0);
                            float pool = exp(-r*r*14.8);
                            float scorch = (0.22 + stone.g * 0.75) * (0.53 + 0.57 * aN2);
                            half3 hot = half3(1.05, 0.023, 0.001) * scorch + half3(6.2, 1.58, 0.32) * pool
                                + half3(12.0, 1.62, 0.22) * seam * (0.44 + pool + scorch * 0.65);
                            hot += half3(9.0, 1.73, 0.43) * pulse * (0.66 + aN2 * 0.44);
                            hot *= 1.0 - smoothstep(rr - 0.08, rr, r);
                            hot += half3(10.2, 1.90, 0.62) * rim * smoothstep(0.02, 0.24, front);
                            float jets = vnoiseTileX(float2(ang * 78.0, r * 6.0 - tf * 3.3), 78.0);
                            float lip = 1.0 - smoothstep(0.22, 0.44 + 0.12*jets, r);
                            hot += half3(4.7, 2.84, 1.98) * cover * lip * (0.27 + jets);
                            hot += half3(1.26,0.072,0.009) * exp(-abs(r-rr)*16.0);
                            return half4(hot * fade, 0.76 * cover * fade * (1.0 - smoothstep(R-0.1, R, r)));
                        }
                        if (_P3.x < 5.5)
                        {
                            float edge = exp(-dist / (aa + 0.004));
                            float dust = exp(-dist * 16.0) * (0.45 + 0.45 * aN2);
                            half3 c = half3(1.12, 0.63, 0.28) * (edge + dust) + half3(0.86, 0.17, 0.014) * exp(-r*r*3.6);
                            return half4(c * fade * cover, 0);
                        }
                        // 二级爆炸的脚下亮圈有向外辐射的短火花。
                        float spokes = vnoiseTileX(float2(ang * 128.0, r * 1.6 - tf * 3.0), 128.0);
                        float rim = exp(-dist / (aa + 0.006)) + exp(-dist * 19.0) * (0.06 + 1.07 * pow(spokes, 4.0));
                        half3 hot = half3(6.2, 1.16, 0.20) * rim + half3(2.15, 0.13, 0.009) * exp(-r*r*3.3);
                        hot += half3(4.8,1.77,0.34) * (1.0 - smoothstep(0.02,0.37+spokes*0.16,r)) * cover;
                        hot += half3(3.3,0.56,0.072) * exp(-dist*11.0) * smoothstep(0.62,0.96,spokes);
                        return half4(hot * fade * smoothstep(0.01, 0.14, front), 0);
                    }
                    if (_P3.x > 0.5)
                    {
                        float reach = _P1.x;
                        float erode = _P1.y;
                        float fade = _Alpha * vc.a * (1.0 - smoothstep(0.10, 1.0, erode));
                        float advance = 1.0 - smoothstep(reach - 0.065, reach + 0.015, r);
                        float4 grain = Detail(float2(ang * 4.0 - tf * 0.24, r * 2.7 - tf * 0.48));
                        if (_P3.x < 1.5)
                        {
                            // 两排错位的断续红炭，亮点沿切线掠过，中心只留柔光。
                            float dr = r - R + (aN - 0.5) * 0.082;
                            float embers = exp(-abs(dr) * 36.0) * smoothstep(0.2, 0.73, grain.r + 0.20 * aN2);
                            embers += exp(-abs(dr + 0.058 + (aN2 - 0.5) * 0.05) * 54.0) * smoothstep(0.38, 0.78, grain.g);
                            float heat = exp(-abs(dr) * 16.0) * (0.26 + 0.57 * aN2);
                            float grainMask = vnoiseTileX(float2(ang * 136.0 - tf * 8.0, r * 39.0 + seed), 136.0);
                            embers *= 0.16 + 2.7 * smoothstep(0.30, 0.86, grainMask);
                            half3 c = half3(2.70, 0.042, 0.001) * heat + half3(5.5, 1.49, 0.145) * embers;
                            c += half3(1.92, 0.055, 0.004) * exp(-r * r * 8.0);
                            return half4(c * advance * fade, 0);
                        }
                        if (_P3.x < 2.5)
                        {
                            // 多条细密的冲击线围绕高速外推的波峰，前后缘由透视自然压缩。
                            float radius = min(R, reach * 0.84);
                            float dr = (r - radius) / _P3.y;
                            float w = max(0.014, fwidth(dr) * 0.84);
                            float crest = exp(-abs(dr) / w) + 0.54 * exp(-abs(dr + 0.026) / w)
                                + 0.28 * exp(-abs(dr - 0.014) / w);
                            float skirt = exp(-abs(dr) * 25.0) * (0.65 + grain.g * 0.6);
                            half3 c = half3(2.80, 1.37, 0.41) * crest + half3(1.47, 0.58, 0.064) * skirt;
                            // 地面网格的 +V 朝远处，后半环位于火柱和穹顶背后。
                            float nearSide = 1.0 - smoothstep(-0.025, 0.025, q.y);
                            // 下环在队列正前方减弱，维持角色上半身的轮廓。
                            float frontal = _P3.y > 1.0 ? lerp(0.29, 1.0, smoothstep(0.12, 0.62, abs(q.x))) : 1.0;
                            float section = _P3.z > 0.0 ? nearSide * frontal : (1.0 - nearSide) * 0.69;
                            float tail = 1.0 - smoothstep(0.9, 0.995, r);
                            return half4(c * fade * section * tail * smoothstep(0.08, 0.42, reach), 0);
                        }
                        // 裂缝穿过穹顶根部继续向外延展，外围自然暗掉，不在贴片边缘画圈。
                        float4 rock = Detail(q * 1.27 + seed);
                        float seam = smoothstep(0.043, 0.53, rock.b);
                        float falloff = 1.0 - smoothstep(0.63, 0.98, r + 0.11 * (rock.g - 0.5));
                        float heat = falloff * advance * fade;
                        float rim = exp(-abs(r - 0.599 - (aN - 0.5) * 0.008) * 73.0);
                        float pool = exp(-r * r * 16.0) * (0.74 + 0.46 * aN);
                        float wave = exp(-abs(r - 0.28 - (aN - 0.5) * 0.12) * 30.0) * aN2;
                        float molten = seam * (0.39 + 0.64 * rock.g + 0.29 * aN);
                        half3 c = half3(0.32, 0.015, 0.002) * (0.3 + rock.g)
                            + half3(6.50, 0.98, 0.016) * molten + half3(5.6, 1.12, 0.11) * rim
                            + half3(2.12, 0.27, 0.016) * (pool + wave);
                        return half4(c * heat, 0.17 * heat);
                    }
                    // 外沿亮环：被火舌撕开的锯齿外缘
                    float dr = r - R - (aN - 0.5) * W * 2.2 - (aN2 - 0.5) * W * 0.9;
                    float rim = exp(-dr * dr / (W * W));
                    float lick = smoothstep(0.0, 1.0, saturate(1.0 - abs(dr) / (W * (1.0 + _P0.w * 3.0 * aN))));
                    // 盘内：外流的同心波纹 + 放射纹 + 中心热区
                    float ripple = vnoise(float2(r * 16.0 - tf * 4.0, ang * 9.0 + seed));
                    float radial = vnoiseTileX(float2(ang * 34.0, r * 2.2 - tf * 1.6), 34.0);
                    float crackN = vnoise(float2(ang * 26.0 + seed, r * 7.0 - tf * 0.6));
                    float crack = 1.0 - smoothstep(0.0, 0.07, abs(crackN - 0.5));
                    float inner = (0.12 + 0.17 * smoothstep(0.2, R, r) + (ripple - 0.5) * 0.34 + (radial - 0.5) * 0.14 - crack * 0.14)
                        * _P0.z * smoothstep(R + W, R - W * 0.5, r);
                    if (_P2.w > 0.5)
                    {
                        // 裂地：两层交错的细裂缝发亮，裂缝之间只留一层很淡的暗红余热（低于阈值 → 透明，只剩外辉光）
                        // 裂纹固定在地面，亮度随冲击波前进，避免透视缩小时细线消失。
                        float4 stone = Detail(q * 0.93 + seed);
                        float seam = smoothstep(0.018, 0.42, stone.b);
                        float hot = exp(-r * r * 4.4);
                        float molten = 0.028 + 0.15 * stone.g + 0.055 * ripple + 0.22 * hot
                            + seam * (0.34 + 0.63 * radial + 0.89 * hot);
                        inner = molten * _P0.z * (1.0 - smoothstep(R - 0.06, R, r));
                    }
                    inner += exp(-r * r / max(0.0004, _P2.z * _P2.z)) * 0.85;
                    float halo = exp(-abs(dr) / (W * 3.1));
                    float h = max(rim * (0.72 + 0.44 * aN2) + lick * 0.18 + halo * 0.26, inner);
                    // 显现：从中心向外推开，前沿是一道亮的冲击线
                    float front = _P1.x;
                    float fN = (aN - 0.5) * 0.10;
                    h *= smoothstep(front + 0.02, front - 0.06, r + fN);
                    h += exp(-pow((r + fN - front) / 0.035, 2.0)) * _P1.w * step(r, R + W * 2.0);
                    // 燃尽：噪声由薄到厚吃掉，盘内先暗
                    float er = _P1.y;
                    h -= er * (0.75 + 0.6 * (1.0 - aN));
                    h *= 1.0 - smoothstep(0.80, 1.0, er);   // 亮环再亮，燃尽到 1 时也不能留下细线
                    h *= _P2.x;
                    half4 o = CelFire(h, 0.18, _P2.y, 1.0);
                    o.rgb += half3(2.30, 0.62, 0.095) * halo * smoothstep(0.01, 0.45, h) * _P2.y;
                    if (_P2.w > 0.5)
                    {
                        float ring = exp(-abs(r - R - W * 3.0) / (W * 0.56));
                        float glow = (0.69 * halo + 0.46 * ring + 0.23 * inner) * (1.0 - smoothstep(0.6, 1.0, er));
                        o.rgb += half3(2.25, 0.32, 0.022) * glow * smoothstep(r - 0.03, r + 0.04, front);
                    }
                    return o * _Alpha * vc.a;
                }

                // ---------------- Mode 1: 火带 ----------------
                if (mode > 0.5)
                {
                    // uv.x = 沿长度 0..1（0 = 尾，1 = 头），uv.y = 横截面 0..1（1 = 外侧 / 上沿，火舌从这一侧窜出）
                    // 顶点色：r = 宽度方向亮度，g = 前后（1 = 镜头这侧），a = 不透明度
                    // _P0 = (长宽比, 流速, 火舌长度, 条纹密度)
                    // _P1 = (头部位置 0..1, 燃尽 0..1, 尾部淡出长度, 前后过滤：0 全画 / 1 只画前半 / -1 只画后半)
                    // _P2 = (热度, 辉光, 带芯偏移, 头部增亮)
                    float L = max(1.0, _P0.x);
                    float U = IN.uv.x * L;
                    float v = IN.uv.y * 2.0 - 1.0;
                    float Uf = U - t * _P0.y;
                    if (_P3.x > 2.5)
                    {
                        float along = IN.uv.x;
                        float4 flow = Detail(float2(v * 0.32 + seed, along * 1.6 - t * 1.75));
                        float cut = smoothstep(0, 0.085, along) * (1.0 - smoothstep(0.88, 1.0, along));
                        cut *= smoothstep(0, 0.09, _P1.x * 1.1 - along + (flow.g - 0.5) * 0.05);
                        float x = v + (flow.g - 0.5) * 0.17;
                        if (_P3.x > 4.5)
                        {
                            float amp = smoothstep(_P1.y - 0.02, _P1.y + 0.15, along) * _Alpha * vc.a;
                            float glint = exp(-abs(x) * 8.0) * (0.78 + 0.64 * flow.r);
                            half3 light = half3(3.9, 1.6, 0.31) * glint + half3(0.93, 0.17, 0.008) * exp(-x*x*4.2);
                            float frontWeight = smoothstep(0.43, 0.57, vc.g);
                            float section = _P1.w > 0 ? frontWeight : 1.0 - frontWeight;
                            if (_P3.x > 5.5)
                            {
                                // 同一股弧焰的亮脊与火舌。身前有实色遮挡，尾部先裂开，再化成余光。
                                float strandsH = strands(float2(v * 0.42 + seed, along * 1.8 - t * 1.7), t);
                                float tongue = x - 0.33 * (flow.r - 0.5);
                                float heat = 0.92 - abs(tongue) * 1.33 + 0.78 * strandsH + 0.43 * (flow.g - 0.5);
                                heat -= _P1.y * (1.21 - 0.43 * along);
                                half4 curl = CelFire(heat, 0.19, 0.45, 0.94);
                                curl.rgb *= half3(1.22, 0.63, 0.25);
                                curl.rgb += light * (0.41 - 0.37 * _P1.y);
                                return curl * (amp * cut * section * (1.0 - smoothstep(0.71, 1.0, abs(v))));
                            }
                            return half4(light * amp * cut * section, 0);
                        }
                        float side = smoothstep(0.38, 0.62, vc.g);
                        float keep = abs(_P1.w) < 0.5 ? 1.0 : (_P1.w > 0 ? side : 1.0-side);
                        float silk = strands(float2(v * 0.34 + seed, Uf * 0.19), t);
                        float h = 1.0 - abs(x) * 1.30 + silk * 0.47 + (flow.g - 0.5) * 0.29;
                        h -= _P1.y * (1.5 + (1.0 - along) * 0.37);
                        h *= 1.0 - smoothstep(0.75, 1.0, abs(v));
                        float alpha = cut * keep * _Alpha * vc.a * (1.0 - smoothstep(0.7, 1.0, _P1.y));
                        half4 o = CelFire(h, 0.17, 0.67, 1.0);
                        float hot = smoothstep(0.60, 1.05, h);
                        if (_P3.x < 3.5)
                        {
                            o.rgb = lerp(half3(1.18, 0.027, 0.002)*o.a, o.rgb, smoothstep(0.44, 0.90, h));
                            o.rgb *= half3(1.25, 0.78, 0.35);
                            o.rgb += half3(0.51, 0.27, 0.087) * smoothstep(0.79, 1.09, h);
                        }
                        else
                        {
                            o.rgb *= lerp(half3(1.18, 0.29, 0.15), half3(1.08, 1.0, 0.91), hot);
                            o.rgb += half3(0.43, 0.11, 0.01) * hot;
                        }
                        return o * alpha;
                    }
                    if (_P3.x > 0.5)
                    {
                        // 龙卷以透光的红橙宽带托住明亮的主脊，细流只修饰宽度与色温。
                        float along = IN.uv.x;
                        float side = smoothstep(0.40, 0.60, vc.g);
                        float keep = _P1.w > 0 ? side : 1.0 - side;
                        float4 flow = Detail(float2(v * 0.22 + seed, along * 2.4 - t * 1.42));
                        float cut = smoothstep(0, 0.08, along) * (1.0 - smoothstep(0.81, 1.0, along));
                        cut *= smoothstep(0, 0.11, _P1.x * 1.11 - along + (flow.g - 0.5) * 0.045);
                        cut *= 1.0 - smoothstep(0.04, 0.88, _P1.y + (0.5 - flow.g) * 0.35);
                        float opacity = cut * keep * _Alpha * vc.a;
                        if (_P3.x > 1.5)
                        {
                            // 亮点由路径上的独立粒子绘制，带子只提供淡淡的拖光。
                            return half4(half3(0.62, 0.27, 0.046) * exp(-v*v*7.0) * opacity, 0);
                        }
                        float x = v + (flow.g - 0.5) * 0.21;
                        float broad = exp(-x * x * 4.5) * (0.7 + 0.5 * flow.g);
                        float core = exp(-x * x * 48.0) * (0.51 + 0.86 * flow.r);
                        float filament = exp(-abs(x + 0.37) * 24.0) * flow.g
                            + exp(-abs(x - 0.23) * 30.0) * 0.65 * flow.r;
                        float h = _P2.x;
                        half3 c = half3(1.56, 0.051, 0.015) * broad
                            + half3(1.58, 0.82, 0.31) * (core + filament) * h * h;
                        return half4(c * opacity, broad * 0.53 * opacity);
                    }
                    float tg = fbm(float2(Uf * 0.85 + seed * 3.0, seed));
                    float tg2 = vnoise(float2(Uf * 2.3 + 7.0, seed * 2.0 + t * 0.7));
                    float c0 = _P2.z;
                    float up = v - c0 + 0.16 * (tg2 - 0.5);
                    float silk = strands(float2(v * 0.49 + seed, Uf * 0.24), t);
                    float halfW = 0.44 + _P0.z * (0.46 * tg + 0.20 * tg2);
                    float prof = 1.0 - abs(up) / halfW;
                    float streak = vnoise(float2(Uf * _P0.w, v * 2.6 + seed * 5.0));
                    float streak2 = vnoise(float2(Uf * _P0.w * 2.1 + 4.0, v * 5.0 + seed));
                    float h = prof * 0.93 + silk * 0.79 + ((streak - 0.5) * 0.30 + (streak2 - 0.5) * 0.16) * saturate(prof * 2.0 + 0.2);
                    // 头部推进：前沿带一点亮的火头
                    float head = _P1.x * (L + 0.6);
                    float hd = head - U + (tg - 0.5) * 0.5;
                    h *= smoothstep(-0.05, 0.35, hd) * (1.0 - smoothstep(0.83, 1.0, abs(v)));
                    h += _P2.w * exp(-hd * hd * 3.0) * saturate(prof + 0.3);
                    // 尾部淡出 + 末端收尖
                    h *= smoothstep(0.0, max(0.01, _P1.z), U) * smoothstep(1.0, 0.86, IN.uv.x + (tg - 0.5) * 0.08);
                    // 燃尽：从尾往头被噪声撕开
                    float er = _P1.y;
                    h -= er * (0.8 + 0.7 * (1.0 - tg)) * (1.15 - 0.4 * IN.uv.x);
                    h *= 1.0 - smoothstep(0.80, 1.0, er);
                    h *= _P2.x * vc.r;
                    // 前后过滤（同一条带子分两次画：后半在柱芯后面，前半盖住目标）
                    float side = vc.g;
                    float keep = _P1.w > 0.5 ? smoothstep(0.42, 0.58, side) : (_P1.w < -0.5 ? 1.0 - smoothstep(0.42, 0.58, side) : 1.0);
                    half4 o = CelFire(h, 0.17, _P2.y, 1.0);
                    o.rgb *= lerp(half3(1.05, 0.36, 0.24), half3(1, 1, 1), smoothstep(0.38, 1.07, h));
                    o.rgb += half3(0.82, 0.085, 0.006) * smoothstep(0.03, 0.6, h) * _P2.y;
                    return o * (_Alpha * vc.a * keep);
                }

                // ---------------- Mode 0: 火柱 ----------------
                {
                    // uv.x = 横截面 0..1，uv.y = 0（地面）..1（顶）
                    // _P0 = (高宽比, 上窜流速, 竖纹密度, 边缘扭动)
                    // _P1 = (升起进度 0..1, 燃尽 0..1, 底部外扩, 顶部淡出起点)
                    // _P2 = (热度, 辉光, 芯宽, 0)
                    float A = max(1.0, _P0.x);
                    float x = IN.uv.x * 2.0 - 1.0;
                    float y = IN.uv.y;
                    float Y = y * A;
                    float tf = t * _P0.y;
                    float wob = (fbm(float2(Y * 0.55 - tf * 0.35, seed * 3.0)) - 0.5) * _P0.w;
                    float flare = 1.0 + _P1.z * exp(-Y * 2.2);
                    float xs = (x + wob * (0.5 + 0.5 * y)) / flare;
                    // 边缘火舌：竖向拉长的噪声往上流，把柱子两侧撕成一条条窜上去的火舌
                    float e = fbm(float2(xs * 2.4 + seed, Y * 0.85 - tf));
                    float e2 = vnoise(float2(xs * 6.0 + seed * 2.0, Y * 1.7 - tf * 1.5));
                    // 三层：白金芯 → 金色火纹 → 橙红火舌外鞘；外鞘被竖向拉长的噪声撕成一条条往上窜的火舌
                    float ax = abs(xs) * (0.78 + 0.62 * (1.0 - e) * (0.55 + 0.45 * e2));
                    float base = 1.18 - 1.23 * pow(ax, 1.25);
                    float s1 = fbm(float2(xs * _P0.z, Y * 0.42 - tf * 1.25 + seed));
                    float s2 = vnoise(float2(xs * _P0.z * 2.3 + 3.0, Y * 0.75 - tf * 1.9));
                    float core = exp(-xs * xs / max(0.001, _P2.z * _P2.z));
                    float threads = strands(float2(xs * 0.52 + seed, Y * 0.31 - tf * 0.42), tf);
                    float h = base + core * 0.13 + threads * 0.63 + (s1 - 0.5) * 0.66 + (s2 - 0.5) * 0.26 + (e2 - 0.5) * 0.18 * saturate(ax * 1.5);
                    // 升起：火头参差不齐地往上冲
                    float front = _P1.x * (A + 0.8);
                    h *= smoothstep(front + 0.05, front - 0.55, Y + (e - 0.5) * 0.9);
                    // 顶部淡出
                    h *= (1.0 - smoothstep(_P1.w, 1.0, y) * 0.53) * (1.0 - smoothstep(0.81, 1.0, y));
                    // 燃尽：自底向顶断流，剩下的火舌被撕碎
                    float er = _P1.y;
                    h -= er * (0.65 + 0.75 * (1.0 - e)) + saturate(er * 1.8 - y * 1.2) * 0.9;
                    h *= 1.0 - smoothstep(0.80, 1.0, er);
                    h *= _P2.x * (1.0 - smoothstep(0.84, 1.0, abs(x)));
                    half4 o = CelFire(h, 0.18, _P2.y, 1.0);
                    o.rgb += half3(0.88, 0.18, 0.062) * smoothstep(0.20, 1.1, h);
                    if (_P3.x > 0.5) o.rgb *= half3(1.06, 0.87, 0.29);
                    return o * _Alpha * vc.a;
                }
            }
            ENDHLSL
        }
    }
    FallBack Off
}
