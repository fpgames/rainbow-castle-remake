Shader "RainbowEngine/NeoPixelVfxTrail"
{
    // Sword of Convallaria inspired NeoPixel HDR additive trail & particle shader
    // (inspired by Effect/Particle_Hdr_add_soft_pixel): UV energy scroll + pixelation snap + pixel-block tail dissolve.
    Properties
    {
        [MainTexture] _BaseMap ("Energy Ribbon Texture", 2D) = "white" {}
        [HDR] [MainColor] _BaseColor ("HDR Tint", Color) = (1.5, 1.5, 1.5, 1)
        _ScrollSpeed ("UV Scroll Speed", Float) = 2.6
        _TileX ("Horizontal Tile Repeat", Float) = 1.8
        _PixelSnap ("Pixel Grid Resolution (0=Off)", Float) = 96.0
        _DissolveStrength ("Pixel Tail Dissolve", Range(0, 1)) = 0.72
        _CoreBoost ("Bright Core Boost", Range(0, 1.5)) = 0.55
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+145"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "NeoPixelVfxTrailForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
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
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                float  _ScrollSpeed;
                float  _TileX;
                float  _PixelSnap;
                half   _DissolveStrength;
                half   _CoreBoost;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;

                // Optional NeoPixel grid quantization (signature Sword of Convallaria pixel-VFX crispness!)
                float2 sampleUv = float2(uv.x * _TileX - _Time.y * _ScrollSpeed, uv.y);
                if (_PixelSnap > 1.0)
                {
                    float2 grid = float2(_PixelSnap, max(16.0, _PixelSnap * 0.28));
                    sampleUv = floor(sampleUv * grid) / grid;
                }

                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, sampleUv);

                // Pixel-block dissolve toward the fading tail (IN.color.a drops from 1 at head to 0 at tail)
                half alpha = tex.a * IN.color.a * _BaseColor.a;
                if (_DissolveStrength > 0.001h)
                {
                    float2 blockUv = floor(float2(uv.x * 44.0 - _Time.y * _ScrollSpeed * 6.0, uv.y * 12.0));
                    half n = (half)Hash21(blockUv);
                    half tailFade = saturate(IN.color.a * 1.45h);
                    half edge = smoothstep(n * _DissolveStrength, n * _DissolveStrength + 0.14h, tailFade);
                    alpha *= edge;
                }

                if (alpha <= 0.01h) discard;

                // Crisp SoC dual-tone HDR: blazing hot-white center core + vivid jewel-tinted outer silhouette
                half lum = tex.r;
                half3 tint = IN.color.rgb * _BaseColor.rgb;
                half3 core = lerp(tint, half3(1.0h, 1.0h, 1.0h) * max(tint.r, max(tint.g, tint.b)), smoothstep(0.68h, 0.96h, lum) * _CoreBoost);
                return half4(core, saturate(alpha));
            }
            ENDHLSL
        }
    }
}
