Shader "RainbowEngine/HD2DAnimeFire"
{
    //   Mode 4 柔光晕（纯加色）
    //   Mode 7 圆形余烬 / 火星粒子
    Properties
    {
        _Mode ("Mode", Float) = 0
        _Tint ("Tint (linear)", Vector) = (1, 1, 1, 1)
        _Alpha ("Alpha", Float) = 1
        _Hdr ("Hot core HDR boost", Float) = 0.8
        _Glow ("Additive glow amount", Float) = 0.2
        _P0 ("Param 0", Vector) = (0, 0, 0, 0)
        _ZTest ("ZTest", Float) = 4
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+30"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "HD2DAnimeFire"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv         : TEXCOORD0;
                half4  color      : COLOR;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float4 _Tint;
                float _Alpha;
                float _Hdr;
                float _Glow;
                float4 _P0;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceViewDir(posWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv.xy;
                half4 vc = IN.color;
                float mode = _Mode;

                // ---------------- Mode 4: 柔光晕（纯加色） ----------------
                if (mode < 4.5)
                {
                    // _P0 = (衰减指数, 芯部增亮, 遮盖度 0..1, 0)
                    //   遮盖度 0 = 纯加色（叠在亮背景或紫色背景上会发白发粉）；
                    //   > 0 时按比例先压住背景再上色，保住橙金的饱和度
                    float2 p = uv * 2.0 - 1.0;
                    float r = length(p);
                    float g = pow(saturate(1.0 - r), max(0.2, _P0.x));
                    g += _P0.y * pow(saturate(1.0 - r), max(0.2, _P0.x) * 4.0);
                    half3 c = _Tint.rgb * vc.rgb * (g * _Alpha * vc.a);
                    return half4(c, saturate(g * _Alpha * vc.a * _P0.z));
                }
                // ---------------- Mode 7: 圆形余烬 / 火星 ----------------
                {
                    float2 p = uv * 2.0 - 1.0;
                    float r = length(p);
                    float core = smoothstep(0.42, 0.14, r);
                    float halo = pow(saturate(1.0 - r), 2.2);
                    float fade = vc.a * _Alpha;
                    half3 base = vc.rgb * _Tint.rgb;
                    half3 coreCol = lerp(base, half3(1.25, 0.95, 0.52), 0.55) * (1.0 + _Hdr * half3(1.0, 0.2, 0.05));
                    half3 c = (coreCol * core + base * (halo * _Glow)) * fade;
                    return half4(c, core * fade * 0.85);
                }
            }
            ENDHLSL
        }
    }
    FallBack Off
}
