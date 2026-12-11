Shader "RainbowEngine/HD2DVolumetricBeam"
{
    Properties
    {
        [HDR] _MainColor ("Beam Primary HDR Color", Color) = (1.6, 1.35, 0.85, 1)
        [HDR] _CoreColor ("Beam Core HDR Color", Color) = (2.8, 2.6, 2.2, 1)
        _PrismSpread ("Prismatic 7-Spectrum Flow (0=Off, 1=Rainbow)", Range(0, 1)) = 0.0
        _PrismPhase ("Prism Phase Offset", Float) = 0.0
        _FresnelPower ("Edge Softness Fresnel", Range(0.5, 4.5)) = 1.85
        _ScrollSpeed ("Vertical Flow Speed", Float) = -1.6
        _StrandDensity ("Silk Light Strands", Float) = 7.5
        _SoftDepthFade ("Ground Contact Soft Fade", Range(0.05, 2.5)) = 0.65
        _Intensity ("Master Intensity", Range(0, 2.5)) = 1.0
        _GodRayBloom ("Cathedral Heavenly God-Ray Mode (0=Beam, 1=GodRay)", Range(0, 1)) = 0.0
        _PixelGrid ("Subtle HD-2D Grain (0=Smooth)", Float) = 0.0
        _ZTest ("ZTest", Float) = 4
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+26"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HD2DVolumetricBeam"
            Tags { "LightMode" = "UniversalForward" }

            // Soft additive blend with controlled HDR output -> luminous volumetric light without harsh whiteout
            Blend SrcAlpha One
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                float eyeDepth : TEXCOORD4;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _MainColor;
                half4 _CoreColor;
                float _PrismSpread;
                float _PrismPhase;
                float _FresnelPower;
                float _ScrollSpeed;
                float _StrandDensity;
                float _SoftDepthFade;
                float _Intensity;
                float _GodRayBloom;
                float _PixelGrid;
            CBUFFER_END

            half3 SpectrumRGB(float h)
            {
                // Smooth cathedral-glass 7-color spectral ramp (pure high-chroma hues!)
                float3 k = abs(frac(h + float3(1.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0);
                float3 rgb = saturate(k - 1.0);
                // Enrich saturation and warm gold balance
                return (half3)(rgb * rgb * (3.0 - 2.0 * rgb));
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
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

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = posInputs.positionCS;
                o.uv = input.uv;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.eyeDepth = -TransformWorldToView(posInputs.positionWS).z;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = _PixelGrid > 4.0 ? lerp(i.uv, floor(i.uv * _PixelGrid) / _PixelGrid, 0.42) : i.uv;
                float t = _Time.y;

                // Soft volumetric cylinder silhouette falloff (zero hard polygon edges!)
                float ndotv = abs(dot(normalize(i.normalWS), normalize(i.viewDirWS)));
                float volMask = pow(saturate(ndotv), _FresnelPower);

                // Vertical soft fade (standard beam vs divine cathedral top-to-bottom god-ray falloff)
                float vFadeStd = smoothstep(0.0, 0.22, i.uv.y) * smoothstep(1.0, 0.14, i.uv.y);
                // God-Ray mode: bright heavenly top entry pouring down into airy silky mist & soft seamless floor-kiss!
                float vFadeGod = smoothstep(0.0, 0.24, i.uv.y) * lerp(0.45, 1.55, pow(saturate(i.uv.y), 1.35)) * smoothstep(1.0, 0.88, i.uv.y);
                float vFade = lerp(vFadeStd, vFadeGod, _GodRayBloom);

                // Crisp sculpted cathedral light filaments (delicate Tyndall sunbeam striations in GodRay mode!)
                float n1 = vnoise(float2(uv.x * _StrandDensity, uv.y * 2.4 + t * _ScrollSpeed));
                float n2 = vnoise(float2(uv.x * (_StrandDensity * 2.4) + 3.7, uv.y * 4.2 + t * (_ScrollSpeed * 1.65)));
                float fineRay = pow(saturate(sin(uv.x * 28.0 + n1 * 2.8) * 0.5 + 0.5), 2.4);
                float godFilaments = pow(saturate(sin(uv.x * 48.0 + n1 * 2.2) * 0.5 + 0.5), 3.2) * 0.72
                                   + pow(saturate(sin(uv.x * 86.0 - t * 0.9 + n2 * 2.0) * 0.5 + 0.5), 4.0) * 0.45;
                float strandsStd = 0.24 + 0.76 * saturate(fineRay * 0.65 + n2 * 0.55);
                float strandsGod = 0.16 + 0.84 * saturate(godFilaments + n2 * 0.34);
                float strands = lerp(strandsStd, strandsGod, _GodRayBloom);
                float coreRibbon = pow(saturate(ndotv), _FresnelPower * 2.6) * (0.55 + 0.65 * lerp(fineRay, godFilaments, _GodRayBloom));

                // Depth-buffer soft particle fade so beams melt organically into 3D floor & props
                float2 screenUV = i.screenPos.xy / max(i.screenPos.w, 1e-5);
                float rawSceneDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float depthDiff = sceneEyeDepth - i.eyeDepth;
                float softFade = saturate(depthDiff / max(0.05, _SoftDepthFade));
                // Keep subtle floor-kiss luminance near contact
                softFade = lerp(0.35, 1.0, softFade);

                float mask = saturate(volMask * vFade * strands * softFade);
                if (mask <= 0.003) discard;

                half3 baseHue = _MainColor.rgb;
                if (_PrismSpread > 0.01)
                {
                    float hue = frac(i.uv.x * 1.35 + i.uv.y * 0.22 + _PrismPhase - t * 0.28 + n1 * 0.12);
                    half3 prism = SpectrumRGB(hue) * 1.65h;
                    baseHue = lerp(baseHue, prism, (half)_PrismSpread);
                }

                half3 col = lerp(baseHue, _CoreColor.rgb, (half)saturate(coreRibbon * 0.72));
                half alpha = saturate((half)(mask * _Intensity));
                return half4(col * (half)_Intensity, alpha);
            }
            ENDHLSL
        }
    }
}
