Shader "RainbowEngine/HD2DFloorLightingSeal"
{
    Properties
    {
        _Style ("Style (0=Celestial7Star, 1=AbyssSeal, 2=MagmaCracks, 3=ThunderCracks)", Float) = 0
        [HDR] _MainColor ("Primary HDR Color", Color) = (2.4, 1.85, 0.78, 1)
        [HDR] _AccentColor ("Secondary HDR Color", Color) = (0.45, 1.65, 2.6, 1)
        _Progress ("Reveal/Pulse Progress (0..1)", Range(0, 1)) = 0.5
        _RotSpeed ("Rotation Speed", Float) = 0.45
        _Intensity ("Master Intensity", Range(0, 2.5)) = 1.0
        _PrismMode ("7-Color Orbital Glow (0..1)", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+4"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HD2DFloorLightingSeal"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                float _Style;
                half4 _MainColor;
                half4 _AccentColor;
                float _Progress;
                float _RotSpeed;
                float _Intensity;
                float _PrismMode;
            CBUFFER_END

            float2 rot2(float2 p, float a)
            {
                float c = cos(a), s = sin(a);
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float2 hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(hash21(i), hash21(i + float2(1.0, 0.0)), u.x),
                    lerp(hash21(i + float2(0.0, 1.0)), hash21(i + float2(1.0, 1.0)), u.x),
                    u.y);
            }

            // Voronoi crack distance (returns distance to closest cell border -> razor-sharp magma/lightning fractures!)
            float voronoiEdge(float2 x)
            {
                float2 n = floor(x);
                float2 f = frac(x);
                float md1 = 8.0, md2 = 8.0;
                for (int j = -1; j <= 1; j++)
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float2 g = float2((float)i, (float)j);
                        float2 o = hash22(n + g);
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < md1) { md2 = md1; md1 = d; }
                        else if (d < md2) { md2 = d; }
                    }
                }
                return sqrt(md2) - sqrt(md1);
            }

            float sdPolygonEdge(float2 p, float radius, float n)
            {
                float an = 6.2831853 / n;
                float a = atan2(p.y, p.x);
                float bn = fmod(a + 6.2831853, an) - an * 0.5;
                return abs(length(p) * cos(bn) - radius * cos(an * 0.5));
            }

            half3 HueRGB(float h)
            {
                float3 k = abs(frac(h + float3(1.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0);
                return (half3)saturate(k - 1.0);
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                if (r > 0.995) discard;

                float t = _Time.y;
                float outerMask = smoothstep(0.99, 0.72, r);
                float breathe = 0.84 + 0.16 * sin(t * 4.5 + r * 6.0);

                if (_Style < 0.5)
                {
                    // STYLE 0: Antique-Gold 7-Gem Celestial Astrolabe Seal (razor-fine watchmaker filigree, zero flat fill!)
                    float2 pr1 = rot2(p, t * _RotSpeed);
                    float2 pr2 = rot2(p, -t * _RotSpeed * 1.45);
                    float ang1 = atan2(pr1.y, pr1.x) + 3.14159265;
                    float ang2 = atan2(pr2.y, pr2.x) + 3.14159265;

                    // Ultra-thin concentric filigree circles
                    float ringOuter  = exp(-pow((r - 0.88) / 0.0085, 2.0));
                    float ringOuter2 = exp(-pow((r - 0.83) / 0.0055, 2.0)) * 0.75;
                    float ringMid    = exp(-pow((r - 0.66) / 0.0075, 2.0)) * 0.90;
                    float ringInner  = exp(-pow((r - 0.34) / 0.0070, 2.0)) * 0.85;

                    // Delicate 7-point heptagram + counter-rotated inner 7-gon
                    float starA = exp(-pow(sdPolygonEdge(pr1, 0.82, 7.0) / 0.009, 2.0));
                    float starB = exp(-pow(sdPolygonEdge(rot2(pr1, 0.4488), 0.65, 7.0) / 0.008, 2.0));
                    float innerStar = exp(-pow(sdPolygonEdge(pr2, 0.34, 7.0) / 0.008, 2.0));

                    // Watchmaker zodiac ticks between outer rings
                    float ticks = smoothstep(0.76, 0.96, cos(ang2 * 42.0))
                                * smoothstep(0.67, 0.70, r) * smoothstep(0.82, 0.79, r) * 0.72;

                    // 7 luminous gem anchor pips on the orbit ring
                    float sector = 6.2831853 / 7.0;
                    float pipAng = fmod(ang1 + sector * 0.5, sector) - sector * 0.5;
                    float2 pipVec = float2(r - 0.66, pipAng * 0.66);
                    float gemPips = exp(-dot(pipVec, pipVec) / 0.0014) * 1.35;

                    // Soft radial light veil (pure Gaussian falloff so flagstones shine through!)
                    float softFloorLight = exp(-r * r * 4.2) * 0.24;

                    float lineWork = saturate(ringOuter + ringOuter2 + ringMid + ringInner + starA * 0.88 + starB * 0.72 + innerStar * 0.78 + ticks + gemPips);
                    float total = (lineWork + softFloorLight) * outerMask * breathe;
                    if (total <= 0.004) discard;

                    half3 col = lerp(_MainColor.rgb, _AccentColor.rgb, (half)(gemPips * 0.65));
                    if (_PrismMode > 0.01)
                    {
                        half3 rainbow = HueRGB(frac(ang1 / 6.2831853 - t * 0.18)) * 1.75h;
                        col = lerp(col, rainbow, (half)(_PrismMode * (0.28 + 0.58 * gemPips + 0.35 * softFloorLight)));
                    }
                    return half4(col * (half)_Intensity, saturate((half)(total * _Intensity)));
                }
                else if (_Style < 1.5)
                {
                    // STYLE 1: Abyssal Eclipse Pentagram Seal (razor-sharp crimson/violet forbidden ritual lines)
                    float2 pr1 = rot2(p, -t * _RotSpeed);
                    float2 pr2 = rot2(p, t * _RotSpeed * 1.6);
                    float ang1 = atan2(pr1.y, pr1.x) + 3.14159265;

                    float distort = (vnoise(pr1 * 7.0 + t * 1.4) - 0.5) * 0.024;
                    float rr = r + distort;
                    float ringA = exp(-pow((rr - 0.86) / 0.009, 2.0));
                    float ringB = exp(-pow((rr - 0.68) / 0.0065, 2.0)) * 0.85;
                    float ringC = exp(-pow((rr - 0.36) / 0.008, 2.0)) * 0.80;

                    float poly5 = exp(-pow(sdPolygonEdge(pr1, 0.84, 5.0) / 0.010, 2.0));
                    float poly5b = exp(-pow(sdPolygonEdge(rot2(pr2, 0.628), 0.66, 5.0) / 0.009, 2.0));
                    float thorns = smoothstep(0.68, 0.96, cos(ang1 * 20.0)) * smoothstep(0.69, 0.72, rr) * smoothstep(0.85, 0.82, rr);

                    // Inward vacuum spiral filaments
                    float spiral = smoothstep(0.65, 0.98, sin(ang1 * 5.0 + r * 14.0 - t * 6.5)) * smoothstep(0.86, 0.16, r) * 0.38;

                    float mask = saturate(ringA + ringB + ringC + poly5 * 0.92 + poly5b * 0.76 + thorns * 0.80 + spiral) * outerMask * breathe;
                    if (mask <= 0.004) discard;
                    half3 col = lerp(_MainColor.rgb, _AccentColor.rgb, (half)saturate(poly5 + thorns * 0.8 + spiral));
                    return half4(col * (half)_Intensity, saturate((half)(mask * _Intensity)));
                }
                else if (_Style < 2.5)
                {
                    // STYLE 2: Jagged Molten Magma Floor Cracks (organic Voronoi fracture web, ZERO round border!)
                    float2 warp = float2(vnoise(p * 4.5 + 1.2), vnoise(p * 4.5 + 8.7)) - 0.5;
                    float2 q = p + warp * 0.18;
                    float ang = atan2(q.y, q.x);
                    float jaggedBound = 0.84 + 0.16 * sin(ang * 5.0 + 1.2) * cos(ang * 3.0);
                    float radialFade = smoothstep(jaggedBound, 0.08, r);

                    float crackDist = voronoiEdge(q * 4.8);
                    float crackMask = smoothstep(0.11, 0.012, crackDist) * radialFade;
                    float fineCrack = smoothstep(0.065, 0.008, voronoiEdge(q * 9.6 + 2.4)) * smoothstep(0.68, 0.12, r) * 0.65;
                    float heatPulse = 0.72 + 0.28 * sin(t * 7.5 - r * 9.0 + warp.x * 4.0);
                    float softEmberGlow = exp(-r * r * 5.2) * 0.28;

                    float mask = saturate((crackMask * 1.25 + fineCrack) * heatPulse + softEmberGlow * radialFade);
                    if (mask <= 0.004) discard;
                    half3 col = lerp(_MainColor.rgb, _AccentColor.rgb, (half)saturate(crackMask * 1.15 * heatPulse));
                    return half4(col * (half)_Intensity, saturate((half)(mask * _Intensity)));
                }
                else
                {
                    // STYLE 3: Branching High-Voltage Lightning Scorch Web on Ground
                    float ang = atan2(p.y, p.x);
                    float jitter = (vnoise(float2(r * 14.0 - t * 18.0, ang * 4.0)) - 0.5) * 0.45;
                    float rays = pow(abs(sin(ang * 6.0 + jitter * 4.2)), 16.0);
                    float rays2 = pow(abs(cos(ang * 9.0 - jitter * 5.5 + 1.1)), 22.0) * 0.78;
                    float flicker = 0.55 + 0.45 * vnoise(float2(t * 28.0, r * 6.0));
                    float web = (rays + rays2) * smoothstep(0.92, 0.06, r) * smoothstep(0.02, 0.12, r);
                    float centerImpact = exp(-r * r * 14.0) * 0.95;

                    float mask = saturate((web * 1.35 + centerImpact) * flicker) * outerMask;
                    if (mask <= 0.004) discard;
                    half3 col = lerp(_MainColor.rgb, _AccentColor.rgb, (half)saturate(centerImpact + web * 0.75));
                    return half4(col * (half)_Intensity, saturate((half)(mask * _Intensity)));
                }
            }
            ENDHLSL
        }
    }
}
