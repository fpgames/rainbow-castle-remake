using System.Collections;
using UnityEngine;

namespace RainbowEngine.Unity.Battle
{
    public sealed partial class HD2DBattleVfxSystem
    {
        private static readonly Color FlameHeart = new Color(0.38f,2.22f,0.73f);
        private static readonly Color Basalt = new Color(0.021f,0.004f,0.049f);

        // One fissure follows the real formation. Every visible target is on the fault
        // even when members are missing or standing on different depth planes.
        public void PlayFirstHellfire(Vector3[] feet, float height, float speed, float hit, HD2DBattleStage stage, float windup)
        {
            if (feet.Length==0) return;
            System.Array.Sort(feet,(a,b)=>a.x.CompareTo(b.x));
            float h = Mathf.Clamp(height,0.76f,2.3f);
            Vector3 origin = (feet[0]+feet[feet.Length-1])*0.5f;
            for (int i=0;i<feet.Length;i++) feet[i]=(feet[i]-origin)/h;
            StartCoroutine(VolcanicRift(feet,origin,h,speed,Mathf.Max(0,hit),stage,windup));
        }

        private static Vector3 Fault(Vector3[] feet, float x)
        {
            if (feet.Length==1) return feet[0]+Vector3.right*(0.65f*x);
            float u = (x+1)*0.5f*(feet.Length-1);
            int i = Mathf.Clamp(Mathf.FloorToInt(u),0,feet.Length-2);
            return Vector3.LerpUnclamped(feet[i],feet[i+1],u-i);
        }

        // The line recedes in depth. A stone launched from a nearer actor can
        // cross another actor when it leans sideways. Resolve depth at the swept X,
        // allowing for the tilt of the character plane and the stagger on impact.
        private static float BackPlane(Vector3[] feet, Vector3 p)
        {
            float z = feet[0].z;
            for (int i=1;i<feet.Length;i++)
            {
                float f = Mathf.InverseLerp(feet[i-1].x,feet[i].x,p.x);
                z = Mathf.Lerp(feet[i-1].z,feet[i].z,f);
                if (f<1) break;
            }
            return z+0.48f+0.24f*p.y;
        }

        // Keep the same rock edges while the crack grows. Each branch and
        // each particle samples this path, including on a staggered formation.
        private static Vector3 Fracture(Vector3[] feet, float x)
        {
            float sample=(x+1.5f)*22;
            int i=Mathf.FloorToInt(sample);
            float cut=Mathf.Lerp(Scatter(i,71),Scatter(i+1,71),sample-i);
            Vector3 p=Fault(feet,x);
            p.z+=0.35f*(cut-0.5f)+0.141f*Mathf.Sin(x*13)-0.072f;
            p.y+=0.009f;
            return p;
        }

