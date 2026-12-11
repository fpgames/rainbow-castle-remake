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
        _Smoothness ("Surface Velvet Smoothness", Range(0, 1)) = 0.12
        _SpecStrength ("Surface Velvet Specular", Range(0, 1.5)) = 0.16
        _ShadowTint ("Cool Shadow Hue Tint", Color) = (0.58, 0.62, 0.78, 1)
        [HideInInspector] _SrcBlend ("Src Blend", Float) = 1
        [HideInInspector] _DstBlend ("Dst Blend", Float) = 0
        [HideInInspector] _ZWrite ("ZWrite", Float) = 1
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

            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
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

            // Global Convallaria-grade Battle Stage Lighting Director parameters
            // (Set by HD2DBattleStage during battle and reset to 0 on exit)
            half   _BattleStageFxEnabled;
            float4 _BattleStageOrigin;       // xyz = HD2DBattleStage.StageOrigin (0, -120, 0)
            float4 _BattlePoolCenterRadius;  // xy = centerXZ (stage-local), zw = radiusXZ
            float4 _BattlePoolParams;        // x = innerBoost, y = outerShade, z = fgVignetteZ, w = fgVignetteStrength
            float4 _BattleGoboParams;        // x = mode (0..6), y = strength, z = speed, w = extra
            half4  _BattleGoboAccentColor;   // rgb = accent glow (e.g. demon rift / warm rim), a = strength
            half4  _BattleHorizonHazeColor;  // rgb = air haze color, a = maxStrength
            float4 _BattleHorizonHazeParams; // x = zStart, y = zEnd, z = yFadeMax, w = dimmingScale (1 = normal, 0..1 when dimmed)
            float4 _BattleVfxLight0Pos;      // xyz = worldPos, w = range
            half4  _BattleVfxLight0Color;    // rgb = spell light hue, a = normalized intensity
            float4 _BattleVfxLight1Pos;
            half4  _BattleVfxLight1Color;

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

            // Painterly 3D stage additional light: rich diffuse + restrained grazing velvet reflection
            // so braziers, shrine lanterns, crystals & spell pulses shimmer naturally over damp stone / marble / obsidian!
            void EvalStageAdditionalLight(
                Light addLight, float3 N, float3 V, half specMask, half fresnel, float specPow,
                inout half3 diffAccum, inout half3 specAccum)
            {
                float atten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                float addNdotL = saturate(dot(N, addLight.direction));
                diffAccum += addLight.color * (half)(addNdotL * atten);

                if (_SpecStrength > 0.015h && addNdotL > 0.001)
                {
                    float3 H = normalize(addLight.direction + V);
                    float sp = pow(saturate(dot(N, H)), specPow);
                    half velvet = (half)(sp * atten) * specMask * _SpecStrength * (0.28h + 0.62h * fresnel);
                    specAccum += addLight.color * velvet;
                }
            }

            // Dedicated Battle Spell Dynamic Light on 3D Battle Floor (rich ground bounce + damp-stone specular!)
            void EvalStageBattleVfxLight(
                float4 lightPos, half4 lightCol, float3 posWS, float3 N, float3 V, half specMask, half fresnel, float specPow,
                inout half3 diffAccum, inout half3 specAccum)
            {
                if (lightCol.a <= 0.005h || lightPos.w <= 0.1) return;
                float3 toL = lightPos.xyz - posWS;
                float dist = length(toL);
                if (dist >= lightPos.w) return;
                float3 L = toL / max(dist, 0.001);
                float falloff = pow(saturate(1.0 - dist / lightPos.w), 1.32);
                half atten = (half)falloff * lightCol.a;
                float ndotl = saturate(dot(N, L));
                // Rich HD-2D micro-relief flagstone & grass dynamic spell bounce (sculpts normal ridges cleanly!)
                diffAccum += lightCol.rgb * (atten * (half)(0.26 + 0.74 * ndotl) * 1.48h);
                if (_SpecStrength > 0.01h)
                {
                    float3 H = normalize(L + V);
                    float sp = pow(saturate(dot(N, H)), max(8.0, specPow * 0.68));
                    specAccum += lightCol.rgb * ((half)sp * atten * specMask * _SpecStrength * (0.42h + 0.58h * fresnel) * 1.35h);
                }
            }

            // Procedural world-space theatrical Gobo shadow/light projection for each of the 6 arenas
            void EvalBattleStageGobo(float3 posWS, float upMask, out float goboDirect, out half3 goboEmissive)
            {
                goboDirect = 1.0;
                goboEmissive = half3(0.0h, 0.0h, 0.0h);
                int mode = (int)round(_BattleGoboParams.x);
                float strength = saturate(_BattleGoboParams.y);
                if (mode <= 0 || strength < 0.005) return;

                float t = _Time.y * _BattleGoboParams.z;
                float horizWeight = lerp(0.32, 1.0, upMask);

                if (mode == 1)
                {
                    // MEADOW: Lush leafy left oak-grove canopy shade + gentle drifting alpine cloud shadows + sunlit wind wave
                    float2 oakRel = (posWS.xz - float2(-4.95, 1.85)) / float2(5.15, 3.85);
                    float leafEdge = 0.22 * sin(posWS.x * 1.95 + posWS.z * 1.65 + t * 0.55)
                                   + 0.13 * cos(posWS.x * 3.40 - posWS.z * 2.55 - t * 0.38);
                    float oakShade = 1.0 - smoothstep(0.46, 1.18, length(oakRel) + leafEdge);
                    float oakDapple = 0.68 + 0.32 * sin(posWS.x * 3.1 + posWS.z * 2.7 + t * 0.42)
                                                  * cos(posWS.x * 2.2 - posWS.z * 3.3);
                    float oakAtten = oakShade * saturate(oakDapple) * 0.86;

                    // Soft rolling highland cloud shadows drifting across the sunlit clearing
                    float cloudA = sin(posWS.x * 0.30 - posWS.z * 0.17 - t * 0.32);
                    float cloudB = cos(posWS.x * 0.19 + posWS.z * 0.26 - t * 0.21 + 1.1);
                    float cloudShade = smoothstep(0.14, 0.82, cloudA * cloudB) * 0.38;

                    // Subtle sunlit wind-ripple sheen sweeping across open grass blades
                    float windGust = pow(saturate(sin(posWS.x * 0.72 + posWS.z * 0.28 - t * 2.1) * 0.5 + 0.5), 3.0);
                    float gustBoost = windGust * (1.0 - oakShade) * 0.10;

                    goboDirect = saturate(1.0 - saturate(oakAtten + cloudShade) * strength * horizWeight + gustBoost * upMask);
                }
                else if (mode == 2)
                {
                    // MISTY FOREST: Luminous silver-cyan moonlit canopy dapples over lush midnight-teal moss (never crushed black!)
                    float w1 = sin(posWS.x * 0.85 + posWS.z * 0.66 + t * 0.35);
                    float w2 = cos(posWS.x * 1.22 - posWS.z * 0.94 - t * 0.28 + 0.7);
                    float w3 = sin(posWS.x * 1.90 + posWS.z * 1.48 - t * 0.22);
                    float canopyGap = saturate((w1 * 0.46 + w2 * 0.36 + w3 * 0.18) * 0.5 + 0.56);

                    // Bright silver-teal moonlit clearing opening over Witch Boss & center trail + dappled mossy flanks
                    float2 gladeRel = (posWS.xz - float2(-0.85, 0.45)) / float2(5.6, 3.4);
                    float gladeOpen = smoothstep(1.30, 0.18, length(gladeRel));
                    float willowShadow = 1.0 - smoothstep(0.42, 1.10, length((posWS.xz - float2(-5.9, 2.4)) / float2(3.7, 3.3)));

                    float lightField = lerp(0.46 + canopyGap * 0.36, 0.96 + canopyGap * 0.44, gladeOpen) * (1.0 - willowShadow * 0.48);
                    goboDirect = lerp(1.0, lightField, strength * horizWeight);
                }
                else if (mode == 3)
                {
                    // CAVERN: Dramatic overhead subterranean fissure skylight pool + wet limestone shimmer
                    float2 fisRel = (posWS.xz - float2(-0.45, 0.35)) / float2(5.2, 2.95);
                    float rockJitter = 0.14 * sin(posWS.x * 1.65 - posWS.z * 1.35)
                                     + 0.08 * cos(posWS.x * 2.9 + posWS.z * 2.1);
                    float fissureBeam = smoothstep(1.18, 0.25, length(fisRel) + rockJitter);
                    float shimmer = 0.94 + 0.06 * sin(t * 0.9 + posWS.x * 0.5);
                    goboDirect = lerp(1.0, lerp(0.28, 1.18 * shimmer, fissureBeam), strength * horizWeight);

                    // Subtle damp underground mineral caustic shimmer near fissure puddle center
                    float puddle = smoothstep(2.6, 0.6, length(posWS.xz - float2(-0.8, 0.35)));
                    float caustic = pow(saturate(sin(posWS.x * 3.4 + t * 1.4) * cos(posWS.z * 3.1 - t * 1.1) * 0.5 + 0.5), 4.0);
                    float dimScale = max(_BattleHorizonHazeParams.w, 0.15);
                    goboEmissive = half3(0.24h, 0.72h, 0.98h) * (half)(puddle * caustic * 0.16 * upMask * dimScale);
                }
                else if (mode == 4)
                {
                    // CASTLE BALCONY: Low-angle golden-hour battlement slots & flanking tower long sunset shadows
                    float diag = posWS.x * 0.58 + posWS.z * 0.82;
                    float crenelSlot = smoothstep(-0.35, 0.42, sin(diag * 1.25 + 0.55));
                    float towerShadowL = 1.0 - smoothstep(0.25, 1.05, length((posWS.xz - float2(-6.3, 1.3)) / float2(3.4, 4.2)));
                    float towerShadowR = 1.0 - smoothstep(0.25, 1.05, length((posWS.xz - float2( 6.4, 1.6)) / float2(3.2, 4.0)));
                    float wallTuck = smoothstep(2.2, 4.1, posWS.z) * 0.32;
                    float litMask = lerp(0.54, 1.12, crenelSlot) * (1.0 - saturate(towerShadowL * 0.58 + towerShadowR * 0.45 + wallTuck));
                    goboDirect = lerp(1.0, saturate(litMask), strength * horizWeight);
                }
                else if (mode == 5)
                {
                    // ANCIENT TEMPLE: Iconic monumental diagonal cathedral colonnade pillar shadow stripes + subtle sanctuary gold shimmer!
                    float diag = posWS.x * 0.68 + posWS.z * 0.74;
                    float colWave = cos((diag - 0.15) * 1.38);
                    float sunStripe = smoothstep(-0.24, 0.30, colWave);
                    float centerStar = smoothstep(4.0, 1.1, length(posWS.xz - float2(-0.2, 0.1)));
                    float templeMask = lerp(0.32, 1.22, saturate(sunStripe + centerStar * 0.28));
                    goboDirect = lerp(1.0, templeMask, strength * horizWeight);

                    // Ultra-restrained golden celestial ring pulse inside the inlaid floor medallion
                    float ringR = length(posWS.xz - float2(0.0, 0.05));
                    float ringBand = exp(-pow((ringR - 2.15) * 3.8, 2.0)) + exp(-pow((ringR - 1.18) * 4.5, 2.0)) * 0.6;
                    float breathe = 0.55 + 0.45 * sin(t * 1.25 + ringR * 0.9);
                    float dimScale = max(_BattleHorizonHazeParams.w, 0.15);
                    goboEmissive = half3(1.00h, 0.86h, 0.44h) * (half)(ringBand * breathe * 0.16 * upMask * dimScale);
                }
                else if (mode == 6)
                {
                    // DARK DEMON HALL: Eclipse obsidian spotlight + seamless radial crimson altar glow (ZERO periodic math grid!)
                    // Organic glowing crevices come strictly from the hand-painted obsidian texture normal relief via crackMask in frag()!
                    float r = length((posWS.xz - float2(-0.25, 0.15)) / float2(5.4, 3.1));
                    float eclipsePool = smoothstep(1.30, 0.20, r);
                    goboDirect = lerp(1.0, lerp(0.42, 1.26, eclipsePool), strength * horizWeight);

                    float altarGlow = smoothstep(1.16, 0.16, r) * 0.62 + exp(-pow((r - 0.72) * 2.2, 2.0)) * 0.46;
                    float backRift = smoothstep(0.8, 4.5, posWS.z) * 0.52;
                    float pulse = 0.84 + 0.16 * sin(t * 1.25);
                    float dimScale = max(_BattleHorizonHazeParams.w, 0.15);
                    goboEmissive = _BattleGoboAccentColor.rgb
                        * (half)(saturate(altarGlow + backRift) * pulse * _BattleGoboAccentColor.a * upMask * dimScale);
                }
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half outAlpha = tex.a * _BaseColor.a;
                // Muted architectural headroom so 3D floors/walls sit calmly beneath Bloom threshold & let characters pop!
                half3 albedo = tex.rgb * _BaseColor.rgb * _StageAlbedoScale;

                // Upward normal blend gently tilts vertical walls skyward to catch ambient & key light
                float3 geomN = normalize(IN.normalWS);
                float upMask = saturate(geomN.y * 1.15);
                float3 N = geomN;
                half specMask = 0.72h;
                half crackMask = 0.65h;
                if (_HasNormalMap > 0.5h && _NormalStrength > 0.01h)
                {
                    half4 nrmSample = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, IN.uv);
                    specMask = lerp(0.50h, 1.0h, nrmSample.a);
                    // Restrained micro-relief (0.36x) catches raking sunset & flickering firelight without noisy bumpiness
                    float3 nTS;
                    nTS.xy = (nrmSample.rg * 2.0 - 1.0) * (_NormalStrength * 0.36);
                    crackMask = lerp(0.55h, 1.35h, saturate((half)length(nTS.xy) * 3.8h));
                    nTS.z = sqrt(saturate(1.0 - dot(nTS.xy, nTS.xy)));
                    N = PerturbNormalCotangent(N, IN.positionWS, IN.uv, nTS);
                }
                N = normalize(lerp(N, float3(0.0, 1.0, 0.0), _ForceUpwardNormal));

                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half fresnel = pow(1.0h - saturate(dot(N, V)), 2.2h);
                float specPow = lerp(7.0, 34.0, saturate((float)_Smoothness));

                // Theatrical Stage Light Pool + Foreground Framing + Procedural Gobo Shadow Projection (stage-local!)
                float3 stagePos = IN.positionWS - _BattleStageOrigin.xyz;
                float stageLightMask = 1.0;
                float stageAmbientMask = 1.0;
                float goboDirect = 1.0;
                half3 goboEmissive = half3(0.0h, 0.0h, 0.0h);
                if (_BattleStageFxEnabled > 0.5h)
                {
                    float2 dPool = (stagePos.xz - _BattlePoolCenterRadius.xy) / max(_BattlePoolCenterRadius.zw, float2(0.1, 0.1));
                    float poolFactor = smoothstep(1.38, 0.14, length(dPool));
                    float fgFactor = smoothstep(_BattlePoolParams.z, _BattlePoolParams.z - 3.0, stagePos.z);
                    float rawPool = lerp(_BattlePoolParams.y, 1.0 + _BattlePoolParams.x, poolFactor)
                                  * (1.0 - fgFactor * _BattlePoolParams.w);
                    stageLightMask = lerp(lerp(0.76, 1.0, rawPool), rawPool, upMask);
                    stageAmbientMask = lerp(0.86, 1.0, poolFactor) * (1.0 - fgFactor * _BattlePoolParams.w * 0.52);

                    EvalBattleStageGobo(stagePos, upMask, goboDirect, goboEmissive);
                }

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half shadowInt = _RealTimeShadowIntensity > 0.001h ? _RealTimeShadowIntensity : 0.78h;
                half mainShadow = lerp(1.0h, (half)mainLight.shadowAttenuation, shadowInt);
                float NdotL = saturate(dot(N, mainLight.direction));

                half combinedDirectMask = saturate(mainShadow * (half)goboDirect);
                // True painterly colored shadows: shadowed pockets absorb _ShadowTint (indigo/teal/violet/plum) instead of muddy grey!
                half3 shadowTintFactor = lerp(_ShadowTint.rgb, half3(1.0h, 1.0h, 1.0h), saturate(combinedDirectMask * 0.72h + 0.28h));
                half3 ambientLight = max(SampleSH(N), 0.0h) * shadowTintFactor * (half)stageAmbientMask;
                half3 directLight = mainLight.color * (half)(NdotL * combinedDirectMask * stageLightMask);

                half3 specAccum = half3(0.0h, 0.0h, 0.0h);
                if (_SpecStrength > 0.015h && NdotL > 0.001)
                {
                    float3 H = normalize(mainLight.direction + V);
                    float sp = pow(saturate(dot(N, H)), specPow);
                    half velvet = (half)(sp * combinedDirectMask * stageLightMask) * specMask * _SpecStrength * (0.20h + 0.56h * fresnel);
                    specAccum += mainLight.color * velvet;
                }

                // Additional Lights: full Unity 6 URP Forward+ (_CLUSTER_LIGHT_LOOP) + Forward support
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint dirIdx = 0u; dirIdx < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++dirIdx)
                {
                    Light addLight = GetAdditionalLight(dirIdx, IN.positionWS);
                    EvalStageAdditionalLight(addLight, N, V, specMask, fresnel, specPow, directLight, specAccum);
                }
                #endif

                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, IN.positionWS);
                    EvalStageAdditionalLight(addLight, N, V, specMask, fresnel, specPow, directLight, specAccum);
                LIGHT_LOOP_END
                #endif

                if (_BattleStageFxEnabled > 0.5h)
                {
                    EvalStageBattleVfxLight(_BattleVfxLight0Pos, _BattleVfxLight0Color, IN.positionWS, N, V, specMask, fresnel, specPow, directLight, specAccum);
                    EvalStageBattleVfxLight(_BattleVfxLight1Pos, _BattleVfxLight1Color, IN.positionWS, N, V, specMask, fresnel, specPow, directLight, specAccum);
                }

                half3 lit = albedo * (ambientLight + directLight) + specAccum * (0.45h + 0.55h * albedo) + goboEmissive * crackMask;

                // Seamless Atmospheric Horizon Depth Haze (melts far floor boundary softly into distant air!)
                if (_BattleStageFxEnabled > 0.5h && _BattleHorizonHazeColor.a > 0.004h)
                {
                    float hz = smoothstep(_BattleHorizonHazeParams.x, _BattleHorizonHazeParams.y, stagePos.z);
                    float hy = 1.0 - smoothstep(0.0, max(_BattleHorizonHazeParams.z, 0.5), max(stagePos.y, 0.0));
                    float dimScale = max(_BattleHorizonHazeParams.w, 0.18);
                    half hazeAmt = saturate((half)(hz * hy) * _BattleHorizonHazeColor.a);
                    lit = lerp(lit, _BattleHorizonHazeColor.rgb * (half)dimScale, hazeAmt);
                }

                lit = MixFog(lit, IN.fogFactor);
                return half4(lit, outAlpha);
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
                float3 nWS = TransformObjectToWorldNormal(IN.normalOS);
                posWS = ApplyShadowBias(posWS, nWS, _LightDirection);
                OUT.positionCS = TransformWorldToHClip(posWS);
                #if UNITY_REVERSED_Z
                    OUT.positionCS.z = min(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    OUT.positionCS.z = max(OUT.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }
    }
}
