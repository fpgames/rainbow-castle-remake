Shader "RainbowEngine/HD2DCastleWaterfallFlow"
{
    Properties
    {
        _MaskTex ("Waterfall Flow Mask (R=FlowV, G=StreamU, B=FoamZone, A=ExactMask)", 2D) = "black" {}
        _DeepColor ("Current Shadow Color", Color) = (0.48, 0.67, 0.88, 1)
        _MidColor ("Cascade Mid Color", Color) = (0.78, 0.91, 0.99, 1)
        _FoamColor ("Sparkling Foam Color", Color) = (1.06, 1.09, 1.12, 1)
        _FlowSpeed ("Cascade Flow Speed", Range(0.1, 2.0)) = 0.36
        _Opacity ("Flow Overlay Opacity", Range(0, 1)) = 0.70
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

                // Monumental colossal-scale slow waterfall (~3s transit from cliff lip to misty tail, zero frantic strobe!)
                float uCol = floor(streamU * 10.0);
                float uColFine = floor(streamU * 15.0);
                float colPhase = Hash11(uCol + 3.17);
                float colPhaseFine = Hash11(uColFine + 17.41);

                // Smooth continuous vertical glide at 60fps while preserving crisp vertical cel stream columns
                float t = _Time.y * (float)_FlowSpeed;

                // Layer 1: Weighty slow-moving deep cel current bands descending gracefully
                float curWave = sin((flowV * 2.4 - t * 0.85 + colPhase) * 6.28318) * 0.5 + 0.5;
                float curStep = smoothstep(0.32, 0.68, curWave);

                // Layer 2: Long, silky, continuous vertical foam ribbons gliding smoothly downward
                float ribA = sin((flowV * 3.1 - t * 1.15 + colPhaseFine * 2.3) * 6.28318) * 0.5 + 0.5;
                float ribB = sin((flowV * 1.7 - t * 0.72 + colPhase * 3.7) * 6.28318) * 0.5 + 0.5;
                float longRibbon = smoothstep(0.60, 0.86, ribA * 0.62 + ribB * 0.38);

                // Layer 3: Gentle sunlit water glints drifting calmly downward
                float glintWave = sin((flowV * 5.2 - t * 1.55 + colPhaseFine * 5.1) * 6.28318) * 0.5 + 0.5;
                float softGlint = smoothstep(0.84, 0.97, glintWave) * smoothstep(0.35, 0.80, ribA);

                // Top spilling lip frothy crest (calm breathing froth where water spills over the stone arch)
                float lipMask = exp(-pow(flowV / 0.11, 2.0));
                float lipWave = sin((flowV * 4.5 - t * 1.60 + colPhaseFine) * 6.28318) * 0.5 + 0.5;
                float topCrest = lipMask * smoothstep(0.28, 0.74, lipWave);

                // Bottom spray dissolution: unhurried airy mist slowly unspooling off the tail
                float botZone = saturate((flowV - 0.72) / 0.28);
                float mistWave = sin((flowV * 3.0 - t * 1.10 + colPhase) * 6.28318) * 0.5 + 0.5;
                float botMistFoam = botZone * smoothstep(0.35, 0.80, mistWave) * 0.65;

                // Natural sunlit directional shading across the cascade (cooler shaded left -> brighter sunlit right)
                float sideLight = smoothstep(0.08, 0.86, streamU);

                half3 col = lerp(_DeepColor.rgb, _MidColor.rgb, (half)saturate(0.34 + 0.40 * curStep + 0.26 * sideLight));
                half foamStrength = (half)saturate(longRibbon * 0.72 + softGlint * 0.82 + topCrest * 0.85 + botMistFoam * 0.58);
                col = lerp(col, _FoamColor.rgb, foamStrength);
                col += _FoamColor.rgb * ((half)(softGlint * 0.10 + topCrest * 0.06) * foamZone);

                float tailFlicker = lerp(1.0, 0.68 + 0.32 * mistWave, botZone * 0.48);
                half alpha = saturate(mask * _Opacity * (half)tailFlicker * (0.72h + 0.28h * foamStrength));

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