        private static void Crack(WitchGeometry g, Vector3[] feet, float t, float hit)
        {
            float u=t-hit;
            float phase=t/Mathf.Max(0.01f,hit);
            float reach=Mathf.SmoothStep(0,1,phase*1.59f);
            float close=Mathf.SmoothStep(1,0,(u-0.46f)/0.61f);
            float heat=Mathf.SmoothStep(0,1,(phase-0.32f)*1.74f)*Mathf.SmoothStep(1,0,(u-0.24f)/0.66f);
            float burst=Mathf.Exp(-102*(u-0.054f)*(u-0.054f));
            if (reach<0.001f || close<0.002f) return;
            Color coal = new Color(0.014f,0.004f,0.023f,close);
            Color rim = new Color(0.078f+0.34f*heat,0.017f+0.049f*heat,0.14f+0.64f*heat,close);

            for (int j=0;j<24;j++)
            {
                float x=2.32f*((j+Scatter(j,17))/24f-0.5f);
                float open=Mathf.SmoothStep(0,1,(reach-0.69f*Mathf.Abs(x))*4.1f);
                if (open<=0) continue;
                Vector3 start=Fracture(feet,x);
                Vector3 dir=Orbit(1.57f+3.14f*(j%2)+1.4f*(Scatter(j,8)-0.5f),0.79f+1.17f*Scatter(j,5),0);
                for (int layer=0;layer<2;layer++)
                for (int k=0;k<=6;k++)
                {
                    float q=k/6f;
                    Vector3 pos=start+dir*(open*q);
                    pos.x+=0.25f*(Scatter(j*13+k,9)-0.5f)*Mathf.Min(1,q*6);
                    float tip=(1-q*q)*(0.44f+0.61f*Scatter(13*j+k,3));
                    Vector3 w=Vector3.right*(tip*(layer==0?0.052f:0.021f)*close);
                    Color c=layer==0 ? coal : Color.Lerp(WitchJade,rim,q*q);
                    c.a*=0.65f;
                    if (layer!=0) c.a*=heat*(1-q*q)*Mathf.SmoothStep(0,1,1.45f-q);
                    g.Pair(pos-w,pos+w,q,2,c);
                }
            }
            // Split slabs with shaded outside faces and a bright underside.
            for (int j=0;j<36;j++)
            {
                float x=2.32f*(j/35f-0.5f);
                float side=(j%2)==0?1:-1;
                float open=Mathf.SmoothStep(0,1,(reach-Mathf.Abs(x)*0.72f)*6)*close;
                float r=Scatter(j,4);
                if (open<=0) continue;
                var p=Fracture(feet,x);
                var axis=Vector3.right*(0.028f+0.061f*r);
                var lip=p+Vector3.forward*(side*open*(0.063f+0.14f*r));
                var tip=lip+Vector3.forward*(side*open*(0.095f+0.14f*Scatter(j,21)));
                lip.y+=open*(0.021f+0.068f*r)*(0.51f+burst*0.59f);
                var edge=Color.Lerp(rim,coal,r);
                edge.a*=0.79f;
                g.Pair(tip-axis*0.27f,tip+axis*0.48f,0,2,coal);
                g.Pair(lip-axis,lip+axis,0.62f,2,edge);
                edge=Color.Lerp(coal,new Color(0.42f,0.083f,1.33f,close),heat*(0.56f+0.43f*r));
                g.Pair(p-axis*0.71f,p+axis*0.78f,1,2,edge);
            }

            for (int layer=0;layer<3;layer++)
            for (int k=0;k<=64;k++)
            {
                float q=k/64f;
                float x=(q-0.5f)*2.56f;
                float open=Mathf.SmoothStep(0,1,(reach-0.72f*Mathf.Abs(x))*6);
                var p=Fracture(feet,x);
                float edge=1-Mathf.SmoothStep(0,1,(Mathf.Abs(x)-0.96f)*3.13f);
                float width=(0.058f+0.155f*burst+0.054f*heat)*(0.27f+1.11f*Scatter(k,7))*open*close*edge;
                var w=Vector3.forward*(width*(layer==0?1.33f:layer==1?0.88f:0.38f));
                float run=Mathf.SmoothStep(0,1,(phase-0.41f-0.43f*Mathf.Abs(x))*7);
                Color inner=Color.Lerp(WitchViolet,FlameHeart,run*heat*(0.63f+0.37f*Scatter(k,32)));
                // A hot lip under the moving jet cools inward after the burst.
                inner*=1+0.88f*burst+0.26f*heat;
                inner.a=close;
                Color c=layer==0 ? coal : layer==1 ? new Color(0.32f,0.023f,0.92f) : inner;
                if (layer>0) c.a*=heat*Mathf.SmoothStep(0,1,(phase-0.29f-0.39f*Mathf.Abs(x))*4.8f);
                // Hot pockets follow the opening fault. Charred gaps
                // between the pockets break up the line across the boots.
                float pocket = 0.31f+0.69f*Scatter(k,31);
                c.a*=open*(layer==0 ? 0.74f : Mathf.Lerp(pocket,0.96f,burst));
                g.Pair(p-w,p+w,q,2,c);
            }
        }

