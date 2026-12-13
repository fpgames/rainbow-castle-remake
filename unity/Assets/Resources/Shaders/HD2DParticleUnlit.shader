Shader "RainbowEngine/HD2DParticleUnlit"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [HDR] [MainColor] _BaseColor ("Base Color (HDR)", Color) = (1, 1, 1, 1)
        _Recolor ("Recolor from brush luminance", Range(-1,1)) = 0
        _SrcBlend ("Src Blend", Float) = 5 // SrcAlpha
        _DstBlend ("Dst Blend", Float) = 1 // One (Additive) or 10 (AlphaBlend)
        _ZTest ("ZTest", Float) = 4 // LEqual
        _Cull ("Cull", Float) = 0 // Off
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+32"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HD2DParticleUnlit"
            Tags { "LightMode" = "UniversalForward" }

            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            ZTest [_ZTest]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Recolor;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                if (_Recolor < 0)
                {
                    half3 fire = lerp(half3(0.045,0.006,0.10), half3(0.63,0.018,0.24), tex.g);
                    fire = lerp(fire, half3(1.58,0.09,0.36), smoothstep(0.26,0.84,tex.g));
                    tex.rgb = lerp(fire, half3(2.5,1.24,0.38), tex.b);
                }
                else tex.rgb = lerp(tex.rgb, max(tex.r, max(tex.g, tex.b)).xxx, _Recolor);
                half4 col = tex * _BaseColor * input.color;
                clip(col.a - 0.004h);
                return col;
            }
            ENDHLSL
        }
    }
}
