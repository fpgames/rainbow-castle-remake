Shader "RainbowEngine/NeoPixelStageLit"
{
    Properties
    {
        _BaseMap ("Stage Albedo", 2D) = "white" {}
        _BaseColor ("Base Tint", Color) = (1, 1, 1, 1)
        _StageAlbedoScale ("Stage Albedo Headroom", Range(0.4, 1.2)) = 0.72
        _ForceUpwardNormal ("Force Upward Normal Blend", Range(0, 1)) = 0.25
        _NormalMap ("Micro-Relief Normal (RGB) + SpecMask (A)", 2D) = "bump" {}
        _HasNormalMap ("Has Normal Map", Float) = 0
        _NormalStrength ("Normal Strength", Range(0, 1.5)) = 0.22
        _Smoothness ("Smoothness (Legacy Compat)", Range(0, 1)) = 0.0
        _SpecStrength ("Micro Specular Strength (Legacy Compat)", Range(0, 1.5)) = 0.0
        _ShadowTint ("Cool Shadow Hue Tint", Color) = (0.58, 0.62, 0.78, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            half _RealTimeShadowIntensity;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _StageAlbedoScale;
                half   _ForceUpwardNormal;
                half   _HasNormalMap;
                half   _NormalStrength;
                half   _Smoothness;
                half   _SpecStrength;
                half4  _ShadowTint;
            CBUFFER_END

            float3 PerturbNormalCotangent(float3 N, float3 posWS, float2 uv, float3 nTS)
            {
                float3 dp1 = ddx(posWS);
                float3 dp2 = ddy(posWS);
                float2 duv1 = ddx(uv);
                float2 duv2 = ddy(uv);

                float3 dp2perp = cross(dp2, N);
                float3 dp1perp = cross(N, dp1);
                float3 T = dp2perp * duv1.x + dp1perp * duv2.x;
                float3 B = dp2perp * duv1.y + dp1perp * duv2.y;
                float invmax = rsqrt(max(dot(T, T), dot(B, B)) + 1e-7);
                T *= invmax;
                B *= invmax;
                return normalize(T * nTS.x + B * nTS.y + N * nTS.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            // Pure Lambertian 3D stage additional light (matte diffuse, zero plastic specular glaze!)
            half3 EvalStageAdditionalLight(Light addLight, float3 N)
            {
                float atten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                float addNdotL = saturate(dot(N, addLight.direction));
                return addLight.color * (half)(addNdotL * atten);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                // Muted architectural headroom so 3D floors/walls sit calmly beneath Bloom threshold & let characters pop!
                half3 albedo = tex.rgb * _BaseColor.rgb * _StageAlbedoScale;

                // Upward normal blend gently tilts vertical walls skyward to catch ambient & key light
                float3 N = normalize(IN.normalWS);
                if (_HasNormalMap > 0.5h && _NormalStrength > 0.01h)
                {
                    half4 nrmSample = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, IN.uv);
                    // Keep stage micro-relief very restrained (0.25x) so stonework stays painterly matte
                    float3 nTS;
                    nTS.xy = (nrmSample.rg * 2.0 - 1.0) * (_NormalStrength * 0.25);
                    nTS.z = sqrt(saturate(1.0 - dot(nTS.xy, nTS.xy)));
                    N = PerturbNormalCotangent(N, IN.positionWS, IN.uv, nTS);
                }
                N = normalize(lerp(N, float3(0.0, 1.0, 0.0), _ForceUpwardNormal));

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadowInt = _RealTimeShadowIntensity > 0.001h ? _RealTimeShadowIntensity : 0.78h;
                half mainShadow = lerp(1.0h, (half)mainLight.shadowAttenuation, shadowInt);
                float NdotL = saturate(dot(N, mainLight.direction));

                half3 totalLight = max(SampleSH(N), 0.0h) + mainLight.color * (half)(NdotL * mainShadow);

                // Additional Lights: full Unity 6 URP Forward+ (_CLUSTER_LIGHT_LOOP) + Forward support
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint dirIdx = 0u; dirIdx < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++dirIdx)
                {
                    Light addLight = GetAdditionalLight(dirIdx, IN.positionWS);
                    totalLight += EvalStageAdditionalLight(addLight, N);
                }
                #endif

                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, IN.positionWS);
                    totalLight += EvalStageAdditionalLight(addLight, N);
                LIGHT_LOOP_END
                #endif

                half3 lit = albedo * totalLight;
                lit = MixFog(lit, IN.fogFactor);
                return half4(lit, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            float3 _LightDirection;

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);
                posWS = ApplyShadowBias(posWS, nrmWS, _LightDirection);
                OUT.positionCS = TransformWorldToHClip(posWS);
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
