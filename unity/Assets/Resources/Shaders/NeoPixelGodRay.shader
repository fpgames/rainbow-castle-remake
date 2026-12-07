Shader "RainbowEngine/NeoPixelGodRay"
{
    Properties
    {
        [HDR] _BaseColor ("Beam Color", Color) = (1.0, 0.92, 0.72, 0.09)
        _ShimmerSpeed ("Atmospheric Drift Speed", Float) = 0.28
        _Softness ("Edge Softness", Range(1.5, 5.0)) = 2.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "GodRayBeam"
            Tags { "LightMode" = "UniversalForward" }

            ZWrite Off
            Cull Off
            // Screen Blend (src + dst * (1 - src)): softly illuminates dark shadows with velvety Tyndall air,
            // while AUTOMATICALLY attenuating over bright floors/characters so beams NEVER glare or wash out white!
            Blend OneMinusDstColor One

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
                float  worldPhase : TEXCOORD1;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half  _ShimmerSpeed;
                half  _Softness;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                // Deterministic per-beam phase so multiple shafts gently breathe in and out asynchronously
                OUT.worldPhase = posWS.x * 0.31 + posWS.z * 0.19;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Ultra-soft Gaussian cross-section (zero sharp stripe artifacts!)
                float xBell = pow(saturate(sin(IN.uv.x * 3.14159265)), max((float)_Softness, 2.0));

                // Long silky top-to-bottom feathering: bright near upper source, dissolving gracefully toward floor
                float yFade = smoothstep(0.0, 0.36, IN.uv.y) * smoothstep(1.0, 0.16, IN.uv.y);

                float t = _Time.y * (float)_ShimmerSpeed;

                // Ethereal slow atmospheric breathing + multi-strand sunbeam filaments (reads like real air shafts!)
                float breathe = 0.68 + 0.32 * sin(t * 0.78 + IN.worldPhase);
                float strands = 0.74 + 0.26 * sin(IN.uv.x * 16.5 + IN.worldPhase * 2.4 + t * 0.18)
                                            * cos(IN.uv.x * 7.2 - IN.uv.y * 1.4 - t * 0.24);
                float wisp = 0.86 + 0.14 * sin(IN.uv.x * 4.8 + IN.uv.y * 2.2 - t * 0.65 + IN.worldPhase * 0.5);

                float mask = saturate(xBell * yFade * breathe * strands * wisp);
                // Premultiply RGB by softly capped alpha for Screen blend (never blows out into harsh white glare!)
                half strength = min(_BaseColor.a * (half)mask, 0.38h);
                half3 premulRgb = _BaseColor.rgb * strength;
                return half4(premulRgb, strength);
            }
            ENDHLSL
        }
    }
}
