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
        _SharpenStrength ("Micro Sharpen Strength", Range(0, 1)) = 0.55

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
            float _SharpenStrength;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            // 4-tap Rotated-Grid Supersampling (4x RGSS) with premultiplied-alpha weighting and
            // branchless interior-only micro-sharpening: keeps cel portraits razor-crisp at any UI scale
            // without Box mip blur, bilinear stair-stepping, or transparent-edge halo ringing.
            inline fixed4 SampleBustCrisp(float2 uv)
            {
                float2 du = ddx(uv);
                float2 dv = ddy(uv);

                float4 s0 = tex2Dbias(_MainTex, float4(uv + du *  0.375 + dv *  0.125, 0, -0.65));
                float4 s1 = tex2Dbias(_MainTex, float4(uv + du * -0.375 + dv * -0.125, 0, -0.65));
                float4 s2 = tex2Dbias(_MainTex, float4(uv + du * -0.125 + dv *  0.375, 0, -0.65));
                float4 s3 = tex2Dbias(_MainTex, float4(uv + du *  0.125 + dv * -0.375, 0, -0.65));
                float4 c0 = tex2Dbias(_MainTex, float4(uv, 0, -0.85));

                float aSum = s0.a + s1.a + s2.a + s3.a;
                float avgA = aSum * 0.25;
                float3 avgRgb = aSum > 0.0001
                    ? (s0.rgb * s0.a + s1.rgb * s1.a + s2.rgb * s2.a + s3.rgb * s3.a) / aSum
                    : c0.rgb;

                // Interior-only clamped local contrast crispness (zero ringing on alpha silhouette!)
                float minA = min(min(s0.a, s1.a), min(s2.a, s3.a));
                float interiorMask = smoothstep(0.75, 0.96, minA) * saturate(_SharpenStrength);
                float3 lo = min(min(s0.rgb, s1.rgb), min(s2.rgb, s3.rgb));
                float3 hi = max(max(s0.rgb, s1.rgb), max(s2.rgb, s3.rgb));
                float3 detail = c0.rgb - avgRgb;
                float3 sharpened = clamp(c0.rgb + detail * 0.55, lo * 0.90, min(float3(1.0, 1.0, 1.0), hi * 1.06));
                float3 finalRgb = lerp(avgRgb, sharpened, interiorMask);

                return fixed4(saturate(finalRgb), saturate(avgA));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 col = SampleBustCrisp(i.texcoord) * i.color;

                // Soft bottom feather so transparent cel bust melts seamlessly into the bottom ink veil
                float localY = saturate((i.texcoord.y - _UvMinY) / max(0.001, _UvMaxY - _UvMinY));
                float feather = _FadeFraction > 0.001 ? smoothstep(0.0, _FadeFraction, localY) : 1.0;
                col.a *= feather;

                // Optional smooth monochrome desaturation for downed heroes
                if (_Desaturate > 0.001)
                {
                    float lum = dot(col.rgb, float3(0.299, 0.587, 0.114));
                    float3 slate = float3(lum * 0.86, lum * 0.88, lum * 0.96);
                    col.rgb = lerp(col.rgb, slate, saturate(_Desaturate));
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
