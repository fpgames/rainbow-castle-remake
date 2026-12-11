Shader "RainbowEngine/OctopathVfxScroll"
{
    Properties
    {
        [HDR] _CoreColor ("Core HDR Color", Color) = (4.0, 3.6, 2.4, 1)
        [HDR] _MainColor ("Main HDR Color", Color) = (2.6, 1.0, 0.25, 1)
        [HDR] _RimColor ("Rim Color", Color) = (0.85, 0.15, 0.05, 1)
        _NoiseScale ("Noise Scale (XY) & Twist (Z)", Vector) = (4.0, 2.5, 0.35, 0)
        _ScrollSpeed ("Scroll Speed (XY Layer1, ZW Layer2)", Vector) = (0.35, -2.2, -0.55, -1.4)
        _Dissolve ("Dissolve (0=Full, 1=Gone)", Range(0, 1.2)) = 0.0
        _FresnelPower ("Fresnel Power (0=Off)", Float) = 1.6
        _FresnelInvert ("Fresnel Invert (0=RimGlow, 1=CoreGlow)", Float) = 0.0
        _EdgeFade ("UV Edge Softness (X=VBot, Y=VTop, Z=UEdge, W=Intensity)", Vector) = (0.14, 0.25, 0.0, 1.0)
        _PixelGrid ("HD-2D Pixel Grain Grid (0=Smooth)", Float) = 44.0
        _CelBands ("Stepped Cel Color Bands", Float) = 4.0
        _SrcBlend ("Src Blend", Float) = 5 // SrcAlpha
        _DstBlend ("Dst Blend", Float) = 1 // One (Additive)
        _ZTest ("ZTest", Float) = 4 // LEqual
        _Cull ("Cull", Float) = 0 // Off
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "OctopathVolumetric"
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
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                half4 color : COLOR;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _MainColor;
                half4 _RimColor;
                float4 _NoiseScale;
                float4 _ScrollSpeed;
                float _Dissolve;
                float _FresnelPower;
                float _FresnelInvert;
                float4 _EdgeFade;
                float _PixelGrid;
                float _CelBands;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm3(float2 p)
            {
                float v = 0.0;
                float amp = 0.55;
                v += amp * vnoise(p); p = p * 2.04 + float2(17.1, 9.7); amp *= 0.5;
                v += amp * vnoise(p); p = p * 2.03 + float2(-11.3, 21.5); amp *= 0.5;
                v += amp * vnoise(p);
                return v;
            }

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = posInputs.positionCS;
                o.uv = input.uv;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.viewDirWS = GetWorldSpaceNormalizeViewDir(posInputs.positionWS);
                o.color = input.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float2 baseUv = i.uv;
                baseUv.x += baseUv.y * _NoiseScale.z;

                // Subtle HD-2D pixel-grid quantization blends crisp pixel-art grain into silky 60fps 3D motion
                float2 effUv = baseUv;
                if (_PixelGrid > 2.0)
                {
                    float2 qUv = floor(baseUv * _PixelGrid) / _PixelGrid;
                    effUv = lerp(baseUv, qUv, 0.68);
                }

                float2 uv1 = effUv * _NoiseScale.xy + _ScrollSpeed.xy * t;
                float2 uv2 = effUv * (_NoiseScale.xy * 1.65) + _ScrollSpeed.zw * t;

                float n1 = fbm3(uv1);
                float n2 = fbm3(uv2 + float2(n1 * 0.65, -n1 * 0.45));
                // Sculpted high-contrast carving so flames, god-rays, and energy rings show crisp pixel-cel gaps instead of flat solid tubes
                float energy = saturate((n1 * 0.58 + n2 * 0.54 - 0.18) * 1.62);

                // Smooth UV vertical/horizontal edge fade to prevent polygon seams
                float vFade = smoothstep(0.0, max(0.001, _EdgeFade.x), i.uv.y)
                            * smoothstep(0.0, max(0.001, _EdgeFade.y), 1.0 - i.uv.y);
                float uFade = _EdgeFade.z > 0.001
                    ? smoothstep(0.0, _EdgeFade.z, i.uv.x) * smoothstep(0.0, _EdgeFade.z, 1.0 - i.uv.x)
                    : 1.0;

                // Volumetric Fresnel modulation
                float fres = 1.0;
                if (_FresnelPower > 0.01)
                {
                    float ndotv = abs(dot(normalize(i.normalWS), normalize(i.viewDirWS)));
                    float rim = pow(saturate(1.0 - ndotv), _FresnelPower);
                    float core = pow(saturate(ndotv), _FresnelPower);
                    fres = lerp(lerp(0.24, 1.25, rim), lerp(0.14, 1.18, core), saturate(_FresnelInvert));
                }

                float field = energy * vFade * uFade * fres;
                // Crisper FF/Octopath cutout edge (less muddy smooth fog!)
                float mask = smoothstep(_Dissolve, _Dissolve + 0.17, field);
                if (mask <= 0.003) discard;

                // Spread color heat cleanly across full dynamic range so rich Rim -> Main elemental hues dominate,
                // reserving CoreColor highlights strictly for the hottest top crests (zero ACES white-out!)
                float rawHeat = saturate((field - _Dissolve) * 1.22);
                float bands = max(2.0, _CelBands);
                float heat = lerp(rawHeat, floor(rawHeat * bands + 0.35) / bands, 0.62);

                half3 col = lerp(_RimColor.rgb, _MainColor.rgb, smoothstep(0.05, 0.56, heat));
                col = lerp(col, _CoreColor.rgb, smoothstep(0.70, 0.96, heat));

                float intensity = _EdgeFade.w * i.color.a;
                half alpha = saturate(mask * intensity);
                return half4(col * i.color.rgb * intensity, alpha);
            }
            ENDHLSL
        }
    }
}
