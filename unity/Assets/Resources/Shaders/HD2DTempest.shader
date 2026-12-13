Shader "RainbowEngine/HD2DTempest"
{
    Properties
    {
        [HideInInspector] _ZTest ("Depth comparison", Float) = 4
        [HideInInspector] _FireDetail ("Flame flow", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+35" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_FireDetail);
            SAMPLER(sampler_FireDetail);
            struct InVertex { float4 vertex:POSITION; float4 uv:TEXCOORD0; half4 color:COLOR; };
            struct Interp { float4 pos:SV_POSITION; float4 uv:TEXCOORD0; half4 color:COLOR; };
            Interp vert(InVertex v)
            {
                Interp o;
                o.pos=TransformObjectToHClip(v.vertex.xyz);
                o.uv=v.uv; o.color=v.color;
                return o;
            }

            float hash(float2 p)
            {
                float3 a=frac(p.xyx*.1031);
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float noise(float2 p)
            {
                float2 f=frac(p), q=floor(p);
                f=f*f*(3.-2.*f);
                return lerp(lerp(hash(q),hash(q+float2(1,0)),f.x),
                    lerp(hash(q+float2(0,1)),hash(q+1),f.x),f.y);
            }
            float billow(float2 p)
            {
                float b=0, weight=.53;
                for(int j=0;j<6;j++)
                {
                    b+=weight*noise(p);
                    p=mul(float2x2(1.74,1.19,-1.19,1.74),p)+4.8;
                    weight*=.51;
                }
                return b;
            }
            // An irregular bank of overlapping billows. Distort the boundary at
            // two scales before shading, so neither side follows the billboard.
            float lobe(float2 p, float2 center, float2 extent)
            {
                return (1.0 - length((p-center)/extent))*extent.y;
            }
            half4 stormCloud(float2 p,float t,float opacity,float3 flashes)
            {
                // Use a level weather front. The mantle, lower lobes and scud
                // move at different speeds, without a tilt shared by the whole bank.
                float2 q=p*float2(4.48,2.19);
                float2 drift=float2(-.236*t,-.076*t);
                float broad=billow(q*.72 + drift + 3.72);
                float detail=billow(q*1.91 + float2(-.70*t,.13*t) + broad*1.52);
                float folds=billow(q*4.1 + float2(detail,broad)*1.92 + drift*.83);
                float2 v=p+float2((broad-.5)*.25+(detail-.5)*.128,
                                   (detail-.5)*.47+(folds-.5)*.197);
                v.y+=.042*sin(t*1.7+v.x*8.4);
                float bank=lobe(v,float2(.015,-.41),float2(.883,.99));
                bank=max(bank,lobe(v,float2(-.51,-.13),float2(.295,.657)));
                bank=max(bank,lobe(v,float2(-.251,.151),float2(.209,.476)));
                bank=max(bank,lobe(v,float2(.047,.202),float2(.172,.497)));
                bank=max(bank,lobe(v,float2(.162,.057),float2(.127,.536)));
                bank=max(bank,lobe(v,float2(.439,-.141),float2(.307,.736)));
                bank=max(bank,lobe(v,float2(.687,-.08),float2(.189,.442)));
                float2 scud=v+float2(-.042*t,.036*sin(v.x*17.-t*3.));
                bank=max(bank,lobe(scud,float2(-.629,.385),float2(.167,.196)));
                bank=max(bank,lobe(scud,float2(.307,.462),float2(.123,.208)));
                float curl=abs(billow(q*2.18 + float2(-.51*t,.18*t) + detail*1.35 + 7.8)-.54);
                float density=bank+(broad-.5)*.372+(folds-.5)*.138-.31*curl;
                float a=smoothstep(-.061,.064,density)*smoothstep(.0,.14,1-abs(p.x))
                    *smoothstep(0,.115,1-abs(p.y))*opacity;

                // Ink on the near faces occludes the light moving behind them.
                float shade=billow(q*1.26 + float2(-.19*t,.17*t) + broad*1.83 + 6.8);
                float nearDensity=.318-v.y+.92*(shade-.46)+.46*(folds-.5)-.40*curl;
                float cover=smoothstep(-.124,.176,nearDensity);
                float depth=density+.22*(shade-.52);
                float rim=exp2(-17.*(depth-.125)*(depth-.125));
                float edge=exp2(-44.*(nearDensity+.04)*(nearDensity+.04));
                float field=(.16+.81*rim)*(.42+.92*folds)*(1.-cover*.89);
                float3 ink=lerp(float3(.003,.004,.016),float3(.064,.056,.129),
                    saturate(.13+1.88*(.60-shade)+.56*(folds-.55)-.79*curl));
                float3 distanceToFlash=v.x-float3(-.42,-.097,.376);
                float light=dot(flashes,exp2(-15.*distanceToFlash*distanceToFlash));
                // The front of the bank remains dark between intracloud flashes.
                // Light the rifts behind it, keeping the silhouette readable at peak.
                float pocket=exp2(-24.*(nearDensity-.025)*(nearDensity-.025));
                float3 lit=ink+float3(.039,.034,.084)*field
                    + float3(.112,.041,.273)*(.20+.40*detail)*(.63*field+.18*edge)
                    + light*(.32+detail)*(.90*field+.48*edge)*float3(.498,.144,.88)
                    + light*light*pocket*float3(.42,.23,.65)*(.29+.72*folds);
                return half4(lit*a,a);
            }
            float gauss(float v,float k) { return exp2(-k*v*v); }
            half4 frag(Interp i):SV_Target
            {
                float2 p=i.uv.xy;
                float d=abs(p.x), u=p.y, mode=i.uv.z, t=i.uv.w, a=i.color.a;
                float aa=max(.003,fwidth(p.x)*.51);
                float3 rgb=i.color.rgb;
                float alpha=0;
                if(mode<.5)
                {
                    // Flowing cross section: broad green falloff, displaced white edge and travelling filaments.
                    float x=p.x*2.8;
                    float edge=gauss(x-.255,17);
                    float fine=gauss(x+.54,172);
                    float s=sin(u*11+t)*.68+.28*cos(u*19-t*.34);
                    float strand=gauss(x-s-1,165)+gauss(x+s+1.07,136);
                    float3 air=float3(.026,.60,.196)*gauss(x,1.89)+float3(.011,.154,.061)*gauss(x,.52);
                    rgb=air+float3(.81,.97,.79)*edge+float3(.45,.57,.49)*fine
                       +strand*float3(.34,.51,.38)*(.64+.30*sin(u*27+t));
                    alpha=saturate(.73*edge+.29*gauss(x,1.41)+strand*.27+.25*fine);
                }
                else if(mode<1.5)
                {
                    float f=exp2(-6.4*dot(p,p))*saturate(4-4*dot(p,p));
                    rgb=rgb*rgb*f*.59;
                    alpha=f*.19;
                }
                else if(mode<2.5)
                {
                    float f=gauss(d,5)*saturate(1-u*u);
                    rgb*=f; alpha=f*.74;
                }
                else if(mode<4.5)
                {
                    bool violet=mode>3.5;
                    // The strip phase (t) is the width of the source wire. Widen
                    // the plasma core independently of its blue halo and fine forks.
                    float plasma=violet ? 1.+(.48*smoothstep(4.8,7.1,t)+.72*smoothstep(8.,15.,t))
                        *(1.-.36*smoothstep(.68,1.,u)) : 1.;
                    // Vary the width in the shader, so interpolation across the
                    // strip's diagonals cannot offset the center of a thick bolt.
                    if(violet && t>6.)
                        plasma*=1.+.091*sin(u*29.+t*.28)+.069*sin(u*61.+t*.64);
                    float jacketScale=violet ? .485 : .642;
                    float halo=d*jacketScale;
                    d=halo/plasma;
                    aa*=jacketScale/plasma;
                    float core=violet ? lerp(.045,.032,smoothstep(1.42,2.1,plasma)) : .086;
                    float filament=1-smoothstep(core-aa*.74,core+aa*.74,d);
                    float power=saturate(core*1.65/aa);
                    float sheath=gauss(d,.86/(.112*.112));
                    float air=gauss(halo,21);
                    if(violet)
                    {
                        // Blue is exclusively a broad, low-frequency bloom of the same violet channel.
                        rgb=float3(.087,.006,.32)*air;
                        float jacket=1-smoothstep(.095-aa,.135+aa,d);
                        float inner=gauss(d,286.);
                        rgb+=jacket*float3(.23,.038,.65)+inner*float3(.13,.077,.21)
                            +filament*power*float3(.58,.71,.85);
                    }
                    else rgb=float3(.017,.17,.6)*air+float3(.11,.61,1)*sheath+filament*power*float3(.98,.8,.62);
                    alpha=saturate(.82*sheath+.14*air+.26*filament);
                }
                else if(mode<5.5)
                {
                    float mid=p.x*.28+t*(1-p.x*p.x)*.29;
                    float across=p.y+mid;
                    float body=1.-smoothstep(.62,.94,abs(across)+p.x*p.x);
                    float vein=gauss(across,72.);
                    rgb=lerp(float3(.044,.28,.058),rgb*rgb,saturate(.53+p.x*.68-across*.48));
                    rgb+=float3(.52,.49,.20)*vein;
                    rgb*=body; alpha=body;
                }
                else if(mode<6.5) return stormCloud(p,t,a,rgb);
                else if(mode<7.5)
                {
                    float2 h=abs(p);
                    float star=saturate(1-length(h))*exp(-24*min(h.x,h.y));
                    rgb*=star*1.72+exp(-26*dot(h,h)); alpha=star;
                }
                else if(mode<8.5)
                {
                    // An ember with a hot leading edge and a cooler trailing edge.
                    float head=saturate(.5+.5*u);
                    float f=gauss(d,4.5)*saturate(1-u*u);
                    rgb=lerp(float3(1.18,.052,.006),float3(2.4,.62,.14),head*head)*f;
                    alpha=f*.77;
                }
                else
                {
                    // The flame's tip bends in the direction of travel.
                    float h=saturate(.5-.5*u);
                    float2 n=SAMPLE_TEXTURE2D(_FireDetail,sampler_FireDetail,
                        float2(p.x*.37+t*.19,h*.64-t)).rg-.5;
                    float curl=sin(h*6-t*8)*.17+.67*n.g;
                    float x=p.x+(.46+curl)*h;
                    float profile=abs(x+curl*.33)-.74*pow(saturate(sin(h*PI)),.67)*(1.16-h);
                    float heat=saturate(-profile*2.1+.24-h*.33+n.r*.64);
                    alpha=smoothstep(0,.26,heat);
                    rgb=lerp(float3(1.04,.018,.001),float3(1.6,.186,.009),saturate(heat*1.65));
                    rgb+=float3(.36,.65,.22)*smoothstep(.58,1,heat);
                    rgb*=alpha;
                }
                return half4(rgb*a,alpha*a);
            }
            ENDHLSL
        }
    }
}
