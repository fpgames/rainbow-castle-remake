Shader "RainbowEngine/NeoPixelSpriteLit"
{
    Properties
    {
        _BaseMap ("Sprite Texture", 2D) = "white" {}
        _BaseColor ("Base Tint", Color) = (1, 1, 1, 1)
        _SpriteAlbedoScale ("Sprite Albedo Headroom", Range(0.5, 1.2)) = 0.784314
        _NormalMap ("Pixel Normal (RGB) + SpecMask (A)", 2D) = "bump" {}
        _HasNormalMap ("Has Normal Map", Float) = 0
        _NormalStrength ("Normal Strength", Range(0, 1.5)) = 0.90
        _UseUpwardNormal ("Upward Normal Blend", Range(0, 1)) = 0.0
        _UseLightAdjustment ("Enable Scene Sprite Light Adjustment", Float) = 1.0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.42
        _ShadowTint ("Shadow Hue Tint (Fallback)", Color) = (0.76, 0.78, 0.90, 1)
        _WarmHighlightTint ("Sun Highlight Tint (Legacy Compat)", Color) = (1.0, 1.0, 1.0, 1)
        _RimColor ("Silhouette Rim Color (Legacy Compat)", Color) = (1.0, 0.94, 0.78, 1)
        _RimStrength ("Silhouette Rim Strength (Legacy Compat)", Range(0, 1.5)) = 0.0
        _SpecStrength ("Pixel Specular Strength (Legacy Compat)", Range(0, 1.0)) = 0.0
        _AmbientLift ("Face Shadow Protection Lift", Range(0, 0.6)) = 0.0
        [HDR] _EmissionColor ("Emission / Flash", Color) = (0, 0, 0, 1)
        _OcclusionSilhouette ("Enable Occlusion Silhouette (0/1)", Float) = 0.0
        _SilhouetteTint ("Occlusion Silhouette Tint & Opacity", Color) = (0.84, 0.88, 0.96, 0.92)
        _SilhouetteSat ("Occlusion Silhouette Saturation", Range(0, 1)) = 0.80
        [HideInInspector] _CharacterStencilWrite ("Character Stencil Write Mask (0=Prop, 1=Character)", Int) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
            Cull Off

            // Mark URP user stencil bit 0 (0x01) on opaque character pixels so characters
            // behind another character never draw an occlusion silhouette on top of them.
            // Scene geometry (HD2DTilemapLit) and props (_CharacterStencilWrite = 0) keep bit 0 clear.
            Stencil
            {
                Ref 1
                WriteMask [_CharacterStencilWrite]
                Comp Always
                Pass Replace
                Fail Keep
                ZFail Keep
            }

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
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float3 tangentWS   : TEXCOORD3;
                float3 bitanWS     : TEXCOORD4;
                float  fogFactor   : TEXCOORD5;
                float  heightRatio : TEXCOORD6;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_NormalMap);
            SAMPLER(sampler_NormalMap);

            // Scene-level global character lighting decoupling:
            //   rgb = intensity & color-temperature multiplier for sprites
            //   a   = light-color saturation preservation (lerp from luminance average)
            half4 _SpriteDirectLightTint;
            half4 _SpriteIndirectLightTint;
            half  _RealTimeShadowIntensity;

            // Battle-only arena lighting fusion globals (reset to 0 when leaving battle; zero effect in exploration)
            half   _BattleStageFxEnabled;
            float4 _BattleStageOrigin;       // xyz = HD2DBattleStage.StageOrigin (0, -120, 0)
            half4  _BattleSpriteRimColor;    // rgb = arena rim color, a = blend weight (0 = exploration default)
            half   _BattleSpriteRimBoost;    // extra rim sculpture lift for theatrical battle contrast
            half4  _BattleHorizonHazeColor;  // rgb = distant air veil color, a = max strength
            float4 _BattleHorizonHazeParams; // x = zStart (>= 2.6, never touches combatants), y = zEnd, z = yFadeMax, w = dimmingScale

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _SpriteAlbedoScale;
                half   _HasNormalMap;
                half   _NormalStrength;
                half   _UseUpwardNormal;
                half   _UseLightAdjustment;
                half   _Cutoff;
                half4  _ShadowTint;
                half4  _WarmHighlightTint;
                half4  _RimColor;
                half   _RimStrength;
                half   _SpecStrength;
                half   _AmbientLift;
                half4  _EmissionColor;
                half   _OcclusionSilhouette;
                half4  _SilhouetteTint;
                half   _SilhouetteSat;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);

                // Sprite normal basis: blend between sprite front normal and object +Y upward vector
                float3 frontWS = normalize(TransformObjectToWorldNormal(IN.normalOS));
                float3 upWS = normalize(TransformObjectToWorldDir(float3(0.0, 1.0, 0.0)));
                OUT.normalWS = normalize(lerp(frontWS, upWS, _UseUpwardNormal));
                OUT.tangentWS = normalize(TransformObjectToWorldDir(float3(1.0, 0.0, 0.0)));
                OUT.bitanWS = upWS;

                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                OUT.heightRatio = saturate(IN.positionOS.y / 1.15);
                return OUT;
            }

            // Light-color desaturation + tint control formula:
            //   avg = (r + g + b) * (1/3);
            //   out = lerp(avg, col, ctrl.a) * ctrl.rgb;
            inline half3 ApplySpriteLightControl(half3 lightCol, half4 ctrl)
            {
                half avg = (lightCol.r + lightCol.g + lightCol.b) * 0.333333h;
                return lerp(avg.xxx, lightCol, ctrl.a) * ctrl.rgb;
            }

            void AccumulateSpriteAdditionalLight(
                Light addLight, float3 N, float3 baseN, float3 V, half specMask, half edgeCurve, half heightRatio, half4 directCtrl,
                inout half3 directAccum, inout half3 specAccum, inout half3 backRimAccum)
            {
                float atten = addLight.distanceAttenuation * addLight.shadowAttenuation;
                half3 lCol = ApplySpriteLightControl(addLight.color, directCtrl);
                float rawDot = dot(N, addLight.direction);
                float ndotl = saturate(rawDot);

                if (_BattleStageFxEnabled > 0.5h)
                {
                    // Soft theatrical wrap lets nearby warm braziers / spirit lanterns / crystals gently kiss cloaks & faces
                    float wrap = saturate((rawDot + 0.36) / 1.36);
                    ndotl = max(ndotl, wrap * 0.40);

                    // True Point-Light Back-Rim / Side-Rim: lights placed behind or beside combatants (braziers, lanterns,
                    // crystals, thunder flashes, VFX bursts) carve a live flickering rim along head, hair, shoulders & armor!
                    if (_HasNormalMap > 0.5h && edgeCurve > 0.05h)
                    {
                        float3 tangentPart = N - baseN * dot(N, baseN);
                        float bevelAlign = saturate(dot(tangentPart, addLight.direction) * 1.40 + 0.42);
                        float backWrap = saturate(-dot(baseN, addLight.direction) * 0.55 + 0.62);
                        float rimAtten = min(atten, 1.55);
                        half rimW = edgeCurve * (half)(rimAtten * bevelAlign * backWrap) * lerp(0.45h, 1.0h, heightRatio);
                        backRimAccum += lCol * (rimW * 0.42h);
                    }
                }

                directAccum += lCol * (half)(atten * ndotl);

                // Metallic/armor torchlight micro-specular catch
                if (specMask > 0.12h && _SpecStrength > 0.01h)
                {
                    float3 H = normalize(addLight.direction + V);
                    float sp = pow(saturate(dot(N, H)), 18.0);
                    specAccum += lCol * (half)(sp * atten * specMask * _SpecStrength * 0.38);
                }
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half alpha = tex.a * _BaseColor.a;
                clip(alpha - _Cutoff);

                // Base sprite albedo headroom keeps sprite midtones cleanly below
                // the Bloom threshold so characters stay crisp while lit bevels glow naturally!
                half3 albedo = tex.rgb * _BaseColor.rgb * _SpriteAlbedoScale;

                // Pixel-snapped tangent-space normal reconstruction + material spec mask
                float3 baseN = normalize(IN.normalWS);
                float3 T = normalize(IN.tangentWS);
                float3 B = normalize(IN.bitanWS);
                float3 N = baseN;
                half specMask = 0.0h;
                half edgeCurve = 0.0h;

                if (_HasNormalMap > 0.5h)
                {
                    half4 nrmSample = SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, IN.uv);
                    specMask = nrmSample.a;
                    float3 nTS;
                    nTS.xy = (nrmSample.rg * 2.0 - 1.0) * _NormalStrength;
                    nTS.z = sqrt(saturate(1.0 - dot(nTS.xy, nTS.xy)));
                    N = normalize(T * nTS.x + B * nTS.y + baseN * nTS.z);
                    edgeCurve = (half)saturate(length(nTS.xy) * 1.12);
                }

                // Resolve global sprite direct/indirect decoupling vectors (with safe sunlit defaults if unset)
                half4 rawDirect = (_SpriteDirectLightTint.r + _SpriteDirectLightTint.g + _SpriteDirectLightTint.b) > 0.001h
                    ? _SpriteDirectLightTint
                    : half4(1.42h, 1.38h, 1.32h, 0.92h);
                half4 rawIndirect = (_SpriteIndirectLightTint.r + _SpriteIndirectLightTint.g + _SpriteIndirectLightTint.b) > 0.001h
                    ? _SpriteIndirectLightTint
                    : half4(0.64h, 0.66h, 0.74h, 0.90h);
                half shadowInt = _RealTimeShadowIntensity > 0.001h ? _RealTimeShadowIntensity : 0.78h;

                half4 directCtrl = lerp(half4(1.0h, 1.0h, 1.0h, 1.0h), rawDirect, _UseLightAdjustment);
                half4 indirectCtrl = lerp(half4(1.0h, 1.0h, 1.0h, 1.0h), rawIndirect, _UseLightAdjustment);

                // 1) Indirect Ambient (Unity Trilight SH — upright sprites sample rich Equator horizon fill!)
                half3 sh = max(SampleSH(N), 0.0h);
                half3 indirectLit = ApplySpriteLightControl(sh, indirectCtrl);

                // 2) Main Directional Light (pure Lambertian N·L + real-time shadow attenuation + metallic micro-specular)
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half mainShadow = lerp(1.0h, (half)mainLight.shadowAttenuation, shadowInt);
                half3 mainCol = ApplySpriteLightControl(mainLight.color, directCtrl);
                float mainNdotL = saturate(dot(N, mainLight.direction));
                half3 directLit = mainCol * (mainShadow * (half)mainNdotL);

                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half3 specAccum = half3(0.0h, 0.0h, 0.0h);
                if (specMask > 0.12h && _SpecStrength > 0.01h)
                {
                    float3 H = normalize(mainLight.direction + V);
                    float sp = pow(saturate(dot(N, H)), 18.0);
                    specAccum += mainCol * (half)(sp * mainShadow * specMask * _SpecStrength * 0.42);
                }

                // 3) Additional Lights: full Unity 6 URP Forward+ (_CLUSTER_LIGHT_LOOP) + Forward support
                //    Covers Secondary Sky Fill directional light + Lanterns/Braziers/Crystals + Skill VFX point lights!
                half3 pointBackRim = half3(0.0h, 0.0h, 0.0h);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint dirIdx = 0u; dirIdx < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++dirIdx)
                {
                    Light addLight = GetAdditionalLight(dirIdx, IN.positionWS);
                    AccumulateSpriteAdditionalLight(addLight, N, baseN, V, specMask, edgeCurve, (half)IN.heightRatio, directCtrl, directLit, specAccum, pointBackRim);
                }
                #endif

                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, IN.positionWS);
                    AccumulateSpriteAdditionalLight(addLight, N, baseN, V, specMask, edgeCurve, (half)IN.heightRatio, directCtrl, directLit, specAccum, pointBackRim);
                LIGHT_LOOP_END
                #endif

                // 4) Vertical body light gradient:
                //    grounds boots smoothly into floor contact shadow while focusing light on head & shoulders!
                half vertGrad = (_HasNormalMap > 0.5h)
                    ? lerp(0.88h, 1.06h, (half)IN.heightRatio)
                    : 1.0h;

                // 5) Restrained directional rim catch + live local point-light back-rim (braziers/lanterns/crystals/VFX!)
                half3 rimGlow = half3(0.0h, 0.0h, 0.0h);
                half effectiveRimStrength = _RimStrength + (_BattleSpriteRimColor.a > 0.01h ? _BattleSpriteRimBoost : 0.0h);
                if (_HasNormalMap > 0.5h && effectiveRimStrength > 0.01h)
                {
                    half litSide = (_BattleSpriteRimColor.a > 0.01h)
                        ? saturate((half)mainNdotL * 0.55h + 0.45h)
                        : saturate((half)mainNdotL * 0.65h + 0.35h);
                    half rimFactor = edgeCurve * litSide * lerp(0.35h, 1.0h, (half)IN.heightRatio);
                    half3 baseRimCol = lerp(_RimColor.rgb, _BattleSpriteRimColor.rgb, saturate(_BattleSpriteRimColor.a));
                    half3 rimLightCol = lerp(baseRimCol, mainCol, _BattleSpriteRimColor.a > 0.01h ? 0.22h : 0.45h);
                    half3 rimSurface = (_BattleSpriteRimColor.a > 0.01h)
                        ? lerp(albedo, half3(0.90h, 0.90h, 0.90h), 0.36h)
                        : albedo;
                    rimGlow = rimLightCol * rimSurface * (rimFactor * effectiveRimStrength * 0.26h);
                }
                if (_BattleStageFxEnabled > 0.5h)
                {
                    half3 backRimSurface = lerp(albedo, half3(0.95h, 0.95h, 0.95h), 0.46h);
                    rimGlow += min(pointBackRim, half3(1.15h, 1.15h, 1.15h)) * backRimSurface;
                }

                half3 lit = (albedo * (indirectLit + directLit) + specAccum + rimGlow) * vertGrad + _EmissionColor.rgb;

                // Battle-only spatial depth layers (NEVER touches exploration!)
                float3 stagePos = IN.positionWS - _BattleStageOrigin.xyz;
                if (_BattleStageFxEnabled > 0.5h)
                {
                    // Layer 0 Foreground Silhouette Framing: deepen core tone on near-camera framing props (z < -4.2) while preserving bright rim!
                    if (stagePos.z < -4.2)
                    {
                        half fgDepth = (half)saturate((-4.2 - stagePos.z) / 2.2);
                        lit = lerp(lit, lit * half3(0.56h, 0.58h, 0.66h) + rimGlow * 0.35h, fgDepth * 0.72h);
                    }
                    // Subtle atmospheric horizon depth veil strictly for rear backdrop props (stagePos.z >= zStart, NEVER combatants!)
                    else if (_BattleHorizonHazeColor.a > 0.004h && stagePos.z > _BattleHorizonHazeParams.x)
                    {
                        float hz = smoothstep(_BattleHorizonHazeParams.x, _BattleHorizonHazeParams.y, stagePos.z);
                        float hy = 1.0 - smoothstep(0.0, max(_BattleHorizonHazeParams.z, 1.5), max(stagePos.y, 0.0));
                        float dimScale = max(_BattleHorizonHazeParams.w, 0.18);
                        half hazeAmt = saturate((half)(hz * hy) * _BattleHorizonHazeColor.a * 0.62h);
                        lit = lerp(lit, _BattleHorizonHazeColor.rgb * (half)dimScale, hazeAmt);
                    }
                }

                lit = MixFog(lit, IN.fogFactor);
                return half4(lit, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "OcclusionSilhouette"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            ZWrite Off
            ZTest Greater
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            // Only render silhouette when occluded by non-character geometry/props (stencil bit 0 == 0).
            // Writing bit 0 on pass also prevents multiple characters behind the same wall from double-blending ghosts.
            Stencil
            {
                Ref 1
                ReadMask 1
                WriteMask [_CharacterStencilWrite]
                Comp NotEqual
                Pass Replace
                Fail Keep
                ZFail Keep
            }

            HLSLPROGRAM
            #pragma vertex SilVert
            #pragma fragment SilFrag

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

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _SpriteAlbedoScale;
                half   _HasNormalMap;
                half   _NormalStrength;
                half   _UseUpwardNormal;
                half   _UseLightAdjustment;
                half   _Cutoff;
                half4  _ShadowTint;
                half4  _WarmHighlightTint;
                half4  _RimColor;
                half   _RimStrength;
                half   _SpecStrength;
                half   _AmbientLift;
                half4  _EmissionColor;
                half   _OcclusionSilhouette;
                half4  _SilhouetteTint;
                half   _SilhouetteSat;
            CBUFFER_END

            Varyings SilVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 SilFrag(Varyings IN) : SV_Target
            {
                if (_OcclusionSilhouette < 0.5h) discard;
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half alpha = tex.a * _BaseColor.a;
                clip(alpha - _Cutoff);

                // Resolution-adaptive 50% pixel checkerboard dither (2x2 screen px at 720p, scales crisply on 1080p/4K/mobile)
                float ditherStep = max(1.0, round(_ScreenParams.y / 360.0));
                uint2 px = uint2(floor(IN.positionCS.xy / ditherStep));
                if (((px.x + px.y) & 1u) == 1u) discard;

                // True-color muted ghost preserving character/chest palette without bright neon sticker clash
                half3 baseRgb = tex.rgb * _BaseColor.rgb;
                half luma = dot(baseRgb, half3(0.299h, 0.587h, 0.114h));
                half3 ghostRgb = lerp(luma.xxx, baseRgb, _SilhouetteSat) * _SilhouetteTint.rgb;
                return half4(ghostRgb, _SilhouetteTint.a);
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
            Cull Off

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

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
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _SpriteAlbedoScale;
                half   _HasNormalMap;
                half   _NormalStrength;
                half   _UseUpwardNormal;
                half   _UseLightAdjustment;
                half   _Cutoff;
                half4  _ShadowTint;
                half4  _WarmHighlightTint;
                half4  _RimColor;
                half   _RimStrength;
                half   _SpecStrength;
                half   _AmbientLift;
                half4  _EmissionColor;
                half   _OcclusionSilhouette;
                half4  _SilhouetteTint;
                half   _SilhouetteSat;
            CBUFFER_END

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
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a * _BaseColor.a;
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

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

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _SpriteAlbedoScale;
                half   _HasNormalMap;
                half   _NormalStrength;
                half   _UseUpwardNormal;
                half   _UseLightAdjustment;
                half   _Cutoff;
                half4  _ShadowTint;
                half4  _WarmHighlightTint;
                half4  _RimColor;
                half   _RimStrength;
                half   _SpecStrength;
                half   _AmbientLift;
                half4  _EmissionColor;
                half   _OcclusionSilhouette;
                half4  _SilhouetteTint;
                half   _SilhouetteSat;
            CBUFFER_END

            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }

            half4 DepthFrag(Varyings IN) : SV_Target
            {
                half alpha = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a * _BaseColor.a;
                clip(alpha - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
}
