Shader "RainbowEngine/HD2DCutsceneSkySprite"
{
    Properties
    {
        _BaseMap ("Sprite Texture", 2D) = "white" {}
        _BaseColor ("Tint & Alpha", Color) = (1, 1, 1, 1)
        _SkyRemap ("Clear Sky Cloud Remap", Range(0, 1)) = 0.0
        _ShadowColor ("Cloud Shadow Color", Color) = (0.44, 0.66, 0.90, 1)
        _MidColor ("Cloud Mid Color", Color) = (0.82, 0.92, 0.99, 1)
        _HighlightColor ("Cloud Highlight Color", Color) = (0.99, 0.99, 1.0, 1)
        _GlowIntensity ("HDR Glow Multiplier", Range(0.5, 3.0)) = 1.0
        _RevealProgress ("Top-To-Bottom Reveal", Range(0, 1)) = 1.0
        _EdgeFeather ("Horizontal Soft Edge Feather", Range(0, 0.35)) = 0.0
        _PulseStrength ("Luminous Shimmer Pulse", Range(0, 0.35)) = 0.0
        _FlowSpeed ("Vertical Prismatic Flow Speed", Range(0, 2.0)) = 0.0
        _ArchReveal ("Left-To-Right Arch Reveal", Range(0, 1)) = 0.0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTestMode ("ZTest Mode", Float) = 4
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "CutsceneSkyForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTestMode]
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
                float2 localUv    : TEXCOORD1;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half   _SkyRemap;
                half4  _ShadowColor;
                half4  _MidColor;
                half4  _HighlightColor;
                half   _GlowIntensity;
                half   _RevealProgress;
                half   _EdgeFeather;
                half   _PulseStrength;
                half   _FlowSpeed;
                half   _ArchReveal;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.localUv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half alpha = tex.a * _BaseColor.a;
                if (alpha <= 0.004h) discard;

                half3 rgb = tex.rgb;

                // Optional clear-blue-sky cloud color remap: preserves painterly cloud volume
                // while lifting warm dusk/purple undertones into crisp sunlit white + azure shadows.
                if (_SkyRemap > 0.001h)
                {
                    half lum = dot(rgb, half3(0.299h, 0.587h, 0.114h));
                    half t = saturate((lum - 0.34h) / 0.62h);
                    half3 cloudCol = t < 0.55h
                        ? lerp(_ShadowColor.rgb, _MidColor.rgb, saturate(t / 0.55h))
                        : lerp(_MidColor.rgb, _HighlightColor.rgb, saturate((t - 0.55h) / 0.45h));
                    rgb = lerp(rgb, cloudCol, _SkyRemap);
                }

                // Reveal wipe: left-to-right sweeping arc for wide Rainbow Arch (_ArchReveal > 0.5), or top-to-bottom fallback
                half leadingGlow = 0.0h;
                if (_RevealProgress < 0.999h)
                {
                    half coord = _ArchReveal > 0.5h ? saturate(IN.localUv.x) : (1.0h - saturate(IN.localUv.y));
                    half edge = _RevealProgress * 1.18h;
                    half revealMask = 1.0h - smoothstep(edge - 0.18h, edge, coord);
                    alpha *= revealMask;
                    if (_ArchReveal > 0.5h)
                    {
                        leadingGlow = exp(-pow((coord - (edge - 0.09h)) / 0.06h, 2.0h)) * 0.45h * revealMask;
                    }
                }

                // Soft horizontal feathering + subtle top/bottom fade
                if (_EdgeFeather > 0.001h)
                {
                    half edgeX = min(IN.localUv.x, 1.0h - IN.localUv.x);
                    half featherX = smoothstep(0.0h, _EdgeFeather, edgeX);
                    half featherBot = smoothstep(0.0h, 0.06h, IN.localUv.y);
                    alpha *= featherX * featherBot;
                }

                // Gentle luminous shimmer pulse & cascading prismatic light-ribbons for Rainbow Arch & Fairy
                half pulse = 1.0h;
                if (_PulseStrength > 0.001h)
                {
                    half phaseCoord = _ArchReveal > 0.5h ? IN.localUv.x * 4.5h : IN.localUv.y * 5.5h;
                    half wave = sin(_Time.y * 2.6h + phaseCoord) * 0.5h + 0.5h;
                    pulse = 1.0h + (wave - 0.35h) * _PulseStrength;
                }
                if (_FlowSpeed > 0.001h)
                {
                    if (_ArchReveal > 0.5h)
                    {
                        // Ethereal cel-anime spectral shimmer gliding gracefully along the Rainbow Arch
                        half wave1 = sin(IN.localUv.x * 16.0h - _Time.y * _FlowSpeed * 2.4h) * 0.5h + 0.5h;
                        half wave2 = sin((IN.localUv.x * 9.0h + IN.localUv.y * 8.0h) - _Time.y * _FlowSpeed * 3.8h) * 0.5h + 0.5h;
                        half shimmer = pow(wave1, 2.4h) * 0.18h + pow(wave2, 3.2h) * 0.16h + leadingGlow;
                        rgb = rgb * (1.0h + shimmer) + half3(0.32h, 0.28h, 0.24h) * (shimmer * alpha);
                    }
                    else
                    {
                        // Cascading vertical cathedral light-rays & sparkling starlight bands
                        half ray1 = sin(IN.localUv.x * 34.0h + sin(IN.localUv.y * 4.0h - _Time.y * _FlowSpeed * 1.4h) * 0.8h) * 0.5h + 0.5h;
                        half ray2 = sin(IN.localUv.y * 14.0h + _Time.y * _FlowSpeed * 5.2h + IN.localUv.x * 6.0h) * 0.5h + 0.5h;
                        half shimmer = pow(ray1, 2.2h) * 0.24h + pow(ray2, 3.0h) * 0.20h;
                        rgb = rgb * (1.0h + shimmer) + half3(0.24h, 0.22h, 0.28h) * (shimmer * alpha);
                    }
                }

                rgb *= _BaseColor.rgb * _GlowIntensity * pulse;
                return half4(rgb, saturate(alpha));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
