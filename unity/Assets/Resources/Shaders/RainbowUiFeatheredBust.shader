Shader "UI/RainbowFeatheredBust"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _UvMinY ("UV Bottom Y", Float) = 0.14
        _UvMaxY ("UV Top Y", Float) = 0.98
        _FadeFraction ("Bottom Fade Fraction", Range(0, 0.6)) = 0.32
        _Desaturate ("Desaturate", Range(0, 1)) = 0.0

        _OutlineStrength ("Active Outline Strength", Range(0, 1.5)) = 0.0
        _OutlineColorTop ("Outline Crown Color", Color) = (1.00, 0.96, 0.78, 1.0)
        _OutlineColorBot ("Outline Base Color", Color) = (0.95, 0.72, 0.28, 1.0)
        _OutlineRadius ("Outline UV Radius", Range(0.0, 0.04)) = 0.0125
        _GlowRadius ("Outer Glow UV Radius", Range(0.0, 0.06)) = 0.026

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _ClipRect;
            float _UvMinY;
            float _UvMaxY;
            float _FadeFraction;
            float _Desaturate;
            float _OutlineStrength;
            fixed4 _OutlineColorTop;
            fixed4 _OutlineColorBot;
            float _OutlineRadius;
            float _GlowRadius;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            inline fixed4 SampleBustClamped(float2 uv)
            {
                if (uv.x < 0.001 || uv.x > 0.999 || uv.y < 0.001 || uv.y > 0.999)
                    return fixed4(0, 0, 0, 0);
                return tex2D(_MainTex, uv);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 col = SampleBustClamped(i.texcoord) * i.color;

                // Soft bottom feather so transparent cel bust melts seamlessly into the bottom ink veil
                float localY = saturate((i.texcoord.y - _UvMinY) / max(0.001, _UvMaxY - _UvMinY));
                float feather = _FadeFraction > 0.001 ? smoothstep(0.0, _FadeFraction, localY) : 1.0;

                // Optional smooth monochrome desaturation for downed heroes
                if (_Desaturate > 0.001)
                {
                    float lum = dot(col.rgb, float3(0.299, 0.587, 0.114));
                    float3 slate = float3(lum * 0.86, lum * 0.88, lum * 0.96);
                    col.rgb = lerp(col.rgb, slate, saturate(_Desaturate));
                }

                // Artistic multi-layer champagne-gold silhouette outline + outer bloom + subtle inner rim kiss (Active Hero!)
                if (_OutlineStrength > 0.001)
                {
                    float maxCore = 0.0;
                    float sumHalo = 0.0;
                    float minInner = 1.0;

                    static const float2 dirs[16] = {
                        float2( 1.0000,  0.0000), float2( 0.9239,  0.3827), float2( 0.7071,  0.7071), float2( 0.3827,  0.9239),
                        float2( 0.0000,  1.0000), float2(-0.3827,  0.9239), float2(-0.7071,  0.7071), float2(-0.9239,  0.3827),
                        float2(-1.0000,  0.0000), float2(-0.9239, -0.3827), float2(-0.7071, -0.7071), float2(-0.3827, -0.9239),
                        float2( 0.0000, -1.0000), float2( 0.3827, -0.9239), float2( 0.7071, -0.7071), float2( 0.9239, -0.3827)
                    };

                    UNITY_UNROLL
                    for (int k = 0; k < 16; k++)
                    {
                        float aCore = SampleBustClamped(i.texcoord + dirs[k] * _OutlineRadius).a;
                        maxCore = max(maxCore, aCore);
                        float aHalo = SampleBustClamped(i.texcoord + dirs[k] * _GlowRadius).a;
                        sumHalo += aHalo;
                    }

                    // 4-tap inner erosion for delicate interior rim-light kiss along hair & shoulders
                    float innerR = _OutlineRadius * 0.65;
                    minInner = min(minInner, SampleBustClamped(i.texcoord + float2( innerR, 0)).a);
                    minInner = min(minInner, SampleBustClamped(i.texcoord + float2(-innerR, 0)).a);
                    minInner = min(minInner, SampleBustClamped(i.texcoord + float2(0,  innerR)).a);
                    minInner = min(minInner, SampleBustClamped(i.texcoord + float2(0, -innerR)).a);

                    float coreLine = smoothstep(0.18, 0.72, maxCore);
                    float softHalo = saturate((sumHalo / 16.0) * 2.15);
                    float outlineFeather = smoothstep(0.05, _FadeFraction + 0.14, localY);
                    float shimmer = 0.92 + 0.08 * sin(_Time.y * 2.8 + localY * 4.8);

                    fixed3 rimCol = lerp(_OutlineColorBot.rgb, _OutlineColorTop.rgb, smoothstep(0.15, 0.92, localY));
                    fixed3 haloCol = _OutlineColorBot.rgb * 1.05;

                    // Subtle interior golden rim-light kiss so cel hair/shoulders fuse organically into the glowing outline
                    float innerRimMask = saturate(col.a * (1.0 - smoothstep(0.25, 0.85, minInner))) * outlineFeather * saturate(_OutlineStrength);
                    col.rgb = lerp(col.rgb, rimCol * 1.08, innerRimMask * 0.42);

                    // Composite sprite cleanly over crisp inner gold contour + soft outer golden aura
                    float outAlpha = saturate(max(coreLine * 0.96, softHalo * 0.48) * outlineFeather * saturate(_OutlineStrength));
                    fixed3 outRgb = lerp(haloCol, rimCol * shimmer, smoothstep(0.15, 0.85, coreLine));

                    float spriteA = saturate(col.a * feather);
                    float finalA = spriteA + outAlpha * (1.0 - spriteA);
                    fixed3 finalRgb = (col.rgb * spriteA + outRgb * (outAlpha * (1.0 - spriteA))) / max(finalA, 0.0001);
                    col = fixed4(finalRgb, finalA);
                }
                else
                {
                    col.a *= feather;
                }

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif

                clip(col.a - 0.002);
                return col;
            }
            ENDCG
        }
    }
}
