Shader "RainbowEngine/OctopathMagicSigil"
{
    Properties
    {
        [HDR] _MainColor ("Sigil HDR Color", Color) = (2.8, 1.85, 0.55, 1)
        [HDR] _CoreColor ("Highlight HDR Color", Color) = (4.5, 4.2, 3.0, 1)
        _RotSpeed ("Rotation Speed", Float) = 1.15
        _Progress ("Expand/Fade Progress (0..1)", Range(0, 1)) = 0.35
        _StarPoints ("Star Geometry (6 or 8)", Float) = 6.0
        _Intensity ("Intensity", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+6"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "OctopathMagicSigil"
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
                half4 _MainColor;
                half4 _CoreColor;
                float _RotSpeed;
                float _Progress;
                float _StarPoints;
                float _Intensity;
            CBUFFER_END

            float2 rot2(float2 p, float a)
            {
                float c = cos(a), s = sin(a);
                return float2(p.x * c - p.y * s, p.x * s + p.y * c);
            }

            float sdRegularPoly(float2 p, float r, float n)
            {
                float an = 6.2831853 / n;
                float a = atan2(p.y, p.x);
                float bn = fmod(a + 6.2831853, an) - an * 0.5;
                float d = length(p) * cos(bn) - r * cos(an * 0.5);
                return abs(d);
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
                if (r > 1.02) discard;

                float t = _Time.y * _RotSpeed;
                float2 pr1 = rot2(p, t);
                float2 pr2 = rot2(p, -t * 1.35);

                // Triple concentric glowing rings
                float outerRing = exp(-pow((r - 0.90) / 0.022, 2.0));
                float midRing   = exp(-pow((r - 0.74) / 0.016, 2.0));
                float innerRing = exp(-pow((r - 0.42) / 0.018, 2.0));

                // Dual counter-rotating arcane star polygons (hexagram or octagram!)
                float sides = _StarPoints > 7.0 ? 4.0 : 3.0;
                float poly1 = exp(-pow(sdRegularPoly(pr1, 0.73, sides) / 0.018, 2.0));
                float poly2 = exp(-pow(sdRegularPoly(rot2(pr1, 3.1415926 / sides), 0.73, sides) / 0.018, 2.0));
                float star = saturate(poly1 + poly2) * smoothstep(0.92, 0.72, r);

                // Radial arcane rune ticks between midRing and outerRing
                float ang = atan2(pr2.y, pr2.x) + 3.1415926;
                float tickWave = smoothstep(0.62, 0.92, cos(ang * (_StarPoints * 4.0)));
                float runeBand = smoothstep(0.75, 0.78, r) * smoothstep(0.89, 0.86, r) * tickWave;

                // Expanding shockwave pulse ring
                float pulseR = lerp(0.12, 0.98, frac(_Progress * 1.35));
                float pulseRing = exp(-pow((r - pulseR) / 0.045, 2.0)) * (1.0 - _Progress * 0.6);

                // Cardinal 4-point Rainbow Castle editorial diamond nodes pinned along outer ring
                float2 dNode1 = abs(pr1 - float2(0.90, 0.0));
                float2 dNode2 = abs(pr1 - float2(-0.90, 0.0));
                float2 dNode3 = abs(pr1 - float2(0.0, 0.90));
                float2 dNode4 = abs(pr1 - float2(0.0, -0.90));
                float minD = min(min(dNode1.x + dNode1.y, dNode2.x + dNode2.y), min(dNode3.x + dNode3.y, dNode4.x + dNode4.y));
                float diamondPins = smoothstep(0.068, 0.022, minD);

                // Soft warm center aura
                float centerGlow = exp(-r * r * 5.5) * 0.45;

                float pattern = saturate(outerRing * 1.25 + midRing * 0.95 + innerRing * 0.85 + star * 1.12 + runeBand * 0.85 + pulseRing * 0.95 + diamondPins * 1.35 + centerGlow);
                if (pattern <= 0.008) discard;

                // Soft circular outer fade
                pattern *= smoothstep(1.0, 0.93, r);

                half3 col = lerp(_MainColor.rgb, _CoreColor.rgb, saturate(outerRing * 0.55 + star * 0.45 + pulseRing * 0.6 + diamondPins * 0.9));
                return half4(col * _Intensity, saturate(pattern * _Intensity));
            }
            ENDHLSL
        }
    }
}
