Shader "RainbowEngine/HD2DCastleWaterfallFlow"
{
    Properties
    {
        _MaskTex ("Waterfall Flow Mask (R=FlowV, G=StreamU, B=FoamZone, A=ExactMask)", 2D) = "black" {}
        _DeepColor ("Current Shadow Color", Color) = (0.48, 0.67, 0.88, 1)
        _MidColor ("Cascade Mid Color", Color) = (0.78, 0.91, 0.99, 1)
        _FoamColor ("Sparkling Foam Color", Color) = (1.06, 1.09, 1.12, 1)
        _FlowSpeed ("Cascade Flow Speed", Range(0.2, 4.0)) = 1.45
        _Opacity ("Flow Overlay Opacity", Range(0, 1)) = 0.72
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+11"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "CastleWaterfallFlow"
            Tags { "LightMode" = "UniversalForward" }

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
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
            };

            TEXTURE2D(_MaskTex);
            SAMPLER(sampler_MaskTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _MidColor;
                half4 _FoamColor;
                half  _FlowSpeed;
                half  _Opacity;
            CBUFFER_END

            float Hash11(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 raw = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, IN.uv);

                // Exact binary/soft pixel mask lives strictly in raw.a (never dilated by Unity alphaIsTransparency!)
                half mask = raw.a;
                if (mask < 0.08h) discard;

                // Undo sRGB gamma on RGB data channels when running in Linear color space
                #if !UNITY_COLORSPACE_GAMMA
                    half3 dataLin = pow(max(raw.rgb, half3(0.0h, 0.0h, 0.0h)), half3(0.454545h, 0.454545h, 0.454545h));
                #else
                    half3 dataLin = raw.rgb;
                #endif

                float flowV = dataLin.r;    // 0 at top lip -> 1 at bottom spray tip
                float streamU = dataLin.g;  // 0..1 across stream width (right-bank anchored)
                half foamZone = dataLin.b;  // top crest + bottom mist intensity

                // Crisp NeoPixel quantization matching 30.png pixel-art density
                float uCol = floor(streamU * 10.0);
                float uColFine = floor(streamU * 16.0);
                float colPhase = Hash11(uCol + 3.17);
                float colPhaseFine = Hash11(uColFine + 17.41);

                float t = _Time.y * (float)_FlowSpeed;
                float vQuant = floor(flowV * 96.0) / 96.0;

                // Layer 1: Graceful long vertical cel current bands flowing smoothly downward (flowV - t)
                float curScroll = vQuant * 3.2 - t * 1.15 + colPhase * 6.283;
                float curWave = sin(curScroll * 6.283) * 0.5 + 0.5;
                float curStep = step(0.44, curWave);

                // Layer 2: Elongated hand-drawn vertical white foam ribbons pouring continuously down
                float foamScroll = vQuant * 3.8 - t * 1.75 + colPhaseFine * 9.42;
                float streakCell = floor(foamScroll * 1.8);
                float streakRand = Hash21(float2(uColFine, streakCell));
                float streakLocal = frac(foamScroll * 1.8);
                float longRibbon = step(0.56, streakRand) * step(0.14, streakLocal) * step(streakLocal, 0.88);

                // Layer 3: Fine rapid water glints catching sunlight along the cascade
                float sparkScroll = vQuant * 7.5 - t * 2.40 + colPhase * 13.7;
                float sparkCell = floor(sparkScroll * 1.9);
                float sparkRand = Hash21(float2(uColFine + 41.0, sparkCell));
                float sparkDot = step(0.86, sparkRand);

                // Top spilling lip frothy crest (continuous bubbling white crest where water spills over the cliff)
                float lipMask = exp(-pow(flowV / 0.11, 2.0));
                float lipWave = sin(vQuant * 34.0 - t * 9.5 + uColFine * 1.7) * 0.5 + 0.5;
                float topCrest = lipMask * step(0.36, lipWave);

                // Bottom spray dissolution: animated airy mist shreds trailing downward at the tail
                float botZone = saturate((flowV - 0.74) / 0.26);
                float mistWave = sin(vQuant * 22.0 - t * 8.2 + colPhase * 6.283) * 0.5 + 0.5;
                float botMistFoam = botZone * step(0.40, mistWave) * 0.80;

                // Natural sunlit directional shading across the cascade (cooler shaded left -> brighter sunlit right)
                float sideLight = smoothstep(0.08, 0.86, streamU);

                half3 col = lerp(_DeepColor.rgb, _MidColor.rgb, (half)saturate(0.34 + 0.40 * curStep + 0.26 * sideLight));
                half foamStrength = (half)saturate(longRibbon * 0.76 + sparkDot * 0.90 + topCrest * 0.90 + botMistFoam * 0.70);
                col = lerp(col, _FoamColor.rgb, foamStrength);
                col += _FoamColor.rgb * ((half)(sparkDot * 0.12 + topCrest * 0.08) * foamZone);

                float tailFlicker = lerp(1.0, 0.58 + 0.42 * mistWave, botZone * 0.58);
                half alpha = saturate(mask * _Opacity * (half)tailFlicker * (0.76h + 0.24h * foamStrength));

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