        // Dull reflected light follows each vent along the tilted ground, even
        // under the front row where the taller, depth-tested flames are hidden.
        private static void VentLight(WitchGeometry g, Vector3[] feet, float peak)
        {
            for (int j = -4; j <= 4; ++j)
            {
                float x = 0.273f*j;
                float t = peak + 0.17f - 0.088f*Mathf.Abs(x);
                if (t <= 0 || t > 1.1f) continue;
                float heat = Mathf.SmoothStep(0,1,t*4.9f) * Mathf.SmoothStep(1,0,(t-0.30f)/0.76f);
                float wave = Mathf.Exp(-103*(t-0.275f)*(t-0.275f));
                Vector3 p = Fault(feet,x) + Vector3.up*0.028f;
                Vector3 z = Vector3.forward*(1.21f + 0.48f*wave);
                Vector3 w = Vector3.right*1.36f;
                Color c = Color.Lerp(new Color(0.39f,0.023f,0.78f), FlameHeart, wave*0.46f);
                g.Fleck(p,w,z,c,0.19f*heat,3);
                float residual = Mathf.SmoothStep(0, 1, t*3.3f) * Mathf.SmoothStep(1, 0, (t-0.57f)/0.53f);
                g.Fleck(p,w*0.49f,z*0.41f,FlameHeart,(0.21f+0.13f*wave)*residual,3);
                // Cracked rock remains visible through the thin ground glow.
                float a=Scatter(j,14)*6.28f;
                var rock=Orbit(a,0.85f+0.33f*Scatter(j,11),0);
                var transverse=new Vector3(-rock.z,0,rock.x);
                g.Fleck(p,rock,transverse,Color.white,heat*(0.43f+0.28f*wave),15);
                g.Glow(p + Vector3.forward*0.51f + Vector3.up*0.54f,0.84f,WitchViolet,(0.047f + 0.046f*wave)*heat);
            }
        }

