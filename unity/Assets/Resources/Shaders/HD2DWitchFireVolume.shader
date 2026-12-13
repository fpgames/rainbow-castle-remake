Shader "RainbowEngine/HD2DWitchFireVolume"
{
    Properties
    {
        [NoScaleOffset] _FlowField ("Velocity lattice", 3D) = "" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent+95" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "FireVolume"
            Tags { "LightMode"="UniversalForward" }
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local_fragment _ WITCH_WING_FIRE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE3D(_FlowField);
            SAMPLER(sampler_FlowField);
            CBUFFER_START(UnityPerMaterial)
                float4 _FieldSize;
                float4 _FieldCenter;
                float4 _Burn;
                float4 _WingWake[9];
            CBUFFER_END

            struct VertexOut
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 local : TEXCOORD1;
            };

            VertexOut vert(float3 p : POSITION)
            {
                VertexOut o;
                o.world = TransformObjectToWorld(p);
                o.position = TransformWorldToHClip(o.world);
                o.local = p;
                return o;
            }

            float4 noise3(float3 p)
            {
                float3 f = frac(p);
                float3 cell = floor(p) + f*f*(3-2*f);
                return SAMPLE_TEXTURE3D_LOD(_FlowField, sampler_FlowField, (cell+0.5)/64, 0) - 0.5;
            }

            float2 turn(float2 p, float angle)
            {
                float sn,cs;
                sincos(angle,sn,cs);
                return float2(cs*p.x-sn*p.y, sn*p.x+cs*p.y);
            }

            #if defined(WITCH_WING_FIRE)
            // Signed distance and age along an advected tongue of gas.
            float2 sectionOfWake(float3 p, float4 a, float4 b, float start, float end)
            {
                float3 ab = b.xyz-a.xyz;
                float f = saturate(dot(p-a.xyz,ab)/max(0.00001,dot(ab,ab)));
                float skin = lerp(a.w,b.w,f) - length(p-a.xyz-f*ab);
                return float2(skin,lerp(start,end,f));
            }

            float2 joinGas(float2 a, float2 b)
            {
                float mix = saturate(0.5+1.57*(b.x-a.x));
                float2 gas = lerp(a,b,mix);
                gas.x += 0.318*mix*(1-mix);
                return gas;
            }

            float2 tongue(float3 p, float4 a, float4 mid, float4 tip)
            {
                // Round the elbow of the wake without touching the source.
                float4 m = mid*0.5+0.25*(a+tip);
                m.w = mid.w;
                return joinGas(sectionOfWake(p,a,m,0,0.46),sectionOfWake(p,m,tip,0.46,1));
            }

            float4 wingFire(float3 p)
            {
                float t = _Burn.x;
                float3 root = _WingWake[6].xyz;
                float3 q = p-root;
                // Keep the early out conservative as the two sides fold.
                float r = max(_WingWake[0].w,_WingWake[3].w) + 1.66;
                float2 nearA = sectionOfWake(p,_WingWake[0],_WingWake[2],0,1);
                float2 nearB = sectionOfWake(p,_WingWake[3],_WingWake[5],0,1);
                float2 nearC = sectionOfWake(p,_WingWake[6],_WingWake[8],0,1);
                if (max(nearC.x,max(nearA.x,nearB.x))<-r) return 0;
                // Shear cool gas away from the vein. Feed fresh hot gas
                // through a much narrower channel inside the torn edge.
                float3 flow = float3(q.x,q.z,q.y-6.43*t);
                float4 fold = noise3(flow*float3(0.95,0.98,0.68)+float3(0.41*t,-0.37*t,0));
                float4 eddy = noise3(flow*float3(2.25,2.67,1.16)+1.37*fold.zxy+float3(-1.27*t,0.19*t,0));
                float loose = smoothstep(0.14,2.68,length(q));
                float3 warped = p + (0.16+0.61*loose)*fold.xzy + (0.126+0.195*loose)*eddy.zyx;
                float2 a = tongue(warped,_WingWake[0],_WingWake[1],_WingWake[2]);
                float2 b = tongue(warped,_WingWake[3],_WingWake[4],_WingWake[5]);
                float2 c = tongue(warped,_WingWake[6],_WingWake[7],_WingWake[8]);
                // Join the three tongues along the torn membrane. The roots
                // form a single broken arc even as the wing rolls edge-on.
                float2 left = sectionOfWake(warped,_WingWake[0],_WingWake[6],0,0);
                float2 right = sectionOfWake(warped,_WingWake[3],_WingWake[6],0,0);
                float2 foot = joinGas(left,right);
                foot.x -= 0.13+0.20*eddy.y;
                float2 gas = joinGas(joinGas(a,b),joinGas(c,foot));
                if (gas.x < -0.52) return 0;
                float age = gas.y;
                float4 curl = noise3(flow*float3(5.4,5.8,1.94) + 0.89*eddy.ywx+1.97*fold.xzw);
                float rift = 0.79*fold.x+0.46*eddy.y+0.29*curl.w;
                float d = gas.x+rift*(0.46+0.50*age)-0.069*age;
                // Scallop the trailing edge into filaments. The outer gas
                // burns indigo; the translucent center contains a jade vein.
                float slit = smoothstep(0.027,0.34,eddy.w+0.54*curl.x-0.28*fold.w);
                d -= slit*(0.13+0.32*age);
                float outer = smoothstep(-0.041,0.023,d);
                float hotD = d - 0.21 - 0.18*age + 0.29*eddy.x + 0.19*curl.z;
                float hot = smoothstep(0.0,0.067,hotD);
                float lip = (1-smoothstep(0.013,0.092,abs(hotD)))*smoothstep(0,0.143,d);
                float thread = smoothstep(0.046,0.14,hotD+0.26*curl.y+0.49*eddy.z-0.161);
                float3 rgb = lerp(float3(0.034,0.012,0.195),float3(0.008,0.37,0.78),
                    saturate(0.39+0.78*fold.z+0.41*eddy.x));
                rgb += float3(0.02,0.48,1.16)*(1-smoothstep(0.002,0.043,abs(d-0.021)))*(0.68+0.65*curl.x);
                rgb = lerp(rgb,float3(0.008,1.00,0.54)+float3(0.08,0.36,0.49)*fold.z,hot);
                rgb += float3(0.01,0.57,0.78)*lip+thread*float3(0.21,1.16,0.71);
                float density = outer*(1.26+2.9*lip+hot*2.35+2.4*thread)*(1-smoothstep(0.74,1.0,age));
                return float4(rgb,density);
            }
            #endif

            // The base fills out as the hand opens. Only the hot upper column
            // bends freely. A slower wave near the root feeds the rising tip.
            float4 spirit(float3 p)
            {
                float t = _Burn.x, burn = _Burn.y;
                float phase = t*8.2 + 0.26*sin(11.7*t);
                float height = lerp(1.86,3.84+0.25*sin(phase)+0.13*cos(phase*1.67),burn);
                float u = p.y/height;
                if (u < 0 || u > 1.08) return 0;
                float lift = smoothstep(0.19,0.94,u)*burn;
                float2 bend = float2(0.51*sin(7.64*u-phase)-0.155+0.081*sin(13.1*u-1.34*phase),0.438*cos(7.24*u-phase));
                // Lag the shoulder behind the tip. The flame bends twice while
                // the lower mass rests over the finger pads.
                bend.x += 0.137*sin(13.2*u-1.24*phase+1.3);
                float2 xz = p.xz - lift*bend;

                // Skip empty air before the lattice lookups. Keep a conservative
                // margin around the turning flank and the lofted tip.
                if (dot(p.xz,p.xz)>2.96) return 0;
                float3 flow = float3(xz,p.y-4.8*t);
                float4 a = noise3(flow*1.09+8);
                float4 b = noise3(flow*2.56+0.82*a.xyz-float3(0,0,t*3.4));
                // Fine eddies travel with the rising gas. Their transverse scale
                // is smaller, so the edges fray into wisps, not round holes.
                float4 eddy = noise3(flow*float3(6.1,6.1,3.3) + 1.65*a.xyz + 0.94*b.zxy);
                float turbulence = 0.55*a.x+0.39*b.y+0.12*eddy.y;
                // Advect the grooves up the flame without disturbing its foot.
                xz -= (0.043 + 0.18*lift)*a.zw;
                float3 curl = noise3(flow*float3(8.4,8.4,2.57) + 2.1*a.zwx + 0.96*eddy.yzx).xyz;
                xz -= (0.043+0.063*lift)*eddy.xy;
                float dist = length(xz);
                float2 radial = xz / max(0.129,dist);
                float2 spin = turn(radial, 3.8*t-4.1*u + 0.28*a.x);

                // Join a rounded lower lobe to a narrow, curving tongue. The
                // taper starts at full width and tightens above the shoulder.
                float lower = saturate(1-u/0.283);
                float upper = saturate((u-0.283)/0.717);
                float radius = 0.932*sqrt(1-lower*lower)*(1-upper*upper*(2-upper))*(1-0.475*upper);
                radius *= 1 + 0.115*spin.x*spin.y + 0.15*a.w;
                // Radial displacement must vanish with the cross-section.
                // Otherwise a positive eddy leaves a flat cap on the tip.
                float taper = 1-smoothstep(0.67,1.0,u);
                float plume = radius - dist + (0.315+0.48*lift)*turbulence*taper;
                // A shallow moving notch gives the tip a changing silhouette
                // without breaking the continuity of the glowing base.
                float ridge = spin.x + 0.28*b.x - 0.38*a.z;
                float seam = 1-smoothstep(0.0,0.33,abs(ridge-0.22));
                float strip = smoothstep(0.21,0.52,u)*(1-smoothstep(0.66,0.92,u));
                plume -= seam*strip*(0.245+0.21*a.y);
                plume += (0.054+0.085*strip)*curl.y*taper;
                // Open a breathing slot where the side lick peels away.
                float cleft = 1-smoothstep(0.022,0.17,abs(xz.x+0.53-0.21*a.x+0.076*b.z));
                plume -= cleft*strip*(0.17+0.13*b.w);

                // One smaller tongue rolls out of the flank, turning in depth.
                // Keep its low end inside the body to avoid a detached streak.
                float head = 0.603 + 0.142*sin(phase*0.91);
                float v = saturate((u-0.16)/(head-0.16));
                // Sweep the short tongue round the shoulder, keeping the
                // inside of the fold open to the fire at the centre.
                float wrap = 0.49 + 0.26*sin(4.57*t-0.8) - 1.23*v + 0.18*a.x;
                float2 sideAxis = turn(p.xz,wrap);
                float offset = 0.632+0.468*sin(2.96*v)+0.125*a.y+0.086*b.x;
                float fork = 0.218*(1-v*v) - length(sideAxis-float2(offset,0.105*sin(v*6))) + 0.101*b.w;
                fork = min(fork, min(u-0.16,head-u)*2.7) - (1-burn);
                // A thin lick peels away on the opposite side of the flame.
                // Both ends taper into the moving volume, not a screen overlay.
                float w = saturate((u-0.24)/0.39);
                float2 peel = turn(p.xz,0.34*sin(phase*0.62)-0.93*w+0.42);
                float lick = 0.144*sin(3.14159*w) - length(peel-float2(-0.83-0.219*sin(4.93*w),0.13*a.y));
                lick += 0.055*b.z - (1-burn);
                lick = min(lick, min(u-0.24,0.63-u)*2.2);
                float body = max(plume,max(fork,lick))
                    + (0.064+0.092*lift)*taper*eddy.x;
                // A cool eddy can pinch a thread free. Its lighting still
                // comes from the same 3D density field when viewed edge-on.
                body -= max(0,0.57*curl.x+0.35*eddy.z-0.077)*strip;
                if (body < -0.039) return 0;

                // The core has its own rising front. Keep a darker crescent
                // under it and a thinner, brighter lip on the leading shoulder.
                float h = p.y - lerp(0.82,1.04,burn);
                float2 center = xz + 0.113*a.xy + 0.081*b.xy - 0.13*lift*bend;
                // A hot seed feeds the moving inner edge, leaving a band of
                // emerald between the highlight and the violet shell.
                float root = length(float3(center*float2(1.03,1.04),h*0.88));
                float pearl = root - 0.086*b.z - 0.046*eddy.w;
                float taperGreen = smoothstep(0.13,1.69,h);
                float2 inner = center + 0.094*a.wx + 0.126*b.xy + 0.09*curl.zy;
                inner.x += 0.145*sin(h*4.25-phase*0.86)*taperGreen;
                float stream = 0.374-length(inner)-taperGreen*0.37 + 0.282*b.z+0.156*eddy.z;
                stream = min(stream,h+0.24);
                float green = min(max(0.567-pearl+0.158*b.w+0.106*eddy.y,stream),plume-0.148+0.077*b.y);
                float jade = smoothstep(-0.024,0.034,green);
                float wick = length(inner) + 0.148*abs(h) + 0.6*max(-h,0.0) + 0.18*b.x;
                float white = max(1-smoothstep(0.066,0.311,pearl),
                    0.83*(1-smoothstep(0.037,0.2,wick))*jade);
                float hot = smoothstep(0.024,0.321,green+0.09*turbulence);
                float lip = 1-smoothstep(0.012,0.098,abs(body-0.078));
                float side = dot(radial,float2(-0.88,-0.47));
                float fold = spin.x + 0.41*a.y + 0.33*b.z+0.23*eddy.z;
                float crest = smoothstep(-0.15,0.12,fork-plume);
                float groove = abs(spin.y-0.43*spin.x+0.46*a.w+0.19*b.w);
                float band = saturate(0.401+0.33*side+0.36*fold+0.67*turbulence+0.25*crest-0.23*seam);
                float strandLight = 1-smoothstep(0.016,0.183,abs(fold-0.38));
                float3 violet = lerp(float3(0.009,0.0003,0.039),float3(0.247,0.009,0.728),band*band);
                violet += float3(0.8,0.167,1.2)*lip*strandLight;
                violet += float3(0.25,0.047,0.51)*lip*smoothstep(0.24,0.97,side+0.31*b.x);
                violet += float3(0.61,0.078,0.77)*lip*max(smoothstep(0.91,1.16,-fold), (1-smoothstep(0.02,0.166,groove))*(0.58+0.42*crest));
                float3 core = lerp(float3(0.001,0.39,0.099),float3(0.008,1.98,0.404),hot);
                core += float3(0.127,0.74,0.241)*(1-smoothstep(0.016,0.088,abs(green-0.103)));
                float edgeHeat = 1-smoothstep(0.012,0.061,abs(green-0.048));
                float vein = smoothstep(-0.014,0.16,abs(green-0.158+0.102*eddy.w));
                core *= (0.67 + 0.26*fold + 0.37*b.x + 0.24*eddy.z)*(0.48+0.52*vein);
                core += float3(0.154,1.67,0.43)*edgeHeat*(0.53+0.63*band);
                float filament = abs(spin.y + 0.34*a.y + 0.19*b.y - 0.56*spin.x);
                violet += float3(0.71,0.163,1.17)*lip*(1-smoothstep(0.022,0.124,filament));
                // Preserve a slender illuminated edge around the turning fold.
                violet *= 0.76 + 0.29*side + 0.32*seam + 0.46*eddy.w;
                float hotFringe = smoothstep(0.06,0.38,eddy.y+0.43*b.w);
                violet += float3(0.69,0.134,0.81)*lip*hotFringe*(0.12+0.76*band);
                float veinlet = 1-smoothstep(0.008,0.067,abs(0.34*curl.y+0.22*eddy.x+0.56*b.y+0.37*spin.x-0.35));
                violet += float3(0.91,0.198,1.44)*veinlet*lip*(0.51+band);
                float3 rgb = lerp(violet,core,jade) + float3(1.93,3.01,1.83)*white;
                float rim = smoothstep(0.692,1.02,dist+abs(h)*0.134 + 0.17*turbulence + 0.12*fold);
                rim = max(rim, smoothstep(0.508,0.794,u));
                rim = max(rim,1-smoothstep(0.058,0.17,u));
                float density = smoothstep(-0.021,0.032,body)*(4.6+3.8*band+3.42*lip);
                density *= lerp(0.018,1.43,rim);
                density += (jade*(2.38+1.29*edgeHeat) + white*5.93)*smoothstep(-0.026,0.059,body);
                return float4(rgb,density*smoothstep(0,0.022,u)*(1-smoothstep(0.94,1.05,u)));
            }

            half4 frag(VertexOut i, out float firstDepth : SV_Depth) : SV_Target
            {
                // From the far face, follow the viewing ray to the nearest face
                // and clamp the interval against the opaque world (including sprites).
                float3 toEye = GetWorldSpaceNormalizeViewDir(i.world);
                float3 dir = mul((float3x3)unity_WorldToObject, toEye);
                float3 exits = (0.5 - sign(dir)*i.local) / max(abs(dir), 1e-6);
                float front = min(exits.x,min(exits.y,exits.z));
                front = min(front, distance(i.world, GetCameraPositionWS()));
                float2 uv = GetNormalizedScreenSpaceUV(i.position);
                float raw = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    raw = lerp(UNITY_NEAR_CLIP_VALUE,1,raw);
                #endif
                float3 scene = ComputeWorldSpacePosition(uv,raw,UNITY_MATRIX_I_VP);
                float back = max(0,dot(scene-i.world,toEye));
                if (front <= back) discard;
                float3 start = _FieldCenter.xyz + (i.local+front*dir)*_FieldSize.xyz;
                float3 path = (back-front)*dir*_FieldSize.xyz;
                float travel = length(path);
                // A closer camera resolves the spacing between samples at a
                // grazing angle. Increase density with the projected field width.
                float width = length(mul((float3x3)unity_ObjectToWorld, float3(1,0,0)));
                float depth = max(0.01,-TransformWorldToView(TransformObjectToWorld(float3(0,0,0))).z);
                float pixels = 0.5*_ScreenParams.y*UNITY_MATRIX_P._m11*width/depth;
                int steps = (int)clamp(0.63*pixels,80,312);
                float ds = travel / steps;
                float3 delta = path / steps;
                // Fixed screen-space substep offsets break up grazing-angle bands.
                float3 seed = frac(i.position.xyx*float3(0.1031,0.11369,0.13787));
                seed += dot(seed,seed.yzx+19.19);
                float jitter = 0.41+0.18*frac((seed.x+seed.y)*seed.z);
                float3 p = start + jitter*delta;
                float3 light = 0;
                float trans = 1;
                float surface = 0;
                [loop]
                for (int j=0; j<steps; j++,p+=delta)
                {
                    #if defined(WITCH_WING_FIRE)
                        float4 gas = wingFire(p);
                    #else
                        float4 gas = spirit(p);
                    #endif
                    float absorb = 1-exp2(-gas.a*ds);
                    // Keep the core luminous through the violet vapour.
                    // A hot source contributes light beyond the first scattering layer.
                    float glow = smoothstep(0.19,0.81,gas.g);
                    float energy = lerp(trans,pow(trans,0.43),glow);
                    light += energy*absorb*gas.rgb;
                    if (trans > 0.72) surface = (j+jitter)/steps;
                    trans *= 1-absorb;
                    if (trans<0.006) break;
                }
                // Hardware depth still contains alpha-tested pixels from actors
                // rendered after a pipeline depth copy. Test the visible gas front.
                float4 hit = TransformWorldToHClip(i.world + toEye * lerp(front,back,surface));
                firstDepth = hit.z/hit.w;
                #if defined(SHADER_API_GLCORE) || defined(SHADER_API_GLES3)
                    firstDepth = 0.5*firstDepth + 0.5;
                #endif
                #if defined(WITCH_WING_FIRE)
                return half4(light,1-trans)*_Burn.z;
                #else
                // Keep a green gap between the hot seed and the violet shell
                // after the scene's tone mapper compresses the highlights.
                float emerald=smoothstep(0.25,0.85,light.g)*(1-smoothstep(1.08,1.83,light.r));
                light.r *= 1-0.39*emerald;
                light.b *= 1-0.53*smoothstep(0.18,0.8,light.g)*(1-smoothstep(0.72,1.15,light.r));
                return half4(light,1-trans)*_Burn.z;
                #endif
            }
            ENDHLSL
        }
    }
}
