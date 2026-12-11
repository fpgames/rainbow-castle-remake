Shader "RainbowEngine/HD2DCrispArtVfx"
{
    Properties
    {
        [MainTexture] _BaseMap ("Crisp Hand-Crafted Art Map", 2D) = "white" {}
        [HDR] [MainColor] _BaseColor ("HDR Tint & Alpha", Color) = (1.15, 1.15, 1.15, 1)
        [HDR] _EdgeColor ("Dynamic Dissolve/Burn Edge HDR", Color) = (2.8, 1.4, 0.6, 1)
        _RevealMode ("Reveal Mode (0=NoiseDissolve, 1=RadialBurst, 2=AxialTear)", Float) = 0
        _Reveal ("Reveal Amount (0=Hidden, 1=Full)", Range(0, 1.25)) = 1.0
        _Dissolve ("Exit Dissolve (0=Full, 1=Gone)", Range(0, 1.25)) = 0.0
        _EdgeWidth ("Glowing Burn Edge Width", Range(0.01, 0.25)) = 0.08
        _ShimmerAmp ("Live Energy Flow Shimmer", Range(0, 0.6)) = 0.18
        _ShimmerSpeed ("Energy Flow Speed", Float) = 3.2
        _Sharpen ("Crisp Detail Sharpen Boost", Range(0, 1.5)) = 0.65
        _ChromaBoost ("Color Saturation Preserve", Range(0.8, 1.6)) = 1.15
        _TopFeather ("Top Tile Feather (0=Off)", Range(0, 1)) = 0.0
        _ParchmentBurn ("Burning Parchment Dissolve (0=Std, 1=EpicBurn)", Range(0, 1)) = 0.0
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 10
        _ZTest ("ZTest", Float) = 8
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+32"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HD2DCrispArtVfx"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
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

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseMap_TexelSize;
                half4 _BaseColor;
                half4 _EdgeColor;
                float _RevealMode;
                float _Reveal;
                float _Dissolve;
                float _EdgeWidth;
                float _ShimmerAmp;
                float _ShimmerSpeed;
                float _Sharpen;
                float _ChromaBoost;
                float _TopFeather;
                float _ParchmentBurn;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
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

            float fbm(float2 p)
            {
                float v = 0.0;
                v += 0.56 * vnoise(p); p = p * 2.1 + float2(9.1, 4.3);
                v += 0.29 * vnoise(p); p = p * 2.1 + float2(-6.2, 13.7);
                v += 0.15 * vnoise(p);
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
                if (c.a <= 0.005h) discard;

                float2 tileMin = min(_BaseMap_ST.zw, _BaseMap_ST.zw + _BaseMap_ST.xy) + _BaseMap_TexelSize.xy * 0.5;
                float2 tileMax = max(_BaseMap_ST.zw, _BaseMap_ST.zw + _BaseMap_ST.xy) - _BaseMap_TexelSize.xy * 0.5;

                // Alpha-weighted 4-tap unsharp mask clamped strictly inside active flipbook/art tile
                // (keeps hand-painted brushwork, storm clouds, lava cracks & crystal facets razor-crisp with ZERO dark-edge halo or cross-tile bleed!)
                if (_Sharpen > 0.01)
                {
                    float2 ts = _BaseMap_TexelSize.xy * 1.15;
                    half4 s1 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, clamp(uv + float2(ts.x, 0), tileMin, tileMax));
                    half4 s2 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, clamp(uv - float2(ts.x, 0), tileMin, tileMax));
                    half4 s3 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, clamp(uv + float2(0, ts.y), tileMin, tileMax));
                    half4 s4 = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, clamp(uv - float2(0, ts.y), tileMin, tileMax));
                    half wSum = s1.a + s2.a + s3.a + s4.a + 0.001h;
                    half3 blur = (s1.rgb * s1.a + s2.rgb * s2.a + s3.rgb * s3.a + s4.rgb * s4.a + c.rgb * 0.001h) / wSum;
                    c.rgb = max(0.0h, c.rgb + (c.rgb - blur) * (half)_Sharpen);
                }

                // Preserve vivid jewel/crimson chroma (never muddy or grey-washed!)
                half luma = dot(c.rgb, half3(0.299h, 0.587h, 0.114h));
                c.rgb = max(0.0h, lerp(half3(luma, luma, luma), c.rgb, (half)_ChromaBoost));

                float2 p = uv * 2.0 - 1.0;
                float r = length(p);
                float t = _Time.y * _ShimmerSpeed;
                float n = fbm(uv * 9.5 + float2(t * 0.35, -t * 0.55));
                float nFast = vnoise(uv * 22.0 - float2(t * 1.1, t * 0.8));

                // Live subtle energy shimmer traveling through crystals/arcs so artwork feels alive, NOT frozen!
                float wave = 0.0;
                if (_RevealMode > 0.5 && _RevealMode < 1.5)
                    wave = sin(r * 16.0 - t * 2.6 + n * 3.0) * 0.5 + 0.5;
                else
                    wave = sin((p.x + p.y) * 10.0 - t * 2.8 + n * 3.5) * 0.5 + 0.5;
                half shimmer = (half)(1.0 + (wave - 0.35) * _ShimmerAmp + (nFast - 0.5) * _ShimmerAmp * 0.45);

                // Dynamic sculpted reveal + organic burn-away dissolve (cleanly bypassed for full-frame flipbook art)
                float liveMask = 1.0;
                float burnEdge = 0.0;
                half3 parchmentEmberRgb = half3(0.0h, 0.0h, 0.0h);
                half charDarken = 1.0h;
                if (_Reveal < 1.20 || _Dissolve > 0.001)
                {
                    float metric = n;
                    if (_RevealMode > 0.5 && _RevealMode < 1.5)
                    {
                        // Radial crystal-star burst growth from center outward
                        metric = saturate(r * 0.78 + n * 0.28);
                    }
                    else if (_RevealMode >= 1.5)
                    {
                        // Axial slash-rift tear expanding outward from center along diagonal
                        float diag = abs(p.x - p.y) * 0.38 + abs(p.x + p.y) * 0.52;
                        metric = saturate(diag + n * 0.22);
                    }

                    float ew = max(0.015, _EdgeWidth);
                    float revealMask = 1.0 - smoothstep(_Reveal - ew, _Reveal + 0.005, metric);

                    if (_ParchmentBurn > 0.5 && _Dissolve > 0.001)
                    {
                        // EPIC BURNING-PARCHMENT CELESTIAL DISSOLVE (3-zone charred/molten/white-coal ragged flame front!)
                        float nCurl = fbm(uv * 6.8 + float2(0.0, -t * 0.06));
                        float nFiber = vnoise(uv * 26.0 + float2(t * 0.12, -t * 0.18));
                        float nSpark = vnoise(uv * 54.0 - float2(t * 1.4, t * 2.1));
                        float burnField = saturate(nCurl * 0.62 + nFiber * 0.16 + (1.0 - saturate(r) * 0.42) * 0.22);
                        float d = burnField - _Dissolve;
                        if (d <= 0.0) discard;

                        float dissolveMask = smoothstep(0.0, ew * 0.14, d);
                        liveMask = saturate(revealMask * dissolveMask);
                        if (liveMask <= 0.005) discard;

                        // Zone 1: Scorched charred dark-bronze inner band just ahead of the flame front
                        float charBand = 1.0 - smoothstep(ew * 0.65, ew * 1.95, d);
                        charDarken = (half)lerp(1.0, 0.30, charBand * 0.78);

                        // Zone 2: Blazing flickering scarlet-amber-gold molten parchment fire rim
                        float fireBand = (1.0 - smoothstep(ew * 0.10, ew * 1.05, d)) * smoothstep(0.0, ew * 0.08, d);
                        float flicker = 0.78 + 0.42 * nSpark;
                        half3 deepFire = half3(4.2h, 0.85h, 0.14h);
                        half3 brightGold = half3(5.4h, 3.05h, 0.58h);
                        half3 moltenCol = lerp(deepFire, brightGold, (half)saturate(1.0 - d / max(0.001, ew * 0.95)));

                        // Zone 3: Razor-thin incandescent white-gold hot-coal lip right on the torn ash edge
                        float coalLip = 1.0 - smoothstep(0.0, ew * 0.26, d);
                        half3 coalCol = half3(6.2h, 4.9h, 2.35h);

                        parchmentEmberRgb = (moltenCol * (half)(fireBand * 0.95) + coalCol * (half)(coalLip * 0.90)) * (half)flicker;

                        float revEdge = smoothstep(_Reveal - ew * 1.6, _Reveal - ew * 0.35, metric) * revealMask * step(_Reveal, 1.12);
                        burnEdge = saturate(revEdge);
                    }
                    else
                    {
                        float dissolveMask = smoothstep(_Dissolve, _Dissolve + ew, n * 0.72 + (1.0 - r * 0.42) * 0.28);
                        liveMask = saturate(revealMask * dissolveMask);
                        if (liveMask <= 0.005) discard;

                        // Razor-crisp glowing edge ember along the growing/dissolving front
                        float revEdge = smoothstep(_Reveal - ew * 1.6, _Reveal - ew * 0.35, metric) * revealMask * step(_Reveal, 1.12);
                        float disEdge = (1.0 - smoothstep(_Dissolve + ew * 0.15, _Dissolve + ew * 1.75, n * 0.72 + (1.0 - r * 0.42) * 0.28)) * dissolveMask * step(0.02, _Dissolve);
                        burnEdge = saturate(revEdge + disEdge);
                    }
                }

                half3 rgb = c.rgb * _BaseColor.rgb * shimmer * charDarken + _EdgeColor.rgb * (half)(burnEdge * 0.95) + parchmentEmberRgb;
                half alpha = saturate(c.a * _BaseColor.a * (half)liveMask);
                if (_TopFeather > 0.01)
                {
                    float tileV = saturate((uv.y - tileMin.y) / max(0.0001, tileMax.y - tileMin.y));
                    alpha *= (half)(1.0 - smoothstep(_TopFeather, min(0.99, _TopFeather + 0.16), tileV));
                    if (alpha <= 0.005h) discard;
                }
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
