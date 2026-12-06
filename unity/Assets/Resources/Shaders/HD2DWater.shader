Shader "RainbowEngine/HD2DWater"
{
    Properties
    {
        _BaseMap ("Tileset Texture", 2D) = "white" {}
        _BaseColor ("Shallow Water Tint", Color) = (0.66, 0.86, 0.94, 1)
        _DepthColor ("Deep Water Tint (Teal-Sapphire)", Color) = (0.18, 0.42, 0.60, 1)
        _StageAlbedoScale ("World Albedo Headroom", Range(0.4, 1.2)) = 0.78
        _RippleSpeed ("Ripple Speed (XY Wave1, ZW Wave2)", Vector) = (0.48, 0.28, -0.34, 0.42)
        _RippleAmp ("Ripple UV Amplitude", Range(0.0, 0.015)) = 0.0020
        _CausticColor ("Caustic Ribbon Color", Color) = (0.68, 0.92, 0.94, 1)
        _CausticStrength ("Caustic Shimmer Strength", Range(0.0, 0.6)) = 0.22
        _FoamColor ("Shore Foam Color", Color) = (0.95, 0.94, 0.88, 1)
        _FoamWidth ("Shore Foam Width", Range(0.02, 0.28)) = 0.11
        _SparkleStrength ("Sun Sparkle Strength", Range(0.0, 1.5)) = 0.42
        _PixelSnap ("Pixel Wave Quantization", Float) = 16.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+10"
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
                float2 tileLocal  : TEXCOORD1; // 0..1 within tile for shore foam & depth gradient
                float4 color      : COLOR;     // r=NorthShore, g=SouthShore, b=EastShore, a=WestShore
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float2 tileLocal  : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 normalWS   : TEXCOORD3;
                float4 shoreMask  : COLOR;
                float  fogFactor  : TEXCOORD4;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            half _RealTimeShadowIntensity;
            half _NeoPixelCloudShadow;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half4  _DepthColor;
                half   _StageAlbedoScale;
                float4 _RippleSpeed;
                float  _RippleAmp;
                half4  _CausticColor;
                float  _CausticStrength;
                half4  _FoamColor;
                float  _FoamWidth;
                float  _SparkleStrength;
                float  _PixelSnap;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float t = _Time.y;
                float bob = sin(posWS.x * 2.4 + t * 1.9) * cos(posWS.z * 2.2 - t * 1.5) * 0.010;
                posWS.y += bob;

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.tileLocal = IN.tileLocal;
                OUT.shoreMask = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half3 EvalWaterAdditionalLight(Light addLight, float3 N, float3 V, half3 albedo)
            {
                float addAtten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                float addNdotL = saturate(dot(N, addLight.direction));
                half3 diff = albedo * addLight.color * (half)(addNdotL * addAtten * 0.92);
                float3 addH = normalize(addLight.direction + V);
                float addSpec = pow(saturate(dot(N, addH)), 32.0) * addAtten;
                return diff + addLight.color * (half)(addSpec * 0.28);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _Time.y;
                // Quantize world XZ to crisp HD-2D pixel-art water grid
                float snap = max(4.0, _PixelSnap);
                float2 wp = floor(IN.positionWS.xz * snap) / snap;

                // Dual scrolling wave interference
                float w1 = sin(wp.x * 5.0 + wp.y * 2.2 + t * _RippleSpeed.x * 3.6);
                float w2 = cos(wp.x * 2.6 - wp.y * 5.4 + t * _RippleSpeed.w * 3.4);
                float2 uvOffset = float2(w1, w2) * _RippleAmp;

                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv + uvOffset);

                // Shore proximity factor (0 = open deep basin center, 1 = bank edge)
                float2 lp = IN.tileLocal;
                float nearN = IN.shoreMask.r * (1.0 - smoothstep(0.0, 0.58, 1.0 - lp.y));
                float nearS = IN.shoreMask.g * (1.0 - smoothstep(0.0, 0.58, lp.y));
                float nearE = IN.shoreMask.b * (1.0 - smoothstep(0.0, 0.58, 1.0 - lp.x));
                float nearW = IN.shoreMask.a * (1.0 - smoothstep(0.0, 0.58, lp.x));
                float shoreProximity = saturate(max(max(nearN, nearS), max(nearE, nearW)));

                // Match world albedo headroom + rich deeper sapphire-teal center vs clear shallow shore!
                half3 depthTint = lerp(_DepthColor.rgb, _BaseColor.rgb, shoreProximity * 0.72h + 0.18h);
                half3 albedo = texCol.rgb * depthTint * _StageAlbedoScale;

                // Crisp pixel-art caustics ribbons (stronger in sunlit shallows, gentle in center)
                float c1 = valueNoise(wp * 2.3 + t * _RippleSpeed.xy);
                float c2 = valueNoise(wp * 3.5 + t * _RippleSpeed.zw);
                float caustic = smoothstep(0.60, 0.84, c1 * 0.55 + c2 * 0.45);
                albedo += _CausticColor.rgb * (half)(caustic * _CausticStrength * _StageAlbedoScale);

                // Animated crisp shoreline foam + soft dark wet bank contact shadow right at the rim
                float edgeWave = sin((wp.x + wp.y) * 6.8 + t * 2.5) * 0.022;
                float fw = _FoamWidth + edgeWave;
                float foamN = IN.shoreMask.r * (1.0 - smoothstep(0.0, fw, 1.0 - lp.y));
                float foamS = IN.shoreMask.g * (1.0 - smoothstep(0.0, fw, lp.y));
                float foamE = IN.shoreMask.b * (1.0 - smoothstep(0.0, fw, 1.0 - lp.x));
                float foamW = IN.shoreMask.a * (1.0 - smoothstep(0.0, fw, lp.x));
                float foam = smoothstep(0.30, 0.64, saturate(max(max(foamN, foamS), max(foamE, foamW))));
                // Deepened wet stone-basin contact shadow right inside the shoreline (grounds water into warm sandstone!)
                float bankShadow = saturate(shoreProximity * (1.0 - foam));
                albedo *= lerp(1.0h, 0.62h, (half)(bankShadow * 0.72));
                albedo = lerp(albedo, _FoamColor.rgb * _StageAlbedoScale * 1.12h, (half)(foam * 0.52));

                // Subtle perturbed normal for sunlit specular glints & warm sky reflection
                float3 N = normalize(float3(w1 * 0.12, 1.0, w2 * 0.12));
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadowInt = _RealTimeShadowIntensity > 0.001h ? _RealTimeShadowIntensity : 0.88h;
                half mainShadow = lerp(1.0h, (half)mainLight.shadowAttenuation, shadowInt);
                if (_NeoPixelCloudShadow > 0.001h)
                {
                    float2 cloudUV = (floor(IN.positionWS.xz * 2.0) * 0.5) * 0.062 + float2(t * 0.048, t * 0.022);
                    float cw1 = valueNoise(cloudUV);
                    float cw2 = valueNoise(cloudUV * 2.15 + float2(4.7, -3.1));
                    float cloudMask = smoothstep(0.46, 0.78, cw1 * 0.68 + cw2 * 0.32);
                    mainShadow *= (1.0h - (half)cloudMask * _NeoPixelCloudShadow);
                }
                float NdotL = saturate(dot(N, mainLight.direction));

                half3 sh = max(SampleSH(N), 0.0h);
                half3 lit = albedo * (sh * half3(0.76h, 0.82h, 0.96h) + mainLight.color * (half)(NdotL * mainShadow));

                // Grazing warm sky-bounce sheen (integrates water smoothly with warm sunlit town palettes)
                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.0);
                half3 skyRefl = lerp(sh, mainLight.color * 0.42h, 0.45h);
                lit += skyRefl * (half)(fresnel * 0.28);

                // Pixel-glint sun sparkles (gentle, crisp, never blown out)
                float3 H = normalize(mainLight.direction + V);
                float spec = pow(saturate(dot(N, H)), 42.0);
                float glintNoise = valueNoise(wp * 4.5 + float2(t * 0.85, -t * 0.65));
                float sparkle = smoothstep(0.76, 0.94, glintNoise) * (0.30 + spec * 1.35) * mainShadow;
                lit += mainLight.color * (half)(sparkle * _SparkleStrength);

                // Full Unity 6 URP Forward+ (_CLUSTER_LIGHT_LOOP) + Forward additional point lights!
                // Now fountains, bioluminescent elf lakes, and torchlit moats genuinely reflect local light pools!
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint dirIdx = 0u; dirIdx < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++dirIdx)
                {
                    Light addLight = GetAdditionalLight(dirIdx, IN.positionWS);
                    lit += EvalWaterAdditionalLight(addLight, N, V, albedo);
                }
                #endif

                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, IN.positionWS);
                    lit += EvalWaterAdditionalLight(addLight, N, V, albedo);
                LIGHT_LOOP_END
                #endif

                lit = MixFog(lit, IN.fogFactor);
                return half4(lit, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
