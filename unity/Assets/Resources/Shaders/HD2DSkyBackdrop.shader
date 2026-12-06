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
                // Heroic camera-aligned sky canvas: map exact screen-visible uv.y band [0.31..0.69] smoothly
                // into rich Japanese anime cel sky gradient (warm sunlit horizon -> vibrant azure -> deep cobalt zenith).
                half v = saturate((IN.uv.y - 0.31h) / 0.38h);
                half3 sky = v < 0.48h
                    ? lerp(_HorizonColor.rgb, _MidColor.rgb, smoothstep(0.0h, 0.48h, v))
                    : lerp(_MidColor.rgb, _ZenithColor.rgb, smoothstep(0.48h, 1.0h, v));

                // Daytime diagonal warm-golden upper-right sunlight wash (matches sunlit castle key light)
                if (_StormCloudStrength <= 0.001h)
                {
                    float2 sunD = (IN.uv - float2(0.68, 0.65)) * float2(1.45, 1.85);
                    half sunGlow = exp(-dot(sunD, sunD) * 7.5h);
                    sky += half3(0.14h, 0.11h, 0.04h) * sunGlow;

                    // Warm sunlit cream-gold whisper along lower horizon behind cloud sea
                    half horizWarm = pow(1.0h - v, 2.6h);
                    sky = lerp(sky, half3(0.88h, 0.95h, 1.00h), horizWarm * 0.32h);
                }

                // Soft distant high-altitude anime cirrus wisps drifting gently horizontally
                if (_CirrusStrength > 0.001h)
                {
                    float2 p1 = float2(IN.uv.x * 7.5 + _Time.y * 0.014, IN.uv.y * 15.0);
                    float2 p2 = float2(IN.uv.x * 16.0 - _Time.y * 0.008, IN.uv.y * 26.0 + 3.1);
                    float n = ValueNoise(p1) * 0.65 + ValueNoise(p2) * 0.35;
                    half wisp = smoothstep(0.55h, 0.84h, (half)n);
                    half bandMask = (1.0h - smoothstep(0.62h, 0.98h, v)) * smoothstep(0.05h, 0.28h, v);
                    sky = lerp(sky, _CirrusColor.rgb, wisp * _CirrusStrength * (0.30h + 0.70h * bandMask));
                }

                // Soft celestial sunlit glow halo centered directly behind the Floating Rainbow Castle
                if (_HaloStrength > 0.001h)
                {
                    float2 d = (IN.uv - _HaloCenter.xy) * float2(1.10, 1.30);
                    half dist = (half)length(d);
                    half halo = exp(-dist * dist * 24.0h);
                    sky = lerp(sky, _HaloColor.rgb, halo * _HaloStrength);
                }

                // Optional brooding storm cloud banks & lightning cleft illumination (SC102 only; 0 on SC100)
                if (_StormCloudStrength > 0.001h)
                {
                    float2 sp1 = float2(IN.uv.x * 6.0 - _Time.y * 0.048, IN.uv.y * 10.0 + 1.4);
                    float2 sp2 = float2(IN.uv.x * 12.5 - _Time.y * 0.085, IN.uv.y * 18.0 - 2.2);
                    float sn = ValueNoise(sp1) * 0.62 + ValueNoise(sp2) * 0.38;
                    half cloudBank = smoothstep(0.34h, 0.78h, (half)sn);

                    // Frame the castle with heavier thunderheads around top & sides while keeping a readable storm-eye behind the castle
                    float2 eyeD = (IN.uv - _HaloCenter.xy) * float2(1.20, 1.45);
                    half eyeClear = 1.0h - exp(-dot(eyeD, eyeD) * 18.0h);
                    half topWeight = smoothstep(0.16h, 0.90h, v) * 0.68h + 0.32h;
                    half stormMask = saturate(cloudBank * _StormCloudStrength * topWeight * (0.42h + 0.58h * eyeClear));
                    sky = lerp(sky, _StormCloudColor.rgb, stormMask);

                    // Lightning flash illuminates cloud clefts & upper sky dramatically while preserving deep storm indigo
                    if (_LightningFlash > 0.001h)
                    {
                        half cleft = smoothstep(0.48h, 0.76h, (half)sn) * (1.0h - smoothstep(0.74h, 0.90h, (half)sn));
                        half upperFocus = smoothstep(0.18h, 0.86h, v);
                        half flashGlow = _LightningFlash * (0.08h + 0.48h * cleft * (0.45h + 0.55h * upperFocus));
                        sky += half3(0.48h, 0.72h, 1.00h) * flashGlow;
                    }
                }

                return half4(sky, 1.0h);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
