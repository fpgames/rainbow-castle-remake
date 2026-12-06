Shader "RainbowEngine/HD2DTilemapLit"
{
    Properties
    {
        _BaseMap ("Tileset Texture", 2D) = "white" {}
        _BaseColor ("Base Tint", Color) = (1, 1, 1, 1)
        _StageAlbedoScale ("World Albedo Headroom", Range(0.4, 1.2)) = 0.80
        _ForceUpwardNormal ("Force Upward Normal (Sculpted Relief)", Range(0, 1)) = 0.14
        _NormalMap ("Micro-Relief Normal (RGB) + SpecMask (A)", 2D) = "bump" {}
        _HasNormalMap ("Has Normal Map", Float) = 0
        _NormalStrength ("Normal Strength", Range(0, 1.5)) = 0.28
        _Smoothness ("Smoothness (Legacy Compat)", Range(0, 1)) = 0.0
        _SpecStrength ("Micro Specular Strength (Legacy Compat)", Range(0, 1.5)) = 0.0
        _AOStrength ("Vertex Contact AO Strength", Range(0, 1)) = 0.92
        _ShadowTint ("Cool Shadow Hue Tint", Color) = (0.50, 0.58, 0.86, 1)
        _MacroVarStrength ("Painterly Macro Variation", Range(0, 0.25)) = 0.07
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
                float4 color      : COLOR; // Carries wall side-shading & floor-to-wall contact AO!
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                half4  color      : COLOR;
                float  fogFactor  : TEXCOORD3;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            half _RealTimeShadowIntensity;
            half _NeoPixelCloudShadow;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _StageAlbedoScale;
                half   _ForceUpwardNormal;
                half   _HasNormalMap;
                half   _NormalStrength;
                half   _Smoothness;
                half   _SpecStrength;
                half   _AOStrength;
                half4  _ShadowTint;
                half   _MacroVarStrength;
            CBUFFER_END

            // Smooth 2D value noise for painterly ground/stone patina breakup
            float TileHash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float TileValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = TileHash21(i);
                float b = TileHash21(i + float2(1.0, 0.0));
                float c = TileHash21(i + float2(0.0, 1.0));
                float d = TileHash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float3 PerturbTileNormal(float3 N, float3 posWS, float2 uv, float3 nTS)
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
                return normalize((T * invmax) * nTS.x + (B * invmax) * nTS.y + N * nTS.z);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            // Pure Lambertian 3D world tile additional light
            half3 EvalTileAdditionalLight(Light addLight, float3 N)
            {
                float atten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                float addNdotL = saturate(dot(N, addLight.direction));
                return addLight.color * (half)(addNdotL * atten);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half3 vcol = lerp(half3(1.0h, 1.0h, 1.0h), IN.color.rgb, _AOStrength);
                half3 albedo = tex.rgb * _BaseColor.rgb * vcol * _StageAlbedoScale;

                // Upward normal blend gently tilts vertical facades skyward to catch ambient & key light
                float3 N = normalize(IN.normalWS);
                half specMask = 0.0h;
                if (_HasNormalMap > 0.5h && _NormalStrength > 0.01h)
                {
                    half4 nrmSample = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, IN.uv);
                    specMask = nrmSample.a;
                    float3 nTS;
                    nTS.xy = (nrmSample.rg * 2.0 - 1.0) * (_NormalStrength * 0.34);
                    nTS.z = sqrt(saturate(1.0 - dot(nTS.xy, nTS.xy)));
                    N = PerturbTileNormal(N, IN.positionWS, IN.uv, nTS);

                    // Painterly world-space patina breakup (quantized to 0.25m pixel clusters; HD mode only!)
                    float2 qPos = floor((IN.positionWS.xz + IN.positionWS.y * 0.35) * 4.0) * 0.25;
                    float nMacro = TileValueNoise(qPos * 0.19) * 0.65 + TileValueNoise(qPos * 0.47 + 13.7) * 0.35;
                    half shift = (half)((nMacro - 0.5) * 2.0) * _MacroVarStrength;
                    half3 patinaTint = half3(1.0h + shift * 0.72h, 1.0h + shift * 0.38h, 1.0h - shift * 0.52h);
                    albedo *= patinaTint;
                }
                N = normalize(lerp(N, float3(0.0, 1.0, 0.0), _ForceUpwardNormal));

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadowInt = _RealTimeShadowIntensity > 0.001h ? _RealTimeShadowIntensity : 0.86h;
                half mainShadow = lerp(1.0h, (half)mainLight.shadowAttenuation, shadowInt);
                // Sword of Convallaria style drifting sunlit cloud shadows (quantized subtly in world XZ; 0 in dungeons/night/sky)
                if (_NeoPixelCloudShadow > 0.001h)
                {
                    float2 cloudUV = (floor(IN.positionWS.xz * 2.0) * 0.5) * 0.062 + float2(_Time.y * 0.048, _Time.y * 0.022);
                    float c1 = TileValueNoise(cloudUV);
                    float c2 = TileValueNoise(cloudUV * 2.15 + float2(4.7, -3.1));
                    float cloudMask = smoothstep(0.46, 0.78, c1 * 0.68 + c2 * 0.32);
                    mainShadow *= lerp(1.0h, 1.0h - (half)cloudMask * _NeoPixelCloudShadow, 1.0h);
                }
                float NdotL = saturate(dot(N, mainLight.direction));
                half directMask = (half)(NdotL * mainShadow);

                // Warm-Key x Cool-Indigo-Shadow separation:
                // Sunlit faces stay purely warm & rich; cast shadows & back-facing crevices cool deeply into _ShadowTint!
                half3 shRaw = max(SampleSH(N), 0.0h);
                half3 shGraded = shRaw * lerp(_ShadowTint.rgb, half3(1.0h, 0.99h, 0.96h), saturate(directMask * 1.40h));
                half3 directLight = mainLight.color * directMask;
                half3 totalLight = shGraded + directLight;

                // Subtle specular highlight on carved stone/wood/marble (matte on grass/soil)
                half3 microSpec = half3(0.0h, 0.0h, 0.0h);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                if (specMask > 0.08h)
                {
                    float3 H = normalize(mainLight.direction + V);
                    float specPow = pow(saturate(dot(N, H)), 18.0);
                    microSpec = mainLight.color * (half)(specPow * mainShadow * specMask * 0.16);
                }

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint dirIdx = 0u; dirIdx < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++dirIdx)
                {
                    Light addLight = GetAdditionalLight(dirIdx, IN.positionWS);
                    totalLight += EvalTileAdditionalLight(addLight, N);
                }
                #endif

                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, IN.positionWS);
                    half3 addDiff = EvalTileAdditionalLight(addLight, N);
                    totalLight += addDiff;
                    if (specMask > 0.10h)
                    {
                        float3 addH = normalize(addLight.direction + V);
                        float addSpec = pow(saturate(dot(N, addH)), 16.0) * addLight.distanceAttenuation * addLight.shadowAttenuation;
                        microSpec += addLight.color * (half)(addSpec * specMask * 0.14);
                    }
                LIGHT_LOOP_END
                #endif

                half3 lit = albedo * totalLight + microSpec;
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
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings ShadowPassVertex(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - posWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif
                OUT.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, normWS, lightDirWS));
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowPassFragment(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DepthOnlyVertex(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half4 DepthOnlyFragment(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