        // A short pressure front follows the cracking floor. Broken plates lift,
        // turn to show a hot underside, then fall back through the dimming seam.
        private static void Ejecta(WitchGeometry g, Vector3[] feet, float peak)
        {
            if (peak<0) return;
            float blast=Mathf.Clamp01(peak/0.29f);
            float impact=Envelope(blast,0.19f);
            var center=Fault(feet,0)+Vector3.up*0.32f;
            if (blast<1)
            {
                // Uneven incandescent spalls, fanning from the crack at contact.
                for (int j=0;j<28;j++)
                {
                    float x=2*Scatter(j,14)-1;
                    float u=Mathf.Clamp01((blast-0.24f*Mathf.Abs(x))*1.34f);
                    if (u<=0 || u>=1) continue;
                    float angle=(x>0 ? 0 : 3.14159f)+(x>0 ? 1 : -1)*(0.1f+1.04f*Scatter(j,7));
                    Vector3 d=Axis(angle);
                    d.z=(Scatter(j,12)-0.5f)*0.82f;
                    float r=0.52f+0.72f*Scatter(j,4);
                    var pos=Fracture(feet,x)+Vector3.up*0.013f;
                    var tail=pos+d*(r*u*u);
                    var tip=pos+d*(r*u*(2-u));
                    Color c=Color.Lerp(WitchViolet,FlameHeart,Scatter(j,8));
                    Spark(g,tip,d*2,0.024f,c,Envelope(u));
                    Vector3 w=Vector3.Cross(d,Vector3.forward)*(0.005f+0.011f*Scatter(j,5))*impact;
                    c.a=0.86f*Envelope(u);
                    g.Pair(tail,tail,0,2,c);
                    g.Pair((tail+tip)*0.5f-w,(tail+tip)*0.5f+w,0.50f,2,c);
                    g.Pair(tip,tip,1,2,c);
                }
                g.Glow(center,0.64f,FlameHeart,0.18f*impact);
            }
            for (int i=0;i<229;i++)
            {
                bool rock=i<26;
                float x=Scatter(i,3)*2.15f-1.075f;
                float r=Scatter(i,4);
                bool drift = i>=175;
                float delay = drift ? 0.26f+0.33f*r : 0.102f*Mathf.Abs(x)+0.074f*r;
                float u=(peak-delay)/((drift ? 0.32f : 0.48f)+(drift ? 0.18f : 0.41f)*Scatter(i,13));
                if (u<=0 || u>=1) continue;
                float sign=x<0 ? -1 : 1;
                float speed=0.45f+1.72f*Scatter(i,8);
                float height=rock ? 0.56f+1.32f*r : drift ? 0.16f+0.71f*r : 0.59f+2.08f*r;
                if (drift) speed *= 0.57f;
                float lift=u*(1-u)*4;
                var p=Fracture(feet,x)+new Vector3(sign*u*speed,0.034f+lift*height,
                    0.095f+(Scatter(i,7)-0.5f)*(0.56f+1.11f*u));
                float e=Envelope(u,0.18f);
                if (rock)
                {
                    p.z=Mathf.Max(p.z,BackPlane(feet,p));
                    float angle=2.4f*i+u*(3f+5f*r);
                    Vector3 d=Axis(angle)*(0.032f+0.047f*r);
                    Vector3 n=Vector3.Cross(Vector3.forward,d)*(0.47f+0.23f*Mathf.Sin(9*u+i));
                    Color stone=Color.Lerp(Basalt,WitchViolet,0.44f*Mathf.Sin(angle)*Mathf.Sin(angle));
                    stone.a=e;
                    g.Pair(p-d,p-d*0.59f+n,0,2,stone);
                    g.Pair(p+d*0.21f-n,p+d*0.48f+n,0.51f,2,stone);
                    g.Pair(p+d*1.06f,p+d,1,2,stone);
                    var c=Color.Lerp(WitchViolet,FlameHeart,0.54f+0.45f*Mathf.Cos(angle));
                    c.a=e;
                    g.Pair(p-d,p-d,0,2,c);
                    g.Pair(p+d*0.21f-n,p+d*0.22f-n*0.49f,0.51f,2,c);
                    g.Pair(p+d,p+d,1,2,c);
                }
                else
                {
                    var v=new Vector3(sign*speed,(1-2*u)*4*height,0);
                    var dir=v.normalized*(1+Mathf.Min(4.4f,0.59f*v.magnitude));
                    float size = 0.008f + 0.014f*Scatter(i,12);
                    Color fuel = i%3==0
                        ? Color.Lerp(new Color(1.75f,0.61f,2.56f),WitchViolet,u)
                        : Color.Lerp(new Color(0.49f,2.32f,0.86f),new Color(0.11f,0.36f,0.29f),u*u);
                    Vector3 w = new Vector3(-dir.y,dir.x,0).normalized*size;
                    if (i%5 == 0) g.Glow(p,size*4.7f,fuel,0.24f*e);
                    g.Fleck(p,dir*size,w,fuel,e,12);
                }
            }
        }

