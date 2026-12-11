Shader "RainbowEngine/HD2DCinematicSlash"
{
    Properties
    {
        [HDR] _CoreColor ("Razor Edge HDR Color", Color) = (4.8, 4.9, 5.2, 1)
        [HDR] _TrailColor ("Blade Energy HDR Color", Color) = (0.35, 1.95, 3.6, 1)
        [HDR] _OuterColor ("Outer Aura Color", Color) = (0.10, 0.36, 1.25, 1)
        _DarkColor ("Abyssal Inner Blade Color", Color) = (0.02, 0.005, 0.04, 1)
        _DarkCoreStrength ("Dark Void Core Mode (0=Light, 1=ReaperDark)", Range(0, 1)) = 0.0
        _Progress ("Sweep Progress (0..1.4)", Range(0, 1.5)) = 0.55
        _ArcLength ("Arc Trail Span", Range(0.15, 1.0)) = 0.62
        _Intensity ("Intensity", Range(0, 2.5)) = 1.0
        _PixelGrid ("HD-2D Pixel Grain Grid", Float) = 64.0
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 1
        _ZTest ("ZTest", Float) = 8
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+34"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HD2DCinematicSlash"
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

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _TrailColor;
                half4 _OuterColor;
                half4 _DarkColor;
                float _DarkCoreStrength;
                float _Progress;
                float _ArcLength;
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

            float fbm(float2 p)
            {
                float v = 0.0;
                v += 0.58 * vnoise(p); p = p * 2.1 + float2(9.2, 4.7);
                v += 0.28 * vnoise(p); p = p * 2.1 + float2(-5.3, 12.1);
                v += 0.14 * vnoise(p);
                return v;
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
                // uv.x: 0..1 along arc length; uv.y: 0 (inner trailing body) -> 1 (outer razor cutting edge)
                float head = _Progress;
                float tail = head - _ArcLength;
                float localU = saturate((i.uv.x - tail) / max(0.04, _ArcLength));

                float inHead = 1.0 - smoothstep(head - 0.035, head + 0.015, i.uv.x);
                float inTail = smoothstep(tail, tail + _ArcLength * 0.58, i.uv.x);
                float along = saturate(inHead * inTail);
                if (along <= 0.002) discard;

                // Crisp crescent taper (thickest near head, razor-pointed tip and feathered tail)
                float crescent = pow(sin(localU * 3.14159265), 0.72);
                float2 qUv = _PixelGrid > 4.0 ? lerp(i.uv, floor(i.uv * _PixelGrid) / _PixelGrid, 0.72) : i.uv;

                float flow = fbm(float2(qUv.x * 18.0 - _Time.y * 18.0, qUv.y * 9.5));
                float fineSparks = vnoise(float2(qUv.x * 42.0 - _Time.y * 26.0, qUv.y * 18.0));
                float steppedFlow = lerp(flow, floor(flow * 5.0 + 0.35) / 5.0, 0.72);
                // Hand-inked calligraphy speedlines running razor-sharp along blade sweep!
                float brushStriations = 0.58 + 0.42 * smoothstep(0.22, 0.78, sin(i.uv.y * 46.0 + flow * 5.2));

                // Razor-crisp hand-drawn anime/HD-2D cel edge (tight smoothstep -> zero blurry fog!)
                float innerThreshold = lerp(0.88, 0.16, crescent) + (1.0 - steppedFlow) * 0.28;
                float bladeBody = smoothstep(innerThreshold, innerThreshold + 0.065, i.uv.y) * smoothstep(0.99, 0.93, i.uv.y) * brushStriations;
                float razorEdge = exp(-pow((i.uv.y - 0.89) / 0.026, 2.0)) * crescent;
                float outerBurn = exp(-pow((i.uv.y - 0.84) / 0.068, 2.0)) * crescent * (0.55 + 0.65 * steppedFlow);
                float headFlare = exp(-pow((i.uv.x - head + 0.022) / 0.048, 2.0)) * exp(-pow((i.uv.y - 0.87) / 0.085, 2.0));
                float sparkDots = smoothstep(0.76, 0.90, fineSparks) * smoothstep(0.18, 0.76, i.uv.y) * crescent * (1.0 - localU * 0.35);

                float mask = saturate(along * (bladeBody * 0.95 + razorEdge * 1.48 + outerBurn * 0.55 + headFlare * 1.20 + sparkDots * 0.95));
                if (mask <= 0.008) discard;

                half3 lightCol = lerp(_OuterColor.rgb, _TrailColor.rgb, (half)saturate(bladeBody * 0.75 + steppedFlow * 0.55));
                lightCol = lerp(lightCol, _CoreColor.rgb, (half)saturate(razorEdge * 1.25 + headFlare + sparkDots * 0.9));

                // Dark Reaper Mode: pitch-black ink void in blade body with incandescent blood-crimson HDR burning edge!
                if (_DarkCoreStrength > 0.01)
                {
                    float darkBody = smoothstep(innerThreshold + 0.06, innerThreshold + 0.24, i.uv.y) * smoothstep(0.86, 0.66, i.uv.y) * crescent;
                    half3 darkBlade = lerp(_OuterColor.rgb, _DarkColor.rgb, (half)saturate(darkBody * 1.15));
                    // Blazing crimson/violet fiery rim along both the outer cutting edge and ragged inner tear
                    float innerTearFire = exp(-pow((i.uv.y - innerThreshold - 0.05) / 0.055, 2.0)) * crescent * (0.65 + 0.65 * flow);
                    half3 rimFire = _TrailColor.rgb * (half)(outerBurn * 1.15 + innerTearFire * 1.15)
                                  + _CoreColor.rgb * (half)(razorEdge * 1.35 + headFlare * 1.25 + sparkDots);
                    half3 reaperCol = darkBlade + rimFire;
                    half3 finalCol = lerp(lightCol, reaperCol, (half)_DarkCoreStrength);
                    half alpha = saturate((half)(mask * _Intensity));
                    return half4(finalCol * (half)lerp(_Intensity, 1.0, _DarkCoreStrength * 0.65), alpha);
                }

                return half4(lightCol * (half)_Intensity, saturate((half)(mask * _Intensity)));
            }
            ENDHLSL
        }
    }
}
