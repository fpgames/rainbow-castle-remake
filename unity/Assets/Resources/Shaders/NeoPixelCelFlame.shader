Shader "RainbowEngine/NeoPixelCelFlame"
{
    Properties
    {
        [HDR] _CoreColor ("Core Color", Color) = (2.1, 1.85, 1.15, 1.0)
        [HDR] _MidColor  ("Mid Flame Color", Color) = (1.75, 0.82, 0.18, 1.0)
        [HDR] _TipColor  ("Outer Tip Color", Color) = (1.15, 0.28, 0.08, 1.0)
        _Speed           ("Flicker Speed", Range(0.5, 12.0)) = 5.4
        _WindLean        ("Wind Lean", Range(-0.6, 0.6)) = 0.16
        _Phase           ("Phase Offset", Float) = 0.0
        _Intensity       ("Overall Alpha", Range(0.0, 1.5)) = 0.90
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-12"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "CelFlame"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            float4 _BattleHorizonHazeParams; // w = dimmingScale during ultimate casts

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _MidColor;
                half4 _TipColor;
                float _Speed;
                float _WindLean;
                float _Phase;
                half  _Intensity;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                return OUT;
            }

            // Evaluates one sinuous, sharply tapered hand-drawn anime fire tongue (0 = core, 1+ = outside)
            float EvalFlameTongue(float2 uv, float centerX, float baseWidth, float height, float t, float freq, float phase, float lean)
            {
                float y = uv.y / max(height, 0.1);
                if (y <= 0.0 || y >= 1.06) return 2.5;
                float sway = sin(y * 7.8 - t * freq + phase) * (0.14 * y)
                           + cos(y * 13.0 - t * freq * 1.48 + phase * 1.7) * (0.055 * y * y)
                           + lean * y * y;
                float dx = abs(uv.x - centerX - sway);
                // Taper cleanly into a dancing pointed anime flame tip (never a swollen balloon!)
                float halfW = baseWidth * pow(saturate(1.0 - y), 0.85) * (0.72 + 0.28 * sin(y * 10.0 - t * 2.3 + phase));
                float d = dx / max(halfW, 0.008);
                // Pinch cleanly into the coal bed at bottom
                d += (1.0 - smoothstep(0.0, 0.14, y)) * 0.50;
                // Carve crisp curling anime fire notches along the silhouette edges
                float notch = sin(y * 16.0 - t * 3.3 + phase + sign(uv.x - centerX) * 1.4) * 0.14 * y;
                return d + notch;
            }

            // Crisp 3-tongue sinuous hand-drawn anime cel-shaded living flame + rising detached spark licks
            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _Speed + _Phase;
                float2 uv = IN.uv;

                float hMain  = 0.86 + 0.10 * sin(t * 1.9) + 0.05 * cos(t * 3.5);
                float hLeft  = 0.62 + 0.12 * sin(t * 2.4 + 1.5);
                float hRight = 0.58 + 0.12 * cos(t * 2.2 + 2.8);

                float dMain  = EvalFlameTongue(uv, 0.50, 0.17, hMain,  t, 1.55, 0.0, _WindLean);
                float dLeft  = EvalFlameTongue(uv, 0.34, 0.12, hLeft,  t, 1.85, 1.9, _WindLean * 0.85 - 0.05);
                float dRight = EvalFlameTongue(uv, 0.66, 0.12, hRight, t, 1.75, 3.7, _WindLean * 0.85 + 0.05);

                // Smooth-min merges the glowing coal base while keeping 3 lively licking pointed tips!
                float k = 0.24;
                float h12 = saturate(0.5 + 0.5 * (dLeft - dMain) / k);
                float d12 = lerp(dLeft, dMain, h12) - k * h12 * (1.0 - h12);
                float h123 = saturate(0.5 + 0.5 * (dRight - d12) / k);
                float dFlame = lerp(dRight, d12, h123) - k * h123 * (1.0 - h123);

                // Two tiny rising detached flame licks curling off the tips
                float p1 = frac(t * 0.34 + 0.18);
                float2 s1 = float2(0.46 + sin(p1 * 6.5 + _Phase) * 0.11 + _WindLean * 0.30, 0.54 + p1 * 0.42);
                float dSpark1 = length((uv - s1) * float2(18.0, 10.5)) / max(1.0 - p1 * 0.78, 0.15);

                float p2 = frac(t * 0.29 + 0.67);
                float2 s2 = float2(0.56 + cos(p2 * 7.2 + _Phase * 1.4) * 0.10 + _WindLean * 0.35, 0.50 + p2 * 0.44);
                float dSpark2 = length((uv - s2) * float2(19.0, 11.0)) / max(1.0 - p2 * 0.78, 0.15);

                float dAll = min(dFlame, min(dSpark1, dSpark2));

                float outerA = 1.0 - smoothstep(0.84, 0.96, dAll);
                outerA *= smoothstep(0.02, 0.15, uv.y);
                if (outerA < 0.04) discard;

                // Crisp 2-tier cel-shaded color bands (Tip -> Mid -> Hot Luminous Heart)
                float midBand  = (1.0 - smoothstep(0.52, 0.62, dFlame)) * (1.0 - smoothstep(0.52, 0.76, uv.y));
                float coreBand = (1.0 - smoothstep(0.24, 0.34, dFlame + uv.y * 0.44)) * smoothstep(0.05, 0.18, uv.y) * (1.0 - smoothstep(0.30, 0.46, uv.y));
                float sparkHot = saturate(1.0 - smoothstep(0.45, 0.85, min(dSpark1, dSpark2)));

                half3 col = lerp(_TipColor.rgb, _MidColor.rgb, (half)saturate(midBand + sparkHot * 0.65));
                col = lerp(col, _CoreColor.rgb, (half)saturate(coreBand + sparkHot * 0.40));

                float dimScale = (_BattleHorizonHazeParams.w > 0.001) ? max(_BattleHorizonHazeParams.w, 0.28) : 1.0;
                return half4(col * (half)dimScale, (half)(outerA * _Intensity * lerp(0.55, 1.0, dimScale)));
            }
            ENDHLSL
        }
    }
}