        // Closed surface for one rising tongue. UV.x stores the cross-section
        // coordinate instead of longitude, so the flow cannot tear at a UV seam.
        internal static Mesh BuildWitchFlameMesh()
        {
            const int sides = 16, rings = 20;
            const int tip = rings*sides+1;
            var positions = new Vector3[tip+1];
            var uv = new Vector2[tip+1];
            var indices = new int[rings*sides*6];
            int index = 0;
            for (int row = 0; row <= rings+1; ++row)
            {
                float y = row / (rings+1f);
                // Carry the mass above the vent before narrowing to a tip.
                float baseY = Mathf.Clamp01(1-y/0.257f);
                float taper = Mathf.Clamp01((y-0.257f)/0.743f);
                float radius = 0.456f * Mathf.Sqrt(1-baseY*baseY)
                    * (1-taper*taper*(2-taper)) * (1-0.33f*taper);
                var axis = new Vector3(0.106f*y*Mathf.Sin(7*y), y-0.092f, 0.092f*y*Mathf.Cos(6*y));
                if (row == 0 || row > rings)
                {
                    int pole = row == 0 ? 0 : tip;
                    positions[pole] = axis;
                    uv[pole] = new Vector2(0.5f,y);
                    continue;
                }
                for (int k = 0; k < sides; ++k)
                {
                    int i = 1+(row-1)*sides+k;
                    int next = 1+(row-1)*sides+(k+1)%sides;
                    float a = 2*Mathf.PI*k/sides;
                    float ripple = radius * (1+0.094f*Mathf.Cos(a*3-y*7));
                    positions[i] = axis + ripple * new Vector3(Mathf.Cos(a),0,0.97f*Mathf.Sin(a));
                    uv[i] = new Vector2(0.5f+0.5f*Mathf.Cos(a), y);
                    indices[index++] = row == 1 ? 0 : next-sides;
                    indices[index++] = i;
                    indices[index++] = next;
                    indices[index++] = i;
                    indices[index++] = row == rings ? tip : i+sides;
                    indices[index++] = next;
                }
            }
            var mesh = new Mesh { name="Witch flame", vertices=positions, uv=uv, triangles=indices };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Shuriken advances on the attack clock, so hit stops and speed changes
        // affect the flame, the fracture and the flying debris together.
        private sealed class FaultParticles : System.IDisposable
        {
            private readonly GameObject root;
            private readonly ParticleSystem particles;
            private readonly Material mat;
            private readonly Mesh flame;
            private readonly Vector3[] feet;
            private float previous = -1;
            private const int Bursts = 12;
            private int next;

            public FaultParticles(Transform parent, Vector3 center, float height, Vector3[] feet)
            {
                this.feet=feet;
                var shader=Resources.Load<Shader>("Shaders/HD2DWitchCinder");
                if (!shader || !shader.isSupported)
                {
                    Debug.LogError("Missing hellfire particle shader");
                    return;
                }
                root=new GameObject("Witch · fissure vents");
                root.transform.SetParent(parent,false);
                root.transform.position=center;
                root.transform.localScale=Vector3.one*height;
                particles=root.AddComponent<ParticleSystem>();
                particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                particles.randomSeed=4981;
                var main=particles.main;
                main.playOnAwake=false;
                main.loop=false;
                main.simulationSpace=ParticleSystemSimulationSpace.Local;
                main.scalingMode=ParticleSystemScalingMode.Hierarchy;
                main.startSize3D=true;
                main.startRotation3D=true;
                main.maxParticles=320;
                main.gravityModifier=0;
                var emit=particles.emission; emit.enabled=false;
                var shape=particles.shape; shape.enabled=false;
                var size=particles.sizeOverLifetime;
                size.enabled=true;
                size.size=new ParticleSystem.MinMaxCurve(1,new AnimationCurve(
                    new Keyframe(0,0.28f),new Keyframe(0.19f,0.95f),new Keyframe(0.32f,1),
                    new Keyframe(0.72f,0.76f),new Keyframe(1,0.23f)));
                var renderer=particles.GetComponent<ParticleSystemRenderer>();
                flame=BuildWitchFlameMesh();
                renderer.renderMode=ParticleSystemRenderMode.Mesh;
                renderer.mesh=flame;
                renderer.alignment=ParticleSystemRenderSpace.Local;
                renderer.sortMode=ParticleSystemSortMode.Distance;
                renderer.maxParticleSize=1;
                renderer.SetActiveVertexStreams(new System.Collections.Generic.List<ParticleSystemVertexStream> {
                    ParticleSystemVertexStream.Position,ParticleSystemVertexStream.Normal,
                    ParticleSystemVertexStream.Color,ParticleSystemVertexStream.UV,
                    ParticleSystemVertexStream.AgePercent,ParticleSystemVertexStream.StableRandomX,
                    ParticleSystemVertexStream.SizeXYZ
                });
                mat=new Material(shader);
                mat.SetFloat("_RiftScale",height);
                // Account for the diagonal formation when a tall jet leans
                // towards a neighbouring member. A constant depth bias fails
                // on the downhill side, most visibly during hit recoil.
                Vector3 span=feet[feet.Length-1]-feet[0];
                float slope=span.x>0.01f ? span.z/span.x : 0;
                mat.SetVector("_FrontLine",new Vector4(center.x,center.y,center.z,slope));
                renderer.sharedMaterial=mat;
            }

            private void Puff(int id, Vector3 point, float w, float h, Vector3 motion, float life, float angle, bool smoke, bool low = false)
            {
                var p=new ParticleSystem.EmitParams
                {
                    position=point, velocity=motion, startLifetime=life,
                    startSize3D=new Vector3(w,h,w*0.91f),
                    rotation3D=new Vector3(0,360*Scatter(id,23),angle),
                    startColor=smoke ? new Color32(0,0,0,126) : new Color32(255,255,(byte)(low ? 0 : 255),244),
                    randomSeed=(uint)(17389+id*107)
                };
                particles.Emit(p,1);
            }

            private static int VentDelay(float x) =>
                Mathf.RoundToInt(1.45f*Mathf.Abs(x)) + (x>0.85f ? 1 : 0);

            private void Ignite(int batch)
            {
                int vents=feet.Length;
                for (int j=0;j<vents;j++)
                {
                    // Root the high flow on the far lip of each actual footprint.
                    // Recoil takes the body to the right of the rising jet.
                    float x=vents==1 ? 0 : 2*j/(float)(vents-1)-1;
                    // The crack ignites in the middle. Offset the time of the
                    // first plume, its peak AND its decay on each bank of the fault.
                    int age=batch-VentDelay(x);
                    if (age<0 || age>6) continue;
                    float surge=1-0.114f*age;
                    float plume=(1.07f-0.18f*Mathf.Abs(x))*(0.88f+0.24f*Scatter(j,22));
                    int count=age<3 ? 2 : 1;
                    for (int n=0;n<count;n++)
                    {
                        int id=(batch*vents+j)*8+n;
                        float r=Scatter(id,16);
                        // A full crest and a lower side lick share the same vent.
                        float side = j%2==0 ? -1 : 1;
                        var point=feet[j];
                        point.x+=0.143f+0.15f*(Scatter(id,13)-0.5f)+side*(n==0 ? 0.045f : -0.34f);
                        float lean=(Scatter(id,14)-0.5f)*1.18f+side*0.39f;
                        // The far lip rises behind the party, clear of each silhouette.
                        float power=(0.88f+0.35f*r)*plume*surge;
                        float crest = n==0 ? 1 : 0.45f+0.18f*r;
                        point.z+=0.22f;
                        float width=(0.281f+0.429f*power)*Mathf.Sqrt(crest);
                        float high=(0.46f+1.22f*power)*crest;
                        // Front and rear eddies peel away at different pitches.
                        if (n==1) high*=0.83f+0.36f*Scatter(id,37);
                        var motion=new Vector3(lean*(0.18f+0.58f*power),0.18f+power*(0.42f+0.23f*r),0.23f);
                        Puff(id,point,width,high,motion,0.286f+0.148f*Scatter(id,41)+0.068f*surge,lean*7-12*n*side-6*x,false);
                    }
                    // Thin curls detach into the wake of the first pressure front.
                    // They use closed 3D particles too, with their own inertia.
                    if (age>=1 && age<=4)
                    {
                        int id=8192+batch*vents+j;
                        float r=Scatter(id,11);
                        float fling=Scatter(id,13)-0.5f;
                        var crest=Fracture(feet,x)+new Vector3(0.37f*fling,0.2f+r*0.34f,0.38f);
                        Puff(id,crest,0.076f+0.089f*r,0.33f+0.35f*r,
                            new Vector3(1.62f*fling,2.13f+1.86f*r,0.27f),
                            0.29f+0.15f*r,-47*fling,false);
                    }
                    if (age==0 || age==3 || age==6)
                    {
                        int id=(batch*vents+j)*8+6;
                        var point=Fracture(feet,x)+new Vector3(0,0.13f,0.72f);
                        float r=Scatter(id,4);
                        Puff(id,point,1.23f+0.38f*r,1.02f+0.52f*r,new Vector3(0.45f-r,1.6f+r,0.72f),0.55f,27*r-12,true);
                    }
                }
                // The near lip rolls across each boot once, then sheds one
                // smaller curl on the opposite side. Leave the crack visible
                // between pressure waves, even when all four heroes recoil.
                for (int j=0;j<feet.Length;++j)
                {
                    float x=vents==1 ? 0 : 2*j/(float)(vents-1)-1;
                    int age=batch-VentDelay(x);
                    if (age<0 || age>6) continue;
                    int id=4096+batch*16+j*2;
                    float r=Scatter(id,7);
                    float side=j%2==0 ? -1 : 1;
                    bool echo=age>=3;
                    if (echo) side=-side;
                    float power=echo ? 0.76f-0.16f*(age-3) : 1-0.11f*age;
                    float reach=echo ? 0.08f : 0.21f;
                    var lip=feet[j]+new Vector3(reach+side*(0.136f+0.065f*r),-0.018f,-0.14f-0.055f*r);
                    float height=(0.514f+0.251f*r)*power;
                    float w=(0.222f+0.133f*Scatter(id,6))*Mathf.Sqrt(power);
                    var drift=new Vector3(-0.6f*side,0.31f+0.29f*r,-0.11f);
                    Puff(id,lip,w,height,drift,0.249f+0.096f*r,side*(22+12*r),false,low:true);
                }
            }

            public void Advance(float t)
            {
                if (!particles || t<0) return;
                if (previous<0) previous=0;
                while (next<Bursts)
                {
                    float when=next*0.037f+next*next*0.0016f;
                    if (when>t) break;
                    if (when>previous) particles.Simulate(when-previous,false,false,false);
                    Ignite(next++);
                    previous=when;
                }
                if (t>previous) particles.Simulate(t-previous,false,false,false);
                previous=t;
            }

            public void Dispose()
            {
                if (root) Object.Destroy(root);
                if (mat) Object.Destroy(mat);
                if (flame) Object.Destroy(flame);
            }
        }

        private IEnumerator VolcanicRift(Vector3[] feet, Vector3 center, float h, float speed, float hit, HD2DBattleStage stage, float windup)
        {
            using (var fire = new FaultParticles(transform, center, h, feet))
            using (var g = new WitchGeometry(transform, "VFX_Hellfire", center, h))
            try
            {
                g.BindFracture();
                float preview=Mathf.Min(0.23f,windup);
                for (float t=-windup;t<hit+1.1f;t+=Time.deltaTime*speed)
                {
                    float peak=t-hit;
                    if (t < -preview) { yield return null; continue; }
                    g.Begin();
                    VentLight(g,feet,peak);
                    Crack(g,feet,t+preview,hit+preview);
                    fire.Advance(peak + Mathf.Min(0.043f,hit*0.12f));
                    Ejecta(g,feet,peak);
                    g.Flush();
                    if (t<0) { yield return null; continue; }
                    float flare=Mathf.Exp(-215f*(peak-0.048f)*(peak-0.048f));
                    float open=Mathf.SmoothStep(0,1,t/Mathf.Max(0.01f,hit));
                    float heat=open*Mathf.SmoothStep(1,0,(peak-0.09f)/0.72f);
                    for (int i=0;i<2;i++)
                    {
                        float side=i==0 ? -1 : 1;
                        var pos=Fault(feet,side*(0.22f+0.67f*Mathf.Clamp01(peak*2)));
                        pos.y+=0.15f+0.52f*heat;
                        stage.SetDynamicVfxLight(i,center+h*pos,Color.Lerp(WitchViolet,FlameHeart,flare),
                            3.62f*heat+4.68f*flare,1.76f*h,localLight:true);
                    }
                    yield return null;
                }
            }
            finally
            {
                if (stage) { stage.ClearDynamicVfxLight(0); stage.ClearDynamicVfxLight(1); }
            }
        }
    }
}
