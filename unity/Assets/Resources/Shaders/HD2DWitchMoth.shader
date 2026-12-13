Shader "RainbowEngine/HD2DWitchMoth"
{
    Properties
    {
        [NoScaleOffset] _Rock ("Magma cracks", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+110" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "NightWings"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // Seconds, right burn front, remaining heat, left burn front.
            float4 _LastSpell;
            float4 _Seam;
            TEXTURE2D(_Rock);
            SAMPLER(sampler_Rock);

            struct Attributes
            {
                float3 position : POSITION;
                float4 data : TEXCOORD0;
                half4 tint : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 data : TEXCOORD0;
                half4 tint : COLOR;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.position = TransformObjectToHClip(input.position);
                o.data = input.data;
                o.tint = input.tint;
                return o;
            }

            float stroke(float x, float thickness)
            {
                return 1.0 - smoothstep(thickness, thickness + max(fwidth(x), 0.002), abs(x));
            }

            // Coordinates follow the ribs of the curved mesh, even with both wings folded.
            half4 wing(float2 p, bool hind, half sheen, half3 tint)
            {
                float u = p.x, v = p.y;
                float arc = 0.56 + 0.07 * sin(v * 5.2 + 0.31) - 0.12 * v;
                float rib = v * (hind ? 5.0 : 6.0) + 0.24*sin(u*4.3 + v*2.2);
                float cells = abs(frac(rib) - 0.5);
                float scales = sin(48*u + 12*v)*sin(58*v - 9*u);
                float edge = min(min(v,1.0-v), (1.0-u)*1.42);
                float net = stroke(cells,0.028) * smoothstep(0.08,0.52,u);
                float crescent = stroke(u - arc, 0.045) * (1.0-smoothstep(0.2,0.46,cells));
                float spots = stroke(u - 0.83 + 0.024 * cos(v*34), 0.016) * (1.0 - smoothstep(0.13,0.35,cells));
                float2 q = (p - (hind ? float2(0.61,0.56) : float2(0.68,0.28))) * float2(1.35,1);
                float eye = length(q);
                float pearl = stroke(eye - 0.099,0.012);
                float vein = stroke(v - 0.35 - 0.1*sin(u * 3.8),0.015);
                half3 velvet = half3(0.014,0.003,0.036);
                half3 amethyst = half3(0.23,0.046,0.59);
                half3 purple = lerp(velvet, amethyst, (0.12 + 0.72*sheen) * (1.0 - u * 0.72));
                purple *= (1.0 - 0.63 * net) * (1.0 + scales * 0.13);
                half trans = saturate(1.0 - abs(u - 0.43 - v*0.18) * 2.4);
                purple += trans * trans * tint * (0.09 + sheen*0.22) * (0.3 + 0.7 * smoothstep(0.08,0.26,cells));
                purple += amethyst * (crescent * 0.51 + vein * 0.56) * (0.38 + sheen);
                purple = lerp(purple, velvet, 1.0 - smoothstep(0.08,0.13,eye));
                purple += tint * (pearl * 1.17 + spots * 1.28 + stroke(eye,0.017)) * (0.4 + sheen);
                half fringe = stroke(edge - 0.028,0.015);
                purple += lerp(half3(1.06,0.35,1.76),tint,0.3) * fringe * (0.18 + 0.83 * sheen);
                half pattern = max(max(fringe, pearl), max(spots, max(vein, net*0.66h)));
                return half4(purple, pattern);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.data.xy;
                float kind = i.data.z;
                half4 c = i.tint;
                if (kind > 18.5 && kind < 20.5)
                {
                    // Signed sheen distinguishes the two living wing surfaces.
                    // The downwind side fails first. Heat travels in wing space
                    // so the scorched edge stays put when the wing folds back.
                    bool hind = kind > 19.5;
                    bool low = i.data.w < 0;
                    half4 pigment = wing(uv,hind,abs(i.data.w),c.rgb);
                    float t = _LastSpell.x;
                    // Both the moving gas source and the eroding wing use the
                    // same oblique front. The thin trailing lobe catches first.
                    float reach = low ? _LastSpell.y : _LastSpell.w;
                    float heat = _LastSpell.z;
                    float veins = saturate(pigment.a);
                    float seam = (low ? _Seam.x : _Seam.y) + _Seam.z*(0.5-uv.y) - (hind ? _Seam.w : 0);
                    float2 p = uv + float2(low ? 0.37 : 0.0, hind ? 0.73 : 0.0);
                    float rib = p.y*32 + 4.3*p.x + 1.6*sin(9*p.x);
                    // The burn map is stationary in the cloth. Flicker must
                    // never restore a hole or move a scorched vein backwards.
                    float grain = sin(p.x*30+3*sin(p.y*15))*sin(rib+2*sin(p.x*17));
                    float fray = 0.066*sin(rib) + 0.048*grain + 0.035*sin(p.y*74+p.x*47)
                        + 0.022*sin(p.y*137-p.x*98) + 0.013*sin(179*p.y+205*p.x);
                    float scar = seam-uv.x + fray + 0.058*veins;
                    float caught = smoothstep(0.003,0.105,reach);
                    float slip = 0.5+0.5*sin(56*p.y-16*t+3.6*grain);
                    float fire = heat*caught;
                    float flare = fire*(0.60+0.40*slip);
                    float core = 1-smoothstep(0.004,0.048,abs(scar));
                    float halo = 1-smoothstep(0.0,0.20,abs(scar));
                    float hot = smoothstep(-0.14,0.011,scar)*(1-smoothstep(0.0,0.095,scar));
                    // A pulse runs outwards along the ribs before they catch.
                    float pulse = 1-smoothstep(0.05,0.34,abs(uv.x-(t-9.64-(low?0:0.18))*1.42));
                    float charged = veins * heat * (pulse+0.40*halo*caught);
                    float intact = smoothstep(-0.028,0.038,scar);
                    half3 soot = half3(0.023,0.007,0.065);
                    half3 color = lerp(soot,pigment.rgb,smoothstep(0.022,0.155,scar));
                    color += half3(0.045,1.05,0.79)*charged;
                    color += flare*(half3(0.027,0.32,0.67)*halo + half3(0.030,1.06,0.51)*hot
                        + half3(0.28,1.09,0.63)*core);
                    // Leave only short, cooling ribs. The interior and the
                    // outline break up together, even when seen edge-on.
                    float silk = veins*smoothstep(-0.224,-0.05,scar)*(1-intact);
                    float ash = saturate(intact+0.54*silk+hot*0.83);
                    float live = smoothstep(0,0.19,1-reach);
                    c.rgb = lerp(pigment.rgb,color,caught);
                    c.a *= lerp(1,ash*live,caught);
                    c.a += (1-c.a)*flare*live*hot*0.87;
                }
                else if (kind > 5.5 && kind < 7.5)
                {
                    // Break up in wing space so the torn edge stays on the moving ribs.
                    float2 cell = floor(uv * float2(35,22));
                    float grain = frac(52.982 * frac(dot(cell, float2(0.06711,0.00584))));
                    float d = 1.0-uv.x + 0.21*(grain-0.5) + 0.055*sin(22*uv.y+4*uv.x)
                            + 0.04*sin(9*uv.y) - lerp(-0.21,1.21,1.0-c.a);
                    half3 base = wing(uv,kind > 6.5,i.data.w,c.rgb).rgb;
                    c.rgb = lerp(half3(1.44,0.72,2.25),base,smoothstep(0,0.105,d));
                    c.a = smoothstep(-0.015,0.038,d)*smoothstep(0.02,0.2,c.a);
                }
                else if (kind < 1.5)
                {
                    c.rgb = wing(uv,kind > 0.5,i.data.w,c.rgb).rgb;
                }
                else if (kind < 2.5)
                {
                    // Abdomen, antennae and the thread-like tail on each hindwing.
                    c.rgb *= 0.38 + 0.62 * (1.0 - abs(uv.y*2-1));
                }
                else if (kind < 3.5)
                {
                    float2 xy = 2.0 * uv - 1.0;
                    float dist = dot(xy,xy);
                    c.a *= saturate(exp2(-5.6 * dist) - 0.025) * (1.0 - smoothstep(0.78,1.0,dist));
                }
                else if (kind < 4.5)
                {
                    float y = abs(uv.y * 2.0 - 1.0);
                    c.a *= (1.0 - smoothstep(0.08,1.0,y)) * smoothstep(0.0,0.20,uv.x);
                    c.rgb *= 0.32 + 0.86 * exp2(-8*y);
                }
                else if (kind > 17.5)
                {
                    float y=uv.y*2-1;
                    float core=1-smoothstep(0.08,0.65,abs(y-0.29));
                    float edge=1-smoothstep(0.014,0.157,abs(y+0.67));
                    c.rgb=lerp(half3(0.77,0.067,0.008),c.rgb,saturate(0.71+0.57*y));
                    c.rgb+=half3(1.69,1.23,0.46)*core+half3(0.97,0.37,0.029)*edge;
                    c.a*=(1-smoothstep(0.81,1.0,abs(y)))*smoothstep(0,0.48,uv.x);
                }
                else if (kind > 15.5)
                {
                    float x=uv.x, y=uv.y*2-1;
                    float aa=clamp(fwidth(y),0.012,0.5);
                    float ridge=0.40*sin(i.data.w+2.75*x);
                    if (kind < 16.5)
                    {
                        // Swept brush edge remains attached to the curved trail.
                        float fine=sin(17*x+3*y+i.data.w);
                        float side=abs(y+0.12*fine);
                        c.a*=1-smoothstep(0.51-aa,1.0,side+0.1*fine);
                        c.rgb*=0.26+0.41*x+0.86*stroke(y-ridge,0.14);
                    }
                    else
                    {
                        float blade=smoothstep(ridge-aa,ridge+aa,y);
                        float glint=stroke(y-ridge,0.028)*smoothstep(-0.39,0.42,cos(i.data.w+5*x));
                        float cut=stroke(y+0.65-0.51*x,0.046);
                        half3 ink=half3(0.014,0.002,0.056);
                        half3 color=ink+c.rgb*(0.055+0.39*blade+0.46*cut);
                        color+=glint*(0.69*c.rgb+half3(0.32,0.31,0.47));
                        color+=c.rgb*stroke(abs(y)-0.72,0.032)*0.28;
                        c.rgb=lerp(color,ink,0.93*smoothstep(0.81-0.42*aa,0.95,abs(y)));
                    }
                }
                else if (kind > 14.5 && kind < 15.5)
                {
                    half4 lines = SAMPLE_TEXTURE2D(_Rock,sampler_Rock,uv);
                    c.rgb = lerp(half3(0.32,0.014,0.66),half3(0.15,1.67,0.48),lines.g);
                    c.a *= lines.a * smoothstep(0.02,0.25,lines.g);
                }
                else if (kind > 13.5)
                {
                    float y = uv.y*2-1;
                    float rib = stroke(y,0.059)*(1.0-smoothstep(0.3,0.6,fwidth(y)));
                    float edge = smoothstep(0.68,1.0,abs(y));
                    c.rgb *= 0.88 + 0.18*y + 0.17*uv.x + 0.19*rib;
                    c.rgb = lerp(c.rgb,half3(0.112,0.045,0.117),0.66*edge);
                }
                else if (kind > 11.5)
                {
                    // Loose scales catch light along one rounded edge as they tumble.
                    float2 p = uv*2.0-1.0;
                    p.y += 0.32*(p.x*p.x-0.5);
                    float d = length(p*float2(1.0,1.3));
                    c.a *= 1.0-smoothstep(0.38,1.0,d);
                    c.rgb *= 0.60+0.62*saturate(1.0-d-p.y*0.5);
                }
                else if (kind > 10.5)
                {
                    float2 d = abs(2*uv-1);
                    float shape = d.x + d.y;
                    float aa = clamp(fwidth(shape),0.04,0.24);
                    float edge = smoothstep(0.65-aa,0.74+aa,shape);
                    c.rgb = lerp(c.rgb * (uv.y < 0.5 ? 0.76 : 1.06),half3(0.026,0.009,0.061),0.83*edge);
                    c.a *= 1.0-smoothstep(0.95-aa,0.99+aa,shape);
                }
                else if (kind > 7.5)
                {
                    // Vary the ink with projected width. Fine stems retain a bright
                    // hairline while larger faces get a bevel and a near-black outline.
                    float x = uv.x, y = uv.y*2-1;
                    float aa = clamp(fwidth(y),0.007,0.58);
                    float rim = 1.0-abs(y);
                    float width = clamp(aa*1.45,0.082,0.31);
                    float outline = 1.0-smoothstep(width-aa*0.5,width+aa*0.5,rim);
                    float bevel = stroke(rim-width-0.064,0.029)*(1.0-smoothstep(0.14,0.42,aa));
                    float ridge = stroke(y,0.034);
                    half3 pigment = c.rgb;
                    half3 ink = half3(0.011,0.003,0.037);
                    if (kind < 8.5)
                    {
                        float rib = abs(frac(x*4.0-0.53*abs(y))-0.5);
                        float veins = (1.0-smoothstep(0.014,0.043+aa,rib))*(1.0-smoothstep(0.12,0.34,aa));
                        half3 leaf = lerp(ink,pigment,y>0 ? 0.71 : 0.28);
                        c.rgb = leaf+pigment*(0.39*veins+0.33*x+0.24*bevel);
                    }
                    else
                    {
                        float slash = 0.12*sin(x*5.1)+0.24*x;
                        float facet = smoothstep(slash-aa,slash+aa,y);
                        float cut = 1.0-smoothstep(0.0,0.042+aa,abs(y+0.50-0.47*x));
                        c.rgb = ink + pigment*(0.13+0.58*facet+0.23*cut+0.43*bevel);
                    }
                    c.rgb += (pigment*0.68 + half3(0.22,0.17,0.25))*ridge;
                    c.rgb += pigment*bevel*0.23;
                    c.rgb = lerp(c.rgb,ink,outline*0.96);
                }
                else
                {
                    float2 d = abs(uv*2-1);
                    c.a *= 1.0 - smoothstep(0.62,1.0,d.x + d.y);
                }
                clip(c.a - 0.003h);
                return c;
            }
            ENDHLSL
        }
    }
}
