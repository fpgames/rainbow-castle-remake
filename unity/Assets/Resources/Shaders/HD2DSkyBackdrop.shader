Shader "RainbowEngine/HD2DSkyBackdrop"
{
    Properties
    {
        _ZenithColor ("Zenith Sky Color (Top)", Color) = (0.14, 0.45, 0.84, 1)
        _MidColor ("Mid Sky Color", Color) = (0.34, 0.69, 0.96, 1)
        _HorizonColor ("Horizon Mist Color (Bottom)", Color) = (0.82, 0.94, 1.00, 1)
        _HaloColor ("Castle Sun Halo Color", Color) = (1.00, 0.99, 0.92, 1)
        _HaloCenter ("Halo UV Center (XY)", Vector) = (0.49, 0.62, 0, 0)
        _HaloStrength ("Halo Strength", Range(0, 1)) = 0.34
        _CirrusStrength ("Distant Cirrus Cloud Strength", Range(0, 0.5)) = 0.16
        _CirrusColor ("Distant Cirrus Color", Color) = (0.94, 0.98, 1.00, 1)
        _StormCloudStrength ("Storm Cloud Bank Strength", Range(0, 1)) = 0.0
        _StormCloudColor ("Storm Cloud Color", Color) = (0.04, 0.06, 0.16, 1)
        _LightningFlash ("Dynamic Lightning Flash", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry+1"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "SkyBackdropForward"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite On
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
            };

            CBUFFER_START(UnityPerMaterial)
                half4  _ZenithColor;
                half4  _MidColor;
                half4  _HorizonColor;
                half4  _HaloColor;
                float4 _HaloCenter;
                half   _HaloStrength;
                half   _CirrusStrength;
                half4  _CirrusColor;
                half   _StormCloudStrength;
                half4  _StormCloudColor;
                half   _LightningFlash;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // uv.y = 0 at south/bottom of sky map, uv.y = 1 at north/top of sky map.
                // Map the visible camera band around the castle (uv.y ~ 0.35..0.85) into a rich atmospheric gradient!
                half v = saturate((IN.uv.y - 0.32h) / 0.56h);
                half3 sky = v < 0.52h
                    ? lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0h, 0.52h, v))
                    : lerp(_MidColor.rgb, _ZenithColor.rgb, smoothstep(0.52h, 1.0h, v));

                // Soft distant high-altitude cirrus wisps drifting gently horizontally
                if (_CirrusStrength > 0.001h)
                {
                    float2 p1 = float2(IN.uv.x * 9.0 + _Time.y * 0.018, IN.uv.y * 16.0);
                    float2 p2 = float2(IN.uv.x * 18.0 - _Time.y * 0.010, IN.uv.y * 28.0 + 3.1);
                    float n = ValueNoise(p1) * 0.65 + ValueNoise(p2) * 0.35;
                    half wisp = smoothstep(0.56h, 0.86h, (half)n);
                    // Concentrate soft distant cloud haze in lower/mid sky band
                    half bandMask = 1.0h - smoothstep(0.55h, 0.98h, v);
                    sky = lerp(sky, _CirrusColor.rgb, wisp * _CirrusStrength * (0.35h + 0.65h * bandMask));
                }

                // Soft celestial sunlit glow halo behind the Floating Rainbow Castle
                if (_HaloStrength > 0.001h)
                {
                    float2 d = (IN.uv - _HaloCenter.xy) * float2(1.0, 1.35);
                    half dist = (half)length(d);
                    half halo = exp(-dist * dist * 42.0h);
                    sky = lerp(sky, _HaloColor.rgb, halo * _HaloStrength);
                }

                // Optional brooding storm cloud banks & lightning cleft illumination (SC102 only; 0 on SC100)
                if (_StormCloudStrength > 0.001h)
                {
                    float2 sp1 = float2(IN.uv.x * 6.5 - _Time.y * 0.055, IN.uv.y * 10.5 + 1.4);
                    float2 sp2 = float2(IN.uv.x * 13.0 - _Time.y * 0.095, IN.uv.y * 18.0 - 2.2);
                    float sn = ValueNoise(sp1) * 0.62 + ValueNoise(sp2) * 0.38;
                    half cloudBank = smoothstep(0.36h, 0.80h, (half)sn);

                    // Frame the castle with heavier thunderheads around top & sides while keeping a readable storm-eye behind the castle
                    float2 eyeD = (IN.uv - _HaloCenter.xy) * float2(1.15, 1.55);
                    half eyeClear = 1.0h - exp(-dot(eyeD, eyeD) * 20.0h);
                    half topWeight = smoothstep(0.18h, 0.92h, v) * 0.68h + 0.32h;
                    half stormMask = saturate(cloudBank * _StormCloudStrength * topWeight * (0.45h + 0.55h * eyeClear));
                    sky = lerp(sky, _StormCloudColor.rgb, stormMask);

                    // Lightning flash illuminates cloud clefts & upper sky dramatically while preserving deep storm indigo
                    if (_LightningFlash > 0.001h)
                    {
                        half cleft = smoothstep(0.50h, 0.78h, (half)sn) * (1.0h - smoothstep(0.76h, 0.92h, (half)sn));
                        half upperFocus = smoothstep(0.20h, 0.85h, v);
                        half flashGlow = _LightningFlash * (0.07h + 0.42h * cleft * (0.45h + 0.55h * upperFocus));
                        sky += half3(0.42h, 0.68h, 1.00h) * flashGlow;
                    }
                }

                return half4(sky, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
