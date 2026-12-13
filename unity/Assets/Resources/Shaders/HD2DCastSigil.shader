Shader "RainbowEngine/HD2DCastSigil"
{
    Properties
    {
        _Cast ("Element, tier, rotation, power", Vector) = (1,1,0,1)
        _FireDetail ("Flow", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+1" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Cast;
            CBUFFER_END
            TEXTURE2D(_FireDetail);
            SAMPLER(sampler_FireDetail);

            struct Vertex { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct Pixel { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; };
            Pixel vert(Vertex v)
            {
                Pixel o;
                o.pos = TransformObjectToHClip(v.vertex.xyz);
                // The outer quarter is reserved for the pool of reflected light.
                o.uv = (v.uv-.5)*float2(2.64,-2.64);
                return o;
            }

            // Keep fine engraving visible on the far, foreshortened edge without
            // turning adjacent tracks into a flat band when the camera pulls out.
            float stroke(float distance, float width, float aa)
            {
                float w = max(width,aa*.72);
                return (1-smoothstep(w-aa*.68,w+aa*.68,abs(distance))) * min(1.,1.6*width/w);
            }
            float soft(float x) { return exp2(-x*x); }
            float fold(float angle,float count)
            {
                return (frac(angle*count/TWO_PI+.5)-.5)*TWO_PI/count;
            }
            float gem(float2 p,float2 size) { return dot(abs(p),rcp(size)); }

            half4 frag(Pixel i):SV_Target
            {
                float family = _Cast.x, level = _Cast.y, phase = _Cast.z;
                float radius = length(i.uv);
                float r = max(radius,.001);
                float a = atan2(i.uv.y,i.uv.x+.00001)-phase;
                float aa = clamp(.51*fwidth(radius),.004,.068);
                float pulse = .86+.14*cos(3*a-7*phase);
                float2 flow = SAMPLE_TEXTURE2D(_FireDetail,sampler_FireDetail,
                    i.uv*1.4 + float2(.05,.31)*phase).rg;
                float3 hue, core;
                float lines=0, light=0, fill=0, bright=0;

                if (family < 1.5)
                {
                    // Tapered hooks: three, five or seven tongues, with independent forks.
                    hue=float3(1,.046,.002); core=float3(1.62,.33,.023);
                    float n=level*2+1;
                    float h=saturate((r-.54)*2.18);
                    float u=fold(a-h*h*.39+.063*sin(h*7+5*phase)+.12*(flow.g-.5),n);
                    float w=(.29-.024*level)*sqrt(max(0,1-h))*(.94+.16*sin(5*a+phase*14));
                    float body = abs(u)-w+.064*(flow.r-.5);
                    float tongue = 1-smoothstep(-aa,aa,body);
                    float notch = smoothstep(.18,.7,h)*soft((u+.06)*29);
                    float fork = (1-smoothstep(-aa,aa,abs(u-.258+.16*h)-.081*(1-h)))*saturate(3.7-5*h);
                    fill=max(tongue*(1-notch),fork)*smoothstep(.50,.66,r)*(1-smoothstep(.92,1.01,r));
                    bright=fill*saturate(.88-h+.37*flow.r-abs(u)*3.3);
                    lines=stroke(r-.54,.014,aa)+.82*stroke(r-.597,.009,aa);
                    if(level>1.5) lines+=.74*stroke(r-.757,.012,aa)*smoothstep(.12,.25,abs(u));
                    if(level>2.5) lines+=stroke(r-.86,.011,aa)*smoothstep(.23,.32,abs(u));
                    float seed=gem(float2(fold(a+PI/n,n)*r,r-.69),float2(.038,.068));
                    lines=max(lines,1-smoothstep(.70,1.22,seed));
                    light=.42*soft((r-.65)*4.2)+fill*.31;
                }
                else if (family < 2.5)
                {
                    // Tension lines and inward wedges interrupt each copper track.
                    hue=float3(1.18,.061,.006); core=float3(2.25,.66,.106);
                    float major=abs(fold(a-PI*.5,4));
                    float minor=abs(fold(a-PI*.25,4));
                    float baseR=.79-.062*level;
                    float m=saturate(1-major/.34);
                    float b=saturate(1-minor/.23);
                    float apex=m*(.45+.55*m)*(.26+.083*(level-1));
                    float tooth=b*b*(.07+.105*(level-1));
                    float arc=baseR+max(apex,tooth);
                    float rim=stroke(r-arc,.022,clamp(.51*fwidth(r-arc),aa,.083));
                    float inner=stroke(r-baseR+.085+m*.08,.015,aa);
                    float tip=gem(float2(r*major,r-baseR-.028),float2(.074,.162));
                    float seam=stroke((tip-1)*.067,.016,aa);
                    lines=max(max(rim,inner),seam);
                    lines+=.76*stroke(r-baseR-.057,.012,aa)*smoothstep(.17,.27,min(major,minor));
                    fill=saturate(1-tip)*.95;
                    if(level>1.5)
                    {
                        float shard=gem(float2(minor*r,r-baseR-.06),float2(.062,.168));
                        lines=max(lines,stroke((shard-1)*.057,.011,aa));
                        lines+=stroke(r-baseR-.105,.009,aa)*smoothstep(.13,.18,min(major,minor));
                        fill+=saturate(1-shard);
                    }
                    if(level>2.5)
                    {
                        float barb=abs(fold(a-PI/8,8));
                        float peak=saturate(1-barb/.14);
                        lines=max(lines,stroke(r-.72-.21*peak*peak,.013,aa));
                        lines+=stroke(r-.458,.011,aa);
                        float facet=max(abs(i.uv.x*cos(phase)+i.uv.y*sin(phase)),
                                        abs(i.uv.x*sin(phase)-i.uv.y*cos(phase)));
                        lines+=stroke(facet-.325,.008,aa)*step(r,.47);
                        fill+=.55*peak*smoothstep(.68,.77,r)*(1-smoothstep(.74,.88,r));
                    }
                    bright=.69*fill;
                    light=.44*soft((r-baseR)*3.25)+.25*soft((r-arc)*12)+.15*soft(r*1.35);
                }
                else if(family < 3.5)
                {
                    // Unequal, interlocking crescents. Fine slipstreams slide past the blades.
                    hue=float3(.017,.85,.44); core=float3(.36,1.34,.83);
                    float n=level>1.5?3:2;
                    float t=frac(a*n/TWO_PI+.5);
                    float shape=sin(t*PI);
                    float edge=r-(.40+.59*t);
                    float width=shape*(.052+.017*level);
                    fill=stroke(edge,width,aa)*smoothstep(0,.21,shape);
                    bright=stroke(edge+.45*width,.021,aa)*shape;
                    lines=stroke(edge-width-.046,.012,aa)*shape;
                    float f=frac(a*n/TWO_PI+.04+phase*.115);
                    float bow=r-(.50+.45*f);
                    lines+=stroke(bow,.013,aa)*sin(PI*f);
                    lines+=stroke(r-.44,.011,aa)*smoothstep(.32,.63,shape);
                    if(level>1.5) lines+=stroke(bow-.044,.008,aa)*sin(PI*f);
                    if(level>2.5)
                    {
                        float q=sin(PI*f);
                        lines+=stroke(r-.89+.165*f,q*.041,aa)*q;
                        lines+=stroke(r-.984+.205*f,.011,aa)*q;
                    }
                    light=.19*soft((r-.7)*4.65);
                }
                else
                {
                    // Diamond electrodes with dark gaps between their bevels and the buses.
                    bool purple=level>2.5;
                    hue=purple?float3(.47,.048,1.16):float3(.079,.43,1);
                    core=purple?float3(1.05,.44,1.40):float3(.50,1.05,1.70);
                    float nodes=purple?6:(level>1.5?4:3);
                    float offset=level>1.5&&!purple?PI*.25:-PI*.5;
                    float angle=fold(a-offset,nodes);
                    float2 size=level>1.5?float2(.175,.193):float2(.13,.164);
                    float d=gem(float2(r*angle,r-.772),size);
                    float contact=stroke((d-1)*size.x,.021,aa);
                    fill=1-smoothstep(.41,.71,d);
                    bright=fill*(.45+.55*step(angle,0));
                    lines=stroke(r-.77,.012,aa);
                    if(level>1.5)
                    {
                        lines+=stroke(r-.61,.010,aa);
                        lines+=stroke(r-.88,.009,aa)*smoothstep(.13,.3,abs(angle));
                        float cut=gem(float2(fold(a-offset+PI/nodes,nodes)*r,r-.76),float2(.067,.082));
                        lines=max(lines,stroke((cut-1)*.067,.013,aa));
                    }
                    if(purple) lines+=stroke(r-.677,.013,aa)*smoothstep(.05,.42,cos(32*a-phase*8));
                    lines=max(lines*smoothstep(1.,1.3,d),contact);
                    light=.16*soft((r-.76)*5.4)+.41*soft(d);
                }

                float k=_Cast.w*pulse;
                float ink=saturate(lines+fill);
                float3 pigment=lerp(hue,core,saturate(lines*.84+bright));
                float halo=light*(.83+.35*flow.g);
                float3 glow=hue*halo;
                if(family>3.5 && level>2.5) glow+=float3(.026,.21,1.06)*halo*.78;
                float shade=k*saturate((1.29-r)*5);
                return half4(shade*(pigment*ink+glow),shade*ink*.77);
            }
            ENDHLSL
        }
    }
}
