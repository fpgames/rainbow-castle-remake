Shader "RainbowEngine/HD2DVfxDistortion"
{
    Properties
    {
        _Mode ("Mode (0=RingShockwave, 1=SpatialRift, 2=SlashWake)", Float) = 0
        _DistortStrength ("Distortion Strength", Float) = 0.045
        _ChromaticSplit ("RGB Chromatic Split", Float) = 0.012
        _Progress ("Animation Progress (0..1)", Range(0, 1)) = 0.35
        _OpenAmount ("Rift Open Width (0..1)", Range(0, 1)) = 1.0
        _PinchFlash ("Collapse Snap Flash (0..1)", Range(0, 1)) = 0.0
        _RingThickness ("Shockwave Ring Width", Range(0.02, 0.35)) = 0.14
        [HDR] _EdgeColor ("Primary Edge HDR Color", Color) = (2.8, 0.22, 0.68, 1)
        [HDR] _CoreColor ("Hot Edge / Arc HDR Color", Color) = (4.2, 0.95, 1.35, 1)
        _VoidColor ("Rift Abyss Core Color", Color) = (0.012, 0.004, 0.024, 1)
        _Intensity ("Master Opacity / Strength", Range(0, 2)) = 1.0
        _PixelGrid ("HD-2D Subtle Pixel Grain (0=Off)", Float) = 96.0
        _ZTest ("ZTest", Float) = 8
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+40"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HD2DVfxDistortion"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float4 screenAxes : TEXCOORD2; // xy = local +X in screen UV, zw = local +Y in screen UV
            };

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float _DistortStrength;
                float _ChromaticSplit;
                float _Progress;
                float _OpenAmount;
                float _PinchFlash;
                float _RingThickness;
                half4 _EdgeColor;
                half4 _CoreColor;
                half4 _VoidColor;
                float _Intensity;
                float _PixelGrid;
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

            float fbm3(float2 p)
            {
                float v = 0.0;
                float a = 0.55;
                v += a * vnoise(p); p = p * 2.13 + float2(11.3, 7.1); a *= 0.5;
                v += a * vnoise(p); p = p * 2.07 + float2(-6.7, 15.9); a *= 0.5;
                v += a * vnoise(p);
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = posInputs.positionCS;
                o.uv = input.uv;
                o.screenPos = ComputeScreenPos(o.positionCS);
                float4 p0 = ComputeScreenPos(TransformObjectToHClip(float3(0.0, 0.0, 0.0)));
                float4 px = ComputeScreenPos(TransformObjectToHClip(float3(0.5, 0.0, 0.0)));
                float4 py = ComputeScreenPos(TransformObjectToHClip(float3(0.0, 0.5, 0.0)));
                float2 uv0 = p0.xy / max(p0.w, 1e-5);
                float2 ax = normalize((px.xy / max(px.w, 1e-5)) - uv0 + float2(1e-5, 0.0));
                float2 ay = normalize((py.xy / max(py.w, 1e-5)) - uv0 + float2(0.0, 1e-5));
                o.screenAxes = float4(ax.x, ax.y, ay.x, ay.y);
                return o;
            }

            half3 SampleRefractedChromatic(float2 baseScreenUV, float2 offset, float chromSplit)
            {
                float2 uvR = clamp(baseScreenUV + offset * (1.0 + chromSplit), float2(0.002, 0.002), float2(0.998, 0.998));
                float2 uvG = clamp(baseScreenUV + offset, float2(0.002, 0.002), float2(0.998, 0.998));
                float2 uvB = clamp(baseScreenUV + offset * (1.0 - chromSplit), float2(0.002, 0.002), float2(0.998, 0.998));
                half r = SampleSceneColor(uvR).r;
                half g = SampleSceneColor(uvG).g;
                half b = SampleSceneColor(uvB).b;
                return half3(r, g, b);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screenUV = i.screenPos.xy / max(i.screenPos.w, 1e-5);
                float2 p = i.uv * 2.0 - 1.0;
                float t = _Time.y;

                // Subtle HD-2D grain option for edges
                float2 gp = _PixelGrid > 4.0 ? lerp(p, floor(p * _PixelGrid) / _PixelGrid, 0.35) : p;

                if (_Mode < 0.5)
                {
                    // MODE 0: Subtle Cinema Refractive Air/Crystal Shockwave (transparent refraction first, ZERO glaring white bubble!)
                    float r = length(p);
                    if (r > 0.99) discard;

                    float targetR = lerp(0.08, 0.88, _Progress);
                    float width = max(0.035, _RingThickness);
                    float organicWarp = (fbm3(gp * 5.2 + float2(t * 1.6, -t * 1.1)) - 0.5) * 0.085;
                    float dist = (r + organicWarp) - targetR;
                    float ring = exp(-(dist * dist) / (width * width));
                    float ripple = 0.72 + 0.28 * sin(dist * 34.0 - t * 14.0 + organicWarp * 24.0);
                    float edgeFade = smoothstep(0.98, 0.66, r) * pow(1.0 - _Progress, 0.85);
                    float strength = ring * ripple * edgeFade * _Intensity;
                    if (strength <= 0.004) discard;

                    float2 dir = r > 0.001 ? (p / r) : float2(1.0, 0.0);
                    float2 offset = dir * (sin(dist / width * 2.4) * _DistortStrength * strength);
                    half3 refracted = SampleRefractedChromatic(screenUV, offset, _ChromaticSplit * 22.0);

                    // Ultra-delicate prismatic sheen (broken by organic fbm so it NEVER looks like a solid white hoop!)
                    float sheenBreak = smoothstep(0.28, 0.82, fbm3(gp * 7.5 - t * 2.2));
                    float crest = exp(-(dist * dist) / (width * width * 0.12)) * edgeFade * _Intensity * (0.35 + 0.65 * sheenBreak);
                    half3 tintCol = lerp(_EdgeColor.rgb, _CoreColor.rgb, (half)saturate(crest * 0.85));
                    half3 finalRgb = refracted + tintCol * (half)(crest * 0.105);
                    half alpha = saturate((half)(strength * 1.15));
                    return half4(finalRgb, alpha);
                }
                else if (_Mode < 1.5)
                {
                    // MODE 1: TRUE DIMENSIONAL SPATIAL RIFT (gravity-warps background into pitch-black tear + live lightning arcs)
                    float along = abs(p.x);
                    if (along > 0.98) discard;

                    // Organic jagged lightning-torn fracture spine along X axis
                    float spineNoise = (fbm3(float2(gp.x * 5.8, t * 2.4)) - 0.5) * 0.16
                                     + (vnoise(float2(gp.x * 19.0 + t * 5.2, 3.1)) - 0.5) * 0.048;
                    float endTaper = pow(saturate(1.0 - along), 0.72);
                    float yOff = p.y - spineNoise * endTaper;
                    float distY = abs(yOff);

                    // Dynamic fracture half-width modulated by _OpenAmount and organic ragged tear noise
                    float tearNoise = 0.62 + 0.68 * fbm3(float2(gp.x * 8.5 - t * 1.9, sign(yOff) * 2.1 + t * 0.9));
                    float halfW = (0.012 + 0.135 * _OpenAmount) * endTaper * tearNoise;

                    // Gravity pull zone surrounding the fissure (warps background pillars & braziers inward!)
                    float warpBand = halfW + 0.34 * endTaper * (0.35 + 0.65 * _OpenAmount);
                    float warpMask = smoothstep(warpBand, halfW * 0.65, distY) * smoothstep(0.98, 0.76, along);
                    if (warpMask <= 0.004 && _PinchFlash <= 0.005) discard;

                    // Pull screen pixels INWARD perpendicular to the rotated tear seam + slight rotational vortex shear
                    float2 axX = i.screenAxes.xy;
                    float2 axY = i.screenAxes.zw;
                    float2 pullDirSS = axY * (yOff >= 0.0 ? -1.0 : 1.0);
                    float pullStrength = warpMask * warpMask * _DistortStrength * (0.45 + 0.85 * _OpenAmount) * _Intensity;
                    float2 shearSS = axX * (-p.x * 0.22 * pullStrength);
                    float2 offset = (pullDirSS * pullStrength + shearSS);
                    half3 warpedBg = SampleRefractedChromatic(screenUV, offset, _ChromaticSplit * 26.0);

                    // Darken space immediately entering the event horizon
                    float horizonShade = smoothstep(warpBand * 0.72, halfW * 0.95, distY) * endTaper;
                    warpedBg *= lerp(1.0h, 0.28h, (half)(horizonShade * _OpenAmount));

                    // Deep abyssal pitch-black void tear with dark event-horizon rim
                    float voidMask = smoothstep(halfW * 1.24, halfW * 0.56, distY) * smoothstep(0.95, 0.70, along) * saturate(_OpenAmount * 1.55);

                    // Live crackling HDR crimson-violet rift boundary arcs (high-contrast dark crimson, zero pastel pink wash!)
                    float arcNoise1 = fbm3(float2(gp.x * 16.0 - t * 9.5, distY * 18.0 + t * 4.2));
                    float arcNoise2 = vnoise(float2(gp.x * 34.0 + t * 14.0, distY * 26.0));
                    float edgeDist = abs(distY - halfW);
                    float tightEdge = exp(-(edgeDist * edgeDist) / max(0.00014, (0.017 + 0.018 * _OpenAmount) * (0.017 + 0.018 * _OpenAmount)));
                    float crackleBranches = exp(-pow((distY - halfW - arcNoise1 * 0.16) / 0.013, 2.0)) * smoothstep(0.50, 0.86, arcNoise2) * endTaper;

                    // Collapse snap-shut razor flash line along spine
                    float snapLine = exp(-pow(yOff / 0.016, 2.0)) * endTaper * _PinchFlash * 1.95;
                    float snapHalo = exp(-pow(yOff / 0.080, 2.0)) * endTaper * _PinchFlash * 0.75;

                    half3 edgeCol = lerp(_EdgeColor.rgb, _CoreColor.rgb, (half)saturate(arcNoise2 * 0.82 + tightEdge * 0.42));
                    half3 col = lerp(warpedBg, _VoidColor.rgb, (half)voidMask);
                    col += edgeCol * (half)((tightEdge * (0.58 + 0.52 * arcNoise1) + crackleBranches * 1.25) * endTaper * _Intensity);
                    col += _CoreColor.rgb * (half)(snapLine + snapHalo * 0.45) + _EdgeColor.rgb * (half)(snapHalo * 0.55);

                    half alpha = saturate((half)(max(warpMask * 0.95, max(voidMask, (tightEdge + crackleBranches + snapLine + snapHalo) * endTaper)) * _Intensity));
                    return half4(col, alpha);
                }
                else
                {
                    // MODE 2: Fast Slash / Piercing Arrow Air-Wake Refraction Streak
                    float radial = length(float2(p.x * 0.72, p.y * 1.85));
                    float wake = exp(-radial * radial * 3.8) * (1.0 - _Progress);
                    if (wake <= 0.005) discard;
                    float wave = sin(p.x * 16.0 - t * 24.0) * wake;
                    float2 offset = float2(p.x, p.y * 0.6) * (_DistortStrength * wave * _Intensity);
                    half3 bg = SampleRefractedChromatic(screenUV, offset, _ChromaticSplit * 14.0);
                    half3 glint = _CoreColor.rgb * (half)(exp(-p.y * p.y * 28.0) * exp(-p.x * p.x * 2.4) * wake * 0.55);
                    return half4(bg + glint, saturate((half)(wake * 1.2 * _Intensity)));
                }
            }
            ENDHLSL
        }
    }
}
