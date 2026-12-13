Shader "RainbowEngine/HD2DBossRibbonVfx"
{
    // Issue #51 Pure Real-Time 3D Boss Cinema VFX Shader (Zero Whole-Spell Cutouts!).
    // Premultiplied Alpha (Blend One OneMinusSrcAlpha) supporting multiple real-time 3D geometry modes:
    //   Mode 0: Scrolling 3D Hand-Painted Anime Ribbon / Tornado Vortex (seamless brush texture, chroma-safe occlusion & Bloom)
    //   Mode 1: 3D Rotating Top-Down Hand-Painted Arcane Floor / Palm Ring (radial reveal, breathing glow, edge dissolve)
    //   Mode 2: 3D Angled Volumetric Diagonal Dawn Sunbeam Shaft (scrolling Tyndall light filaments, soft floor-kiss)
    //   Mode 3: 3D Piercing Chest Fissure Light Lance (razor-sharp tapered optical blade with rapid internal pulse)
    // Driven by explicit _CustomTime so 0.18x slow-mo flows smoothly while scaled time freezes!
    Properties
    {
        _MainTex ("Brush / Ring Texture", 2D) = "white" {}
        _Seal ("Glow, core radius, warm line, flare", Vector) = (0.08,0.35,0,0)
        _Mode ("Mode (0=Ribbon/Vortex, 1=Ring, 2=GodRay, 3=Lance)", Float) = 0
        _Tint ("Primary Tint (Linear)", Color) = (1, 1, 1, 1)
        _AccentColor ("Secondary / Edge Color", Color) = (0.32, 1.15, 0.72, 1)
        _CoreColor ("Hot Core Color", Color) = (1.15, 0.85, 1.35, 1)
        _BloomTint ("Selective HDR Bloom Tint", Color) = (1.0, 0.50, 1.25, 1)
        _CustomTime ("Driver Time (Unscaled or Scaled)", Float) = 0
        _Alpha ("Master Alpha", Float) = 1.0
        _Occl ("Background Occlusion (0=Additive, 1=OpaqueBody)", Range(0, 1)) = 0.55
        _Gain ("Brightness Gain", Float) = 1.15
        _Bloom ("Selective Bloom Boost", Float) = 0.35
        _Scroll ("UV ScaleX, ScaleY, SpeedX, SpeedY", Vector) = (1, 1, 0, 0)
        _Fade ("HeadFade, TailFade, Dissolve, PulseSpeed", Vector) = (0.12, 0.22, 0.0, 4.0)
        _Extra ("Gamma, TwistAmp, RevealProg, Seed", Vector) = (0.85, 0.0, 1.0, 0.0)
        _ZTest ("ZTest", Float) = 4
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 0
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
            Name "HD2DBossRibbonVfx"
            Tags { "LightMode" = "UniversalForward" }

            Blend One OneMinusSrcAlpha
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
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                float3 normalWS   : TEXCOORD1;
                float3 viewDirWS  : TEXCOORD2;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Seal;
                float  _Mode;
                float4 _Tint;
                float4 _AccentColor;
                float4 _CoreColor;
                float4 _BloomTint;
                float  _CustomTime;
                float  _Alpha;
                float  _Occl;
                float  _Gain;
                float  _Bloom;
                float4 _Scroll;
                float4 _Fade;
                float4 _Extra;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(hash21(i), hash21(i + float2(1.0, 0.0)), u.x),
                    lerp(hash21(i + float2(0.0, 1.0)), hash21(i + float2(1.0, 1.0)), u.x),
                    u.y);
            }

            float fbm(float2 p)
            {
                float v = vnoise(p) * 0.56;
                v += vnoise(p * 2.05 + 11.3) * 0.29;
                v += vnoise(p * 4.10 + 23.7) * 0.15;
                return v;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                // Foreshorten the two outer arcs independently of the body.
                // The combat camera is shallow, so lift the far edges and let
                // the approaching arc sweep down past the near side of the shell.
                if (_Mode > 9.5 && _Mode < 10.5)
                {
                    float3 radial = TransformObjectToWorldNormal(IN.normalOS);
                    float side = dot(radial, GetWorldSpaceNormalizeViewDir(posWS));
                    posWS.y -= (0.34 + 0.055*sin(_CustomTime*5.0)) * side;
                    posWS.y += (IN.uv.y-0.5) * -0.056 * sin(IN.uv.x*PI);
                }
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(posWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = _CustomTime;
                float seed = _Extra.w;
                float mode = _Mode;
                float2 uv = IN.uv;

                // The witch's wind follows the ridges of the mesh. Only the near
                // shell paints highlights, so the far wall cannot cross them.
                if (mode > 8.5 && mode < 9.5)
                {
                    float h = uv.y;
                    float a = uv.x*TWO_PI;
                    float face = dot(normalize(IN.normalWS), normalize(IN.viewDirWS));
                    float front = smoothstep(0.015,0.35,face);
                    // Keep the paint locked to the ridges as they turn. The
                    // incidence and reflections below are in world space.
                    float3 n = normalize(IN.normalWS);
                    float3 v = normalize(IN.viewDirWS);
                    float pitch = h*(8.8-2.64*h);
                    float flow = a - pitch*TWO_PI/3 + seed;
                    float bend = 0.047*sin(2*flow+13*h+1.8*t) + 0.019*cos(5*flow-9*h-2*t);
                    float phase = 3*uv.x - pitch + bend;
                    float d = frac(phase+0.5)-0.5;
                    float width = 0.377 + 0.063*sin(flow*2.0+11*h) + 0.039*sin(5*flow+22*h);
                    float aa = clamp(fwidth(phase),0.004,0.043);
                    float edge = 1-smoothstep(width-aa,width+aa,abs(d));
                    float quill = abs(d+width+0.045+0.03*sin(flow*4));
                    edge = max(edge,(1-smoothstep(0.004,0.026+aa,quill))*smoothstep(0.0,0.44,sin(flow*2.0)));

                    // A curled upper lip catches the cool sky. Its underside
                    // catches violet reflected from the impact on the ground.
                    float3 key = normalize(float3(-0.47,0.63,-0.71));
                    float3 tangent = normalize(float3(-n.z,0,n.x));
                    float slope = sin((d+0.046)*TWO_PI);
                    float3 normal = normalize(n+tangent*slope*0.34-float3(0,slope*1.14,0));
                    float lit = saturate(dot(normal,key));
                    float spec = saturate(dot(normal,normalize(v+key)));
                    float wrap = smoothstep(-0.2,0.48,face);
                    float rim = 1-smoothstep(0.15,0.35,abs(d));
                    float wake = 0.5+0.5*sin(flow*3+33*h-2.8*t);
                    float3 pigment = float3(0.009,0.0035,0.027)
                         + rim*float3(0.041,0.009,0.086)*(0.44+lit);
                    pigment += float3(0.16,0.027,0.31)*rim*saturate(-normal.y)*exp2(-4*h);
                    float2 coords = float2(2*uv.x+0.48*t,phase+0.051*sin(flow*2));
                    float3 ink = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,coords).rgb;
                    float vein = d+0.109+0.04*cos(4*flow+12*h)-0.015*sin(9*flow-8*h);
                    float crest = 1-smoothstep(0.008,0.15+0.058*wake,abs(vein));
                    float gleam = pow(spec,10);
                    float3 c = pigment + ink*float3(0.087,0.039,0.162);
                    c += float3(0.185,0.042,0.32)*crest*(0.19+0.53*lit+0.65*gleam);
                    c += float3(0.17,0.058,0.31)*gleam*(0.42+0.58*wake);
                    // Chisel the sheen into long and short tapered flecks. Work
                    // in helical coordinates to keep detail from swimming.
                    float s = vein*10.5 + 0.39*sin(4*flow+24*h) + 0.137*cos(7*flow-11*h);
                    float strip = floor(s);
                    float cell = frac(s);
                    float taper = smoothstep(-0.29,0.83,cos(4.2*strip+2*flow+67*h-t*3.4));
                    float stroke = abs(cell-0.5);
                    float glintMask = 1-smoothstep(0.065*taper,0.24*taper+aa*3.5,stroke);
                    float cut = 1-smoothstep(0.12,0.38,abs(cell-0.31));
                    c *= 1-0.74*cut*(1-taper);
                    // Short oblique planes along the lip pick up a brief
                    // pink reflection, with indigo pigment between facets.
                    float brush = vein+0.061*cos(3*flow+42*h-t*2);
                    float reach = saturate(0.48+0.67*cos(59*h+2*flow-3.4*t));
                    float plane = 1-smoothstep(0.007*reach,0.024*reach+aa,abs(brush+0.042));
                    c += float3(0.81,0.31,0.72)*plane*reach*lit;
                    float chip = 1-smoothstep(0.019,0.028+aa,abs(brush-0.13));
                    c *= 1-0.57*chip*wake;
                    c += float3(0.20,0.079,0.23)*(1-smoothstep(0.01,0.046,abs(brush)))*wake;
                    c += float3(0.77,0.34,0.98)*glintMask*taper*(0.052+0.56*crest+0.36*gleam)*rim;
                    float lip = abs(d-0.21-0.042*cos(3*flow-16*h));
                    c += float3(0.119,0.039,0.205)*(1-smoothstep(0.0,0.051,lip))*wake;
                    c *= 0.45+0.55*wrap;
                    // A few asymmetric, short brush cuts break up the reflection.
                    // The lane index is stable at the angular UV seam.
                    float lane = (d+0.007*sin(5*flow+13*h))*14;
                    float index = floor(lane);
                    float along = h*13 + 0.72*index - t*0.64 + 0.18*sin(2*flow);
                    float2 id = float2(index,floor(along));
                    float fade = saturate(1-abs(frac(along)*2-1)*1.42);
                    float across = abs(frac(lane)-0.36-0.28*frac(along));
                    float paint = (1-smoothstep(0.08*fade,0.24*fade+aa*3,across))*fade;
                    float chipLight = hash21(id);
                    float facet = paint * smoothstep(0.54,0.79,chipLight);
                    float split = paint * (1-smoothstep(0.22,0.56,chipLight));
                    c *= 1-0.88*split;
                    c += float3(0.83,0.52,1.1)*facet*rim*(0.18+0.86*lit);
                    // Mint light grazes one edge of a fold, falling off into ink.
                    float mint = abs(d-0.098+0.043*sin(3*flow+9*h));
                    float tip = smoothstep(0.54,0.96,sin(2*flow+19*h-1.7*t));
                    c += float3(0.22,1.34,0.86)*tip*(1-smoothstep(0,0.053*tip+aa,mint));
                    c += float3(0.035,0.18,0.14)*tip*exp2(-88*mint*mint);
                    float env = smoothstep(0,0.043,h)*(1-smoothstep(0.87,1.0,h));
                    env *= smoothstep(0,0.095,_Extra.z*1.12-h);
                    env *= smoothstep(0,0.18,1-_Fade.z*1.28-0.65*abs(d)+0.16*cos(flow*4));
                    float alpha = env * _Alpha * edge * front;
                    return half4(c*alpha,alpha);
                }

                // Narrow glints on the two detached crescents and the green slipstream.
                if (mode > 9.5)
                {
                    float u = uv.x;
                    float f = u*14-t*6+seed;
                    float facing = dot(normalize(IN.normalWS),normalize(IN.viewDirWS));
                    bool crescent = mode < 10.5;
                    float w = 0.79+0.127*sin(f)+0.058*sin(f*2.7);
                    float d = (uv.y*2-1+0.085*sin(f+u*8))/w;
                    float cut = abs(d-0.57+0.17*sin(u*17+t*3.1));
                    float body = (1-smoothstep(0.8,0.9,abs(d)))*smoothstep(0.013,0.098,cut);
                    float stroke = abs(d+0.17+0.113*cos(f*0.54));
                    float lit = 0.5+0.5*cos(u*10-t*7);
                    float3 c;
                    float env = smoothstep(0,0.073,u)*(1-smoothstep(0.91,1,u));
                    env *= smoothstep(0,0.16,_Extra.z*1.17-u)*_Alpha;
                    env *= smoothstep(0,0.24,1-_Fade.z*1.3-0.42*abs(d)+0.15*sin(f));
                    // The rear portion disappears behind the central column. The
                    // jade stream lies closer to the core than the detached arcs.
                    env *= crescent ? smoothstep(-0.70,-0.38,facing) : smoothstep(-0.35,0.12,facing);
                    if (crescent)
                    {
                        // Leave ink on the outer lip and a lilac reflection
                        // along the underside of the crescent.
                        c = lerp(float3(0.052,0.017,0.14),float3(0.24,0.067,0.54),
                                  1-smoothstep(0.38,0.79,abs(d)));
                        c += float3(0.34,0.97,1.21)*(1-smoothstep(0.056,0.345,abs(d+0.13)))
                             *(0.40+0.84*lit);
                        c *= lerp(0.39,1.0,smoothstep(-0.19,0.54,facing));
                        c += float3(0.19,0.21,0.43)*(1-smoothstep(0.012,0.082,abs(d-0.43)))*lit;
                    }
                    else if (mode < 11.5)
                    {
                        float catchLight = smoothstep(0.1,0.85,lit);
                        float slit = abs(d+0.56-0.125*sin(u*13+t*4));
                        float glintMask = 1-smoothstep(0.023,0.16,slit);
                        c = lerp(float3(0.012,0.05,0.075),float3(0.045,0.51,0.35),
                                  (1-smoothstep(0.12,0.71,abs(d)))*(0.40+0.6*catchLight));
                        c += float3(0.48,1.3,1.07)*(1-smoothstep(0.03,0.28,stroke))*(0.28+0.83*catchLight);
                        c += float3(0.22,0.71,0.43)*glintMask*lit;
                        float flicker = 0.5+0.5*cos(34*u-5.4*t+2*d);
                        c *= 0.82+0.18*flicker;
                        c += float3(0.11,0.45,0.31)*flicker*glintMask;
                        env *= 0.61+0.34*catchLight;
                    }
                    else
                    {
                        float ink = 1-smoothstep(0.26,0.69,abs(d+0.03));
                        c = float3(0.011,0.003,0.028)+_Tint.rgb*ink*(0.16+0.33*lit);
                        c += _CoreColor.rgb*(1-smoothstep(0.01,0.078,stroke))*lit*0.58;
                    }
                    return half4(c*env*body,env*body*0.96);
                }

                // Animated pointed heart under the independently rising flame particles.
                if (mode > 7.5)
                {
                    float2 q = uv * 2.0 - 1.0;
                    q.y += 0.16;
                    float h = saturate(q.y+0.12);
                    q.x += h * (0.14*sin(8.0*h-8.0*t) + 0.17*sin(5.0*h-10.0*t));
                    float d = length(float2(q.x*(1.0+h*2.2),q.y*(1.0-0.46*h)));
                    d += 0.035*sin(q.y*10.0-t*13.0+q.x*6.0) + 0.048*cos(atan2(q.y,q.x+0.0001)*5.0+t*9.0);
                    float a = 1.0-smoothstep(0.49,0.56,d);
                    float3 c = lerp(float3(0.26,0.015,0.47),float3(0.61,0.12,1.25),
                        1.0-smoothstep(0.43,0.51,d));
                    c = lerp(c,float3(0.06,0.91,0.26),1.0-smoothstep(0.30,0.40,d));
                    c += float3(0.82,1.16,0.63)*exp(-29.0*d*d);
                    return half4(c*a*_Alpha, a*_Alpha);
                }

                // Mode 4. Two continuous helical ridges. Phase is periodic at the
                // angular seam. The geometry carries the silhouette, brush strokes
                // and thin mint highlights travel along the ribs independently.
                if (mode > 3.5 && mode < 4.5)
                {
                    float h = uv.y;
                    float angle = uv.x * TWO_PI;
                    float phase = 2.0 * uv.x - 5.8 * h + 0.074 * sin(angle * 3.0 - 21.0*h + t*4.0)
                                  + 0.10 * cos(angle - 9.0*h - t*2.5);
                    float d = frac(phase + 0.5) - 0.5;
                    float face = dot(normalize(IN.normalWS),normalize(IN.viewDirWS));
                    float front = smoothstep(-0.15,0.25,face);
                    float along = angle - h*7.0 - t*6.0 + seed;
                    half4 ink = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex,
                        float2(uv.x*2.0 - t*0.73,phase + 0.13*sin(along)));
                    float slit = 0.32 + 0.089*sin(2.0*along) + 0.06*ink.a;
                    float body = 1.0-smoothstep(slit-0.026,slit,abs(d));
                    // Detached tapered slivers follow the crest through its negative space.
                    float curl = abs(d+slit+0.078+0.042*sin(along*3.0));
                    float barb = (1.0-smoothstep(0.0,0.057*saturate(0.5+sin(along))+0.005,curl))
                               * (1.0-smoothstep(0.45,0.50,abs(d)));
                    body = max(body,barb);
                    float edge = 1.0-smoothstep(slit-0.115,slit-0.046,abs(d));
                    float sheen = saturate(0.48 + 0.34*sin(along*2.0) + 0.18*sin(5.0*along + 22.0*d));
                    float stroke = abs(d + 0.09 - 0.085*sin(along));
                    float light = (1.0-smoothstep(0.012,0.26,stroke)) * (0.28+sheen*0.72);
                    float streak = (1.0-smoothstep(0.0,0.043,stroke))*smoothstep(0.45,0.95,sheen);
                    float mint = (1.0-smoothstep(0.0,0.064,abs(d-0.22))) * smoothstep(0.5,0.95,cos(along+h*4.0));
                    float3 c = lerp(float3(0.009,0.003,0.026),float3(0.038,0.009,0.091)
                        + ink.rgb*0.16 + light*float3(0.29,0.076,0.43),edge);
                    c += streak*float3(0.72,0.33,0.86) + mint*float3(0.13,1.05,0.58);
                    // Split the broad face into bevels and tapered ink slivers.
                    float cut = abs(d - 0.13*sin(along+0.6) + 0.065*cos(along*3.0));
                    float bevel = smoothstep(0.13,0.145,cut)*(1.0-smoothstep(0.16,0.25,cut));
                    float edgeLight = smoothstep(0.23,0.25,cut)*(1.0-smoothstep(0.25,0.266,cut));
                    c *= lerp(0.28,1.0,front)*(0.52+0.48*smoothstep(0.068,0.083,cut));
                    c += (bevel*0.55+edgeLight)*sheen*float3(0.32,0.12,0.43);
                    c += barb*float3(0.115,0.036,0.21);
                    float slash = abs(d+0.16+0.17*sin(along*2.0+h*14.0));
                    c += (1.0-smoothstep(0.0,0.023,slash))*sheen*float3(0.45,0.21,0.75);
                    float env = smoothstep(0.0,0.075,h)*(1.0-smoothstep(0.85,1.0,h));
                    env *= smoothstep(0.0,0.12,_Extra.z*1.15-h);
                    env *= smoothstep(0.0,0.2,1.0-_Fade.z*1.35+0.22*sin(along*3.0)-0.54*abs(d));
                    float coverage = body * env * _Alpha * lerp(0.64,0.99,front);
                    return half4(c*coverage,coverage);
                }

                // Mode 5 cloak, 6 charge, 7 orbit blades. A continuous painted
                // spine prevents the moving texture from breaking into dotted wire.
                if (mode > 4.5 && mode < 7.5)
                {
                    float u = uv.x;
                    float flow = u*11.0 + t*_Scroll.z*4.2 + seed;
                    float d = uv.y*2.0-1.0 + 0.085*sin(flow) + 0.06*sin(1.8*flow);
                    float x = abs(d);
                    if (mode < 5.5 || mode > 6.5)
                    {
                        d += 0.10*sin(19.0*u+t*5.0);
                        x = abs(d) / (0.84 + 0.11*sin(flow*0.83) + 0.08*cos(flow*1.4));
                    }
                    half4 brush = SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,float2(u*_Scroll.x+t*_Scroll.z,uv.y));
                    float env = smoothstep(0.0,0.085,u)*(1.0-smoothstep(0.91,1.0,u));
                    env *= smoothstep(0.0,0.13,_Extra.z*1.15-u) * _Alpha;
                    env *= smoothstep(0.0,0.25,1.0-_Fade.z*1.35+0.16*sin(flow)-0.44*x);
                    float pulse = 0.5+0.5*cos(flow);
                    float ridge = exp(-95.0*(d+0.21)*(d+0.21));
                    float3 hue = _Tint.rgb;
                    if (mode > 5.5 && mode < 6.5)
                    {
                        float glow = exp(-4.5*x*x);
                        float ray = exp(-174.0*x*x);
                        float tail = exp(-320.0*(d-0.31)*(d-0.31));
                        float3 col = hue*(glow*0.38 + tail*pulse*0.8) + lerp(hue,_CoreColor.rgb,pulse)*ray*1.6;
                        return half4(col*env*(0.68+0.54*pulse+0.25*brush.a),glow*env*0.56);
                    }
                    float mask = 1.0-smoothstep(0.72,0.82,x);
                    float split = abs(d - 0.54 + 0.18*sin(u*17.0+t*5.0));
                    mask *= smoothstep(0.015,0.082,split);
                    float inner = 1.0-smoothstep(0.40,0.68,x);
                    float band = 1.0-smoothstep(0.14,0.29,abs(d+0.05));
                    float nick = abs(d-0.38-0.10*sin(flow*0.6));
                    float inkEdge = 1.0-smoothstep(0.02,0.08,nick);
                    float3 col = float3(0.014,0.004,0.036) + hue*inner*(0.045+0.26*brush.a+band*0.19);
                    col += ridge*lerp(hue,_CoreColor.rgb,pulse*0.54)*(0.36+0.76*pulse);
                    col += inkEdge*hue*(0.18+0.44*pulse);
                    if (mode > 6.5) col += hue*band*0.42;
                    return half4(col*mask*env,mask*env*0.99);
                }

                // ---------------- Mode 0: 3D Scrolling Anime Ribbon / Sculpted Vortex Cone ----------------
                if (mode < 0.5)
                {
                    float twist = _Extra.y;
                    float2 suv = float2(
                        uv.x * _Scroll.x + uv.y * twist + t * _Scroll.z + seed * 0.31,
                        uv.y * _Scroll.y + t * _Scroll.w + seed * 0.17);
                    half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, suv);

                    // Secondary finer flow layer to prevent any repetitive UV look
                    float2 suv2 = float2(
                        uv.x * (_Scroll.x * 1.65) - uv.y * (twist * 0.65) + t * (_Scroll.z * 1.45) + 0.43,
                        uv.y * (_Scroll.y * 1.35) + t * (_Scroll.w * 1.30) + 0.27);
                    half4 tex2 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, suv2);

                    // Head/tail smooth taper along V (for tornado cones) or U (if _Fade.x < 0 -> along U!)
                    float axis = _Fade.x < 0.0 ? uv.x : uv.y;
                    float headF = abs(_Fade.x);
                    float tailF = max(0.001, _Fade.y);
                    float endMask = smoothstep(0.0, max(0.001, headF), axis) * smoothstep(1.0, 1.0 - tailF, axis);

                    // Progressive wipe reveal along axis (_Extra.z = 0..1)
                    float nReveal = vnoise(uv * 5.0 + float2(seed, -t * 1.4));
                    float reveal = _Extra.z >= 0.995 ? 1.0 : smoothstep(0.0, 0.14, _Extra.z * 1.24 - axis - (nReveal - 0.5) * 0.18);

                    // Organic noise erosion dissolve (_Fade.z = 0..1)
                    float dz = 1.0;
                    if (_Fade.z > 0.001)
                    {
                        float en = fbm(uv * 4.2 + float2(seed * 2.1, -t * 1.1));
                        float thr = _Fade.z * 1.15 - 0.08;
                        dz = smoothstep(thr, thr + 0.16, tex.a * 0.55 + en * 0.45);
                    }

                    // For grayscale brush strips (_AccentColor.a > 0.5), remap R/G/B into custom 3-stop palette!
                    half3 col;
                    float rawA;
                    if (_AccentColor.a > 0.5)
                    {
                        // Ribbon brush mode: R = hot core, G = mid body, A = total alpha
                        float body = saturate(tex.g * 0.80 + tex2.g * 0.28);
                        float core = saturate(tex.r * 0.85 + tex2.r * 0.25);
                        col = lerp((half3)_AccentColor.rgb, (half3)_Tint.rgb, (half)smoothstep(0.12, 0.65, body));
                        col = lerp(col, (half3)_CoreColor.rgb, (half)smoothstep(0.45, 0.92, core));
                        rawA = saturate(tex.a * 0.82 + tex2.a * 0.30);
                    }
                    else
                    {
                        // Full hand-painted anime brush texture mode (vortex brush): keep rich original brushwork!
                        half3 blended = max(tex.rgb, tex2.rgb * 0.46h);
                        col = blended * (half3)_Tint.rgb;
                        rawA = saturate(max(tex.a, tex2.a * 0.45));
                    }

                    float a = rawA * endMask * reveal * dz;
                    if (a <= 0.003) return half4(0, 0, 0, 0);

                    // Subtle depth lighting contrast (front of 3D cone pops brighter than back half -> genuine 3D volume!)
                    float ndv = dot(normalize(IN.normalWS), normalize(IN.viewDirWS));
                    float frontBoost = lerp(0.74, 1.12, smoothstep(-0.25, 0.35, ndv));
                    col *= (half)(_Gain * frontBoost) * IN.color.rgb;

                    float hi = smoothstep(0.65, 1.0, max(col.r, max(col.g, col.b)));
                    col *= 1.0h + (half)(0.45 * _Bloom * hi) * (half3)_BloomTint.rgb;

                    float fade = _Alpha * IN.color.a;
                    float cover = pow(saturate(rawA), max(0.25, _Extra.x)) * endMask * reveal * dz;
                    return half4(col * (half)(a * fade), (half)(cover * fade * _Occl));
                }

                // ---------------- Mode 1: 3D Rotating Top-Down Hand-Painted Arcane Ring ----------------
                if (mode < 1.5)
                {
                    float2 p = uv * 2.0 - 1.0;
                    float r = length(p);
                    if (r > 0.995) return half4(0, 0, 0, 0);

                    half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                    float pulse = 0.90 + 0.10 * sin(t * _Fade.w + r * 5.0 + seed);

                    // Smooth radial bloom expansion on reveal (_Extra.z = 0..1)
                    float radReveal = _Extra.z >= 0.995 ? 1.0 : smoothstep(_Extra.z * 1.12, _Extra.z * 1.12 - 0.18, r);
                    float dz = 1.0;
                    if (_Fade.z > 0.001)
                    {
                        float en = fbm(p * 3.2 + float2(seed, t * 0.6));
                        dz = smoothstep(_Fade.z * 1.12 - 0.06, _Fade.z * 1.12 + 0.14, tex.a * 0.50 + en * 0.50);
                    }

                    // Emission independent of rune coverage. Preserve the ground between strokes.
                    float radial = r / max(0.01,_Seal.y);
                    float softPool = exp(-radial*radial)*_Seal.x;
                    float az = atan2(p.y,p.x+0.00001);
                    float glint = pow(saturate(cos(az*12.0+t*1.8)),40.0);
                    softPool += _Seal.w*(exp(-1200.0*(r-0.74)*(r-0.74))*(0.22+glint)
                              + glint*exp(-42.0*(r-0.74)*(r-0.74)));
                    softPool *= 1.0-smoothstep(0.85,0.99,r);
                    float strokeAlpha = saturate(tex.a);
                    if (mode < 1.1)
                    {
                        strokeAlpha *= smoothstep(0.045,0.65,strokeAlpha);
                        if (_Seal.w > 1.0)
                        {
                            float ray = pow(saturate(cos(az*23.0 + 1.7*sin(az*7.0))),58.0);
                            softPool += ray*exp(-80.0*(r-0.76)*(r-0.76))*(0.65+0.54*sin(az*4.0+t*8.0));
                        }
                    }
                    bool tempest = mode > 1.025 && mode < 1.075;
                    if (tempest)
                        strokeAlpha *= lerp(0.23,0.76,smoothstep(0.39,0.65,r));
                    float a = strokeAlpha * radReveal * dz;
                    if (mode < 1.1 && a + softPool <= 0.003) return half4(0, 0, 0, 0);

                    half3 col = lerp(tex.rgb,half3(1,0.78,0.64),_Seal.z) * (half3)_Tint.rgb * (half)(_Gain * pulse);
                    if (tempest)
                    {
                        float glow = exp(-34*r*r);
                        float spike = pow(saturate(cos(17*az+1.6*sin(5*az+t*3))),20);
                        float flashes = exp(-54*(r-0.28)*(r-0.28))*spike;
                        col = lerp(half3(0.86,0.32,1.47),col,smoothstep(0.43,0.64,r));
                        col *= 0.75+0.41*cos(7*az+4*t)*cos(7*az+4*t);
                        float brokenRing = exp(-740*(r-0.35)*(r-0.35))*smoothstep(-0.48,0.28,sin(8*az-6*t));
                        softPool += glow*1.15 + flashes*(0.76+0.54*sin(t*16+az*4)) + 0.73*brokenRing;
                    }
                    if (mode > 1.1)
                    {
                        // Palm lens, hot concentric rims with a transparent centre.
                        float arc = 0.66+0.34*cos(3.0*az-t*2.5);
                        float ringLine = exp(-1100.0*(r-0.64)*(r-0.64)) + 0.48*exp(-2100.0*(r-0.85)*(r-0.85));
                        col = half3(1.0,0.39,1.4)*0.62;
                        softPool += ringLine*(0.8+arc) + 0.30*exp(-35.0*(r-0.66)*(r-0.66));
                        a *= 0.66;
                    }
                    float hi = smoothstep(0.62, 1.0, max(col.r, max(col.g, col.b)));
                    col *= 1.0h + (half)(0.48 * _Bloom * hi) * (half3)_BloomTint.rgb;

                    if (mode > 1.4)
                    {
                        float orbit = r+0.06*sin(az*4.0+t*6.0);
                        float rim = smoothstep(0.36,0.62,orbit)*(1.0-smoothstep(0.74,0.90,orbit));
                        float energy = 0.5+0.5*cos(az*3.0-r*12.0+t*4.0);
                        half3 arcColor = lerp(half3(0.045,0.004,0.13),half3(0.48,0.08,0.73),energy);
                        return half4(arcColor*rim*_Alpha,rim*_Alpha);
                    }
                    float fade = _Alpha * IN.color.a;
                    float cover = pow(strokeAlpha, max(0.35, _Extra.x)) * radReveal * dz;
                    half3 pool = (half3)_AccentColor.rgb * (half)(softPool * pulse * radReveal * dz);
                    if (tempest)
                    {
                        float halo = exp(-158*(r-0.72)*(r-0.72))*(0.57+0.41*cos(az*9+t*4));
                        pool += half3(0.047,0.33,0.29)*halo*radReveal*dz;
                    }
                    return half4((col * (half)a + pool) * (half)fade, (half)(cover * fade * _Occl));
                }

                // ---------------- Mode 2: 3D Angled Volumetric Diagonal Dawn God-Ray Shaft ----------------
                if (mode < 2.5)
                {
                    // uv.x = across beam width (0..1), uv.y = 0 bottom floor kiss -> 1 upper sky canopy
                    float edgeX = 1.0 - abs(uv.x * 2.0 - 1.0);
                    float softX = pow(saturate(edgeX), 1.65);
                    float softY = smoothstep(0.0, 0.24, uv.y) * lerp(0.58, 1.25, pow(saturate(uv.y), 0.75)) * smoothstep(1.0, 0.88, uv.y);

                    // Crisp flowing Tyndall sunbeam striations pouring diagonally down through the canopy
                    float f1 = vnoise(float2(uv.x * 9.0 + seed, uv.y * 1.8 + t * _Scroll.w));
                    float f2 = vnoise(float2(uv.x * 22.0 + 4.1 + seed, uv.y * 3.2 + t * (_Scroll.w * 1.45)));
                    float rayA = pow(saturate(sin(uv.x * 26.0 + f1 * 2.4 + seed) * 0.5 + 0.5), 2.6);
                    float rayB = pow(saturate(sin(uv.x * 54.0 - t * 0.65 + f2 * 2.1) * 0.5 + 0.5), 3.4) * 0.58;
                    float filaments = 0.28 + 0.72 * saturate(rayA * 0.72 + rayB + f2 * 0.28);

                    float a = saturate(softX * softY * filaments);
                    if (a <= 0.003) return half4(0, 0, 0, 0);

                    half3 col = lerp((half3)_Tint.rgb, (half3)_CoreColor.rgb, (half)saturate(softX * rayA * 0.78)) * (half)_Gain;
                    float fade = _Alpha * IN.color.a;
                    // Pure soft luminous god-ray (low occlusion so forest trees stay richly visible through the sunbeam!)
                    return half4(col * (half)(a * fade), (half)(a * fade * _Occl));
                }

                // ---------------- Mode 3: 3D Piercing Chest Fissure Optical Light Lance ----------------
                {
                    half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                    // Rapid radiant energy surge racing from chest root (uv.x=0) out to razor tip (uv.x=1)
                    float surge = 0.84 + 0.28 * sin(uv.x * 16.0 - t * _Fade.w + seed * 3.7);
                    float tipReveal = smoothstep(_Extra.z + 0.06, _Extra.z - 0.14, uv.x);
                    float a = tex.a * tipReveal;
                    if (a <= 0.003) return half4(0, 0, 0, 0);

                    half3 col = lerp((half3)_Tint.rgb, (half3)_CoreColor.rgb, (half)saturate(tex.r * 0.92)) * (half)(_Gain * surge);
                    float hi = smoothstep(0.60, 1.0, max(col.r, max(col.g, col.b)));
                    col *= 1.0h + (half)(0.52 * _Bloom * hi) * (half3)_BloomTint.rgb;

                    float fade = _Alpha * IN.color.a;
                    return half4(col * (half)(a * fade), (half)(a * fade * _Occl));
                }
            }
            ENDHLSL
        }
    }
    FallBack Off
}
