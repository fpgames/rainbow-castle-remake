Shader "RainbowEngine/OctopathSlashArc"
{
    Properties
    {
        [HDR] _CoreColor ("Blade Edge HDR Color", Color) = (5.0, 4.8, 3.8, 1)
        [HDR] _TrailColor ("Blade Trail HDR Color", Color) = (0.45, 2.2, 4.0, 1)
        [HDR] _OuterColor ("Outer Glow Color", Color) = (0.15, 0.55, 1.8, 1)
        _Progress ("Sweep Progress (0..1)", Range(0, 1.4)) = 0.5
        _ArcLength ("Visible Trail Length", Range(0.15, 1.0)) = 0.58
        _Intensity ("Alpha Intensity", Float) = 1.0
        _PixelGrid ("HD-2D Pixel Streak Grid", Float) = 54.0
        _ZTest ("ZTest", Float) = 8 // Always (crisp over target & floor)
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
            Name "OctopathSlashArc"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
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
                    lerp(hash21(i), hash21(i + float2(1, 0)), u.x),
                    lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x),
                    u.y);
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
                // uv.x runs 0..1 along the arc sweep; uv.y runs 0 (inner tail) -> 1 (outer razor edge)
                float head = _Progress;
                float tail = head - _ArcLength;

                // Head sharpness & tapered trailing sweep
                float inHead = 1.0 - smoothstep(head - 0.04, head + 0.02, i.uv.x);
                float inTail = smoothstep(tail, tail + _ArcLength * 0.65, i.uv.x);
                float along = saturate(inHead * inTail);
                if (along <= 0.002) discard;

                // Taper thickness at both ends of crescent arc with crisp pixel-stepped slash striations
                float crescentProfile = sin(saturate((i.uv.x - tail) / max(0.05, _ArcLength)) * 3.14159);
                float2 qUv = _PixelGrid > 2.0 ? lerp(i.uv, floor(i.uv * _PixelGrid) / _PixelGrid, 0.70) : i.uv;
                float streak = vnoise(float2(qUv.x * 18.0 - _Time.y * 12.0, qUv.y * 6.5));
                float steppedStreak = floor(streak * 3.0 + 0.35) / 3.0;

                // Sharp luminous outer cutting edge (uv.y near 0.86) + crisp pixel-eroded inner blade trail
                float bladeMask = smoothstep(0.22 + (1.0 - crescentProfile) * 0.52 + steppedStreak * 0.24, 0.78, i.uv.y)
                                * smoothstep(1.0, 0.89, i.uv.y);
                float razorEdge = exp(-pow((i.uv.y - 0.85) / 0.062, 2.0)) * crescentProfile;
                float headFlare = exp(-pow((i.uv.x - head + 0.025) / 0.072, 2.0)) * exp(-pow((i.uv.y - 0.83) / 0.14, 2.0));

                float mask = saturate(along * (bladeMask * 0.90 + razorEdge * 1.38 + headFlare * 1.22));
                if (mask <= 0.005) discard;

                half3 col = lerp(_OuterColor.rgb, _TrailColor.rgb, saturate(bladeMask + steppedStreak * 0.38));
                col = lerp(col, _CoreColor.rgb, saturate(razorEdge * 1.22 + headFlare));

                return half4(col * _Intensity, saturate(mask * _Intensity));
            }
            ENDHLSL
        }
    }
}
