Shader "RainbowEngine/HD2DWitchCinder"
{
    Properties
    {
        [HideInInspector] _FrontLine ("Formation plane", Vector) = (0,0,0,0)
        _RiftScale ("Party height", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+113" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "FaultParticles"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _RiftScale;
                float4 _FrontLine;
            CBUFFER_END

            struct Varyings
            {
                float4 position : SV_POSITION;
                float4 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 eye : TEXCOORD2;
                half4 color : COLOR;
            };

            Varyings vert(float3 pos : POSITION, float3 normal : NORMAL, float4 uv : TEXCOORD0, float3 size : TEXCOORD1, half4 tint : COLOR)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(pos);
                float phase = 6.283*uv.w + (7.45+2.6*uv.w)*uv.y - (5.63+4.37*uv.w)*uv.z;
                float sway = smoothstep(0.08,1,uv.y)*0.232*size.x;
                world.x += (0.088*sin(uv.y*15.3-uv.z*11.5+uv.w*31))*size.x*smoothstep(0.14,0.86,uv.y);
                world.xz += sway * float2(sin(phase),cos(phase+0.41));
                // A shared sloping plane follows the line of heroes. Project
                // each complete surface to its side, including the bases.
                // A partial shift through the sprite leaves straight cut edges.
                float jet = tint.b*_RiftScale;
                float release = smoothstep(0.44,0.96,uv.z);
                world.y += jet*(0.39*release+0.22*uv.y*uv.z);
                float high = max(0.0,(world.y-_FrontLine.y)/_RiftScale);
                float plane = _FrontLine.z + (world.x-_FrontLine.x)*_FrontLine.w;
                // The knockback moves a head to the right by up to a
                // shoulder width. On a diagonal that is also a depth change.
                float back = plane + _RiftScale*(0.61+0.70*saturate(high));
                float front = plane - _RiftScale*(0.23-0.09*high);
                float nearLip = tint.r*(1-tint.b);
                // Round the transition to the limit instead of flattening the
                // leading surface into a wall. Ash remains behind the plume.
                float z = world.z + jet*(0.25*uv.y+0.29*smoothstep(0.04,0.65,uv.y));
                float w = 0.078*_RiftScale;
                float farZ = 0.5*(z+back+sqrt((z-back)*(z-back)+w*w));
                float nearZ = 0.5*(z+front-sqrt((z-front)*(z-front)+w*w));
                // Move the crest down the viewing ray so extra clearance
                // cannot lift it off the vent or push it into the damage text.
                float3 ray = -normalize(GetWorldSpaceViewDir(world));
                float3 along = ray / max(0.35, ray.z-ray.x*_FrontLine.w);
                float3 retreat = lerp(float3(0,0,1),along,smoothstep(0.06,0.53,high));
                world += tint.b * (float3(0,0,z-world.z)+retreat*(farZ-z));
                world.z = lerp(world.z,nearZ,nearLip);
                tint.a *= 1-nearLip*smoothstep(0.215,0.47,high);
                o.position = TransformWorldToHClip(world);
                o.normalWS = TransformObjectToWorldNormal(normal);
                o.eye = GetWorldSpaceViewDir(world);
                o.uv = uv;
                o.color = tint;
                return o;
            }

            float hash(float2 p)
            {
                float3 h = frac(p.xyx*float3(0.1271,0.1737,0.1317));
                h += dot(h,h.yzx+28.81);
                return frac((h.x+h.y)*h.z);
            }

            float eddy(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(cell),hash(cell+float2(1,0)),f.x),
                            lerp(hash(cell+float2(0,1)),hash(cell+1),f.x),f.y)-0.5;
            }

            // The emitter sends the age and a stable, per-particle phase.
            // One small tongue develops a hot root, forks and burns away as it rises.
            half4 frag(Varyings i) : SV_Target
            {
                float age = i.uv.z, seed = i.uv.w;
                float y = i.uv.y;
                float3 n = normalize(i.normalWS);
                float face = saturate(dot(n,normalize(i.eye)));
                float side = dot(n, float3(-0.79,0.35,-0.49));
                float x = 0.36*(i.uv.x*2-1) + 0.69*n.x;
                float2 st = float2(x+0.11*sin(9*y-age*10+seed*23),y-age*(0.99+0.26*seed));
                float d = eddy(st*float2(2.5,3.35)+41*seed);
                float f = eddy(st*float2(5.9,8.7)+d*1.36+17*seed);
                float g = eddy(st*float2(12.3,17.8)+f*1.08+63*seed);
                float rough = 0.57*d + 0.32*f + 0.11*g;
                float fade = smoothstep(0,0.061,age)*(1-smoothstep(0.57,0.99,age));
                if (i.color.r < 0.5)
                {
                    float mask = smoothstep(0.15,0.88,face+rough)*smoothstep(0,0.24,y)
                               * (1-smoothstep(0.26,0.91,y-rough));
                    float edge = saturate(1-face+rough)*saturate(1-y-age);
                    half3 ash = lerp(half3(0.018,0.008,0.039),half3(0.32,0.058,0.49),edge);
                    return half4(ash,mask*fade*i.color.a);
                }
                // Upward advection strips wisps off the twisting crest. The hot
                // interior is seen through the deep middle, never on the silhouette.
                // Long streaks follow the crest. A notch can open between the
                // two ridges, then run out through the tip as the gas thins.
                float curl = st.x+0.29*d+0.087*f+0.04*g;
                float rift = abs(curl-0.33*sin(seed*27+3.2*y));
                float fray = (1-smoothstep(0.015,0.183,rift))*smoothstep(0.35,0.77,y+0.21*f);
                float field = 0.28*face + (0.51+0.63*y)*rough + 0.099*g + 0.135 - 0.44*y*y - 0.25*fray;
                field -= smoothstep(0.31,0.96,age)*(0.47+0.23*f);
                // Flowing gaps split the crest into a leading wisp and a lower
                // tongue. Vary by particle so adjacent vents never notch together.
                float curlNoise=eddy(float2(2.6*curl+27*seed,8.6*st.y)+0.95*d);
                float gas=0.65*d+0.35*curlNoise;
                float hole=1-smoothstep(0.018,0.156,abs(0.41+age*0.83-y+0.17*gas-0.13*seed));
                float cut=smoothstep(0.28,0.71,y)*smoothstep(0.08,0.33,age);
                field -= cut*(0.32*hole+0.135*curlNoise+0.071);
                float aa = clamp(0.58*fwidth(field),0.024,0.12);
                float alpha = smoothstep(-aa,aa,field)*smoothstep(0.019,0.107,y+0.046*rough);
                alpha *= smoothstep(0.046,0.39,face)*(1-smoothstep(0.88,1,y));
                clip(alpha-0.004);
                float edge = 1-smoothstep(0.012,0.113,abs(field-0.064));
                float band = saturate(0.30 + 0.42*side + 0.37*f + 0.66*d);
                float crest=smoothstep(0.14,0.22,abs(curl+0.22*d-0.41*f));
                float3 violet = lerp(float3(0.015,0.001,0.062),float3(0.434,0.023,1.12),band*band);
                violet*=0.62+0.45*crest;
                violet += float3(0.53,0.084,1.12)*edge*(0.17+band);
                float heat = 0.732*face + 0.53*rough + 0.137*f + 0.068*g - 0.704*y - 0.14*fray
                           - 0.183*age + 0.13*(seed-0.5) + 0.084*(1-crest);
                float3 jade = lerp(float3(0.001,0.213,0.087),float3(0.026,1.43,0.39),smoothstep(0.29,0.49,heat));
                jade += float3(0.57,1.2,0.62)*smoothstep(0.51,0.76,heat);
                // Restrict the hottest seams to rising folds. Keep the valleys
                // dark enough for individual tongues to read at party scale.
                float seam = 1-smoothstep(0.008,0.047,abs(heat-0.327));
                jade += float3(0.19,0.61,0.23)*seam*smoothstep(-0.11,0.24,d+f);
                violet += float3(0.52,0.17,0.74)*edge*smoothstep(0.14,0.4,f);
                float streak = 1-smoothstep(0.012,0.076,abs(curl+0.3*d-0.44));
                violet+=float3(0.48,0.061,0.82)*streak*smoothstep(0.05,0.51,face+rough);
                float3 c = lerp(violet,jade,smoothstep(0.281,0.336,heat));
                float skin=1-smoothstep(0.007,0.049,abs(field-0.058));
                c+=float3(0.53,0.16,0.74)*skin*saturate(0.49+gas)*cut;
                c+=float3(0.114,0.69,0.24)*(1-smoothstep(0.013,0.048,abs(heat-0.34)))*crest;
                float root = smoothstep(0.34,0.64,heat)*(1-smoothstep(0.09,0.43,age));
                c+=float3(0.32,0.68,0.27)*root;
                // Keep the advancing rim cooler than the core.
                c=lerp(c,float3(0.063,0.003,0.147),0.63*(1-smoothstep(0.09,0.24,face)));
                alpha *= lerp(1,0.47+0.53*smoothstep(0.075,0.32,y+0.16*d),i.color.b);
                alpha *= 0.973-0.36*smoothstep(0.58,0.94,y-0.24*rough);
                // A narrow jade seam on the near edge, with a violet crest.
                // Keep the shadow between the two lips of the fissure.
                c *= lerp(0.77+0.22*seam,0.83+0.12*seam,i.color.b);
                return half4(c,alpha*fade*i.color.a*(1-0.31*smoothstep(0.32,0.78,age)));
            }
            ENDHLSL
        }
    }
}
