Shader "RainbowEngine/HD2DHeroTurnAura"
{
    Properties
    {
        _BaseMap ("Sprite Sheet", 2D) = "white" {}
        _CellRect ("Frame Cell UV Rect (uMin, vMin, uMax, vMax)", Vector) = (0, 0, 1, 1)
        [HDR] _CoreColor ("Inner Luminous Core Color", Color) = (1.18, 1.36, 1.44, 1)
        [HDR] _HaloColor ("Outer Electric Glow Color", Color) = (0.38, 0.90, 1.18, 1)
        _Intensity ("Aura Intensity", Range(0, 1.5)) = 0.86
        _RadiusScale ("Aura Radius Scale", Range(0.2, 2.0)) = 0.62
        _Cutoff ("Sprite Alpha Cutoff", Range(0, 1)) = 0.40
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-2"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "HeroTurnAura"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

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
                float  fogFactor  : TEXCOORD1;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseMap_TexelSize;
                float4 _CellRect;
                half4  _CoreColor;
                half4  _HaloColor;
                half   _Intensity;
                float  _RadiusScale;
                half   _Cutoff;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            inline half SampleCellAlpha(float2 uv)
            {
                if (uv.x < _CellRect.x || uv.x > _CellRect.z || uv.y < _CellRect.y || uv.y > _CellRect.w)
                    return 0.0h;
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (_Intensity <= 0.001h)
                    clip(-1.0);

                // Pixel-space texel step so outline thickness stays consistent across 16x4 and 4x4 sheets
                float2 px = _BaseMap_TexelSize.xy;

                // 16 smooth radial directions across 3 concentric rings for silky FF HD-2D white-core + ice-blue bloom
                static const float2 dirs[16] = {
                    float2( 1.0000,  0.0000), float2( 0.9239,  0.3827), float2( 0.7071,  0.7071), float2( 0.3827,  0.9239),
                    float2( 0.0000,  1.0000), float2(-0.3827,  0.9239), float2(-0.7071,  0.7071), float2(-0.9239,  0.3827),
                    float2(-1.0000,  0.0000), float2(-0.9239, -0.3827), float2(-0.7071, -0.7071), float2(-0.3827, -0.9239),
                    float2( 0.0000, -1.0000), float2( 0.3827, -0.9239), float2( 0.7071, -0.7071), float2( 0.9239, -0.3827)
                };

                half centerA = SampleCellAlpha(IN.uv);
                half maxCore = centerA;
                half sumMid = 0.0h;
                half sumOuter = 0.0h;

                // Refined razor-thin crystalline silhouette core + pure ice-cyan bloom (Issue #96 Option 2A)
                float rs = max(0.2, _RadiusScale);
                float2 rCore  = px * (1.35 * rs);
                float2 rMid   = px * (2.55 * rs);
                float2 rOuter = px * (4.25 * rs);

                UNITY_UNROLL
                for (int k = 0; k < 16; k++)
                {
                    half aCore = SampleCellAlpha(IN.uv + dirs[k] * rCore);
                    maxCore = max(maxCore, aCore);

                    half aMid = SampleCellAlpha(IN.uv + dirs[k] * rMid);
                    sumMid += step(_Cutoff, aMid);

                    half aOut = SampleCellAlpha(IN.uv + dirs[k] * rOuter);
                    sumOuter += step(_Cutoff, aOut);
                }

                half coreMask  = smoothstep(_Cutoff * 0.5h, _Cutoff * 1.15h, maxCore);
                half midMask   = smoothstep(0.02h, 0.55h, sumMid / 16.0h);
                half outerMask = saturate((sumOuter / 16.0h) * 1.85h);

                half breath = 0.93h + 0.07h * (half)sin(_Time.y * 3.6);
                half alpha = saturate(max(coreMask * 0.98h, max(midMask * 0.80h, outerMask * 0.42h)) * _Intensity * breath);
                if (alpha <= 0.004h)
                    clip(-1.0);

                // Pure brilliant luminous white core transitioning smoothly into vibrant ice-cyan/azure outer bloom
                half coreWeight = smoothstep(0.25h, 0.88h, coreMask);
                half3 rgb = lerp(_HaloColor.rgb, _CoreColor.rgb, coreWeight) * breath;
                rgb = MixFog(rgb, IN.fogFactor);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
