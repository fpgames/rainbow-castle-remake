using UnityEngine;
using static UnityEngine.Mathf;

namespace RainbowEngine.Unity.Battle
{
    public sealed partial class HD2DBattleVfxSystem
    {
        private sealed partial class Tempest
        {
            // Fixed-rate polar integration keeps the same drag, release and roll at every battle speed.
            private struct LeafParticle
            {
                public int index, tick;
                public float seed, start, size, mass, lag, reach, waist, radius, angle, altitude,
                    radial, tangent, vertical, release, spin, roll, slope, spacing;
            }
            private LeafParticle[] leaves;
            private void SeedLeaves()
            {
                bool wide=skill==2, cut=skill==0;
                int number=wide?72:cut?6:12;
                leaves=new LeafParticle[number*(wide?1:count)];
                for(int i=0;i<leaves.Length;i++)
                {
                    int j=i%number, id=i/number;
                    var b=actors[id];
                    float s=413.17f+j*29.71f+(wide?0:183*id+97*(skill+1));
                    float r=WindRadius(b), h=b.height+106;
                    float offset=cut?(j%2)*.186f:0, mass=.81f+.31f*Rand(s+12);
                    float birth=wide?.012f+1.33f*Pow((j+Rand(s))/72,1.38f)
                        :cut?offset+.119f+.225f*Rand(s):.03f+.38f*Pow((j+Rand(s))/number,1.24f);
                    float radial=r*(wide?.70f+.33f*Rand(s+1):.82f+.31f*Rand(s+1));
                    float theta=j*2.39996f+.38f*Rand(s+3)+id*1.47f;
                    if (wide && i%3==0)
                    {
                        var target=actors[(i/3)%count];
                        float dx=target.foot.x+target.width*(Rand(s+2)-.5f);
                        radial=Max(Abs(dx)+10,radial);
                        theta=(target.foot.y>0?1:-1)*Acos(dx/radial);
                    }
                    if(cut) theta=3.99f-5.95f*Ease(.025f,.77f,birth-offset)-(j%2)*.26f+1.79f*(Rand(s+3)-.67f);
                    leaves[i]=new LeafParticle {
                        seed=s,index=id,start=birth,mass=mass,radius=radial,angle=theta,altitude=1,
                        lag=mass*(.062f+.074f*Rand(s+5))*(wide?1:cut?.43f:.68f),
                        size=(wide?1:cut?.84f:.9f)*(.74f+.97f*Pow(Rand(s+9),1.38f)),
                        reach=wide?high*(.51f+.29f*Rand(s+13)):h*(.61f+.24f*Rand(s+13)),
                        waist=r*(wide?.324f+.20f*Rand(s+7):.64f+.23f*Rand(s+7)),roll=Tau*Rand(s+15),
                        slope=cut?.40f+.04f*Sin(id*4+2*(birth-offset)):0,
                        spacing=cut?-b.lift-b.height*(j%2==0?.706f:.32f)+5+(j%3==1?-1:1)*(17+17*Rand(s+14)):0
                    };
                }
            }

            private void Leaves(float clock)
            {
                const float step=1f/120;
                bool wide=skill==2, cut=skill==0;
                float depthScale=wide?.16f:cut?.158f:.20f;
                for(int i=0;i<leaves.Length;i++)
                {
                    ref LeafParticle l=ref leaves[i];
                    int id=l.index;
                    float t=clock-LocalDelay(id), age=t-l.start, s=l.seed;
                    if(age<=0) continue;
                    float life=wide?Bell(age,0,.119f,1.37f,1.89f):cut?Bell(age,0,.074f,.43f,.735f):Bell(age,0,.104f,.95f,1.31f);
                    float a=life*(wide?Ease(2.36f,1.8f,t):cut?Ease(1.14f,.91f,t):Ease(1.12f,.65f,t));
                    if(a<.006f) continue;
                    var b=actors[id];
                    float r=WindRadius(b), height=b.height+106;
                    while(l.tick*step<age)
                    {
                        float elapsed=l.tick++*step, now=l.start+elapsed, eddy=Sin(s+elapsed*8.6f)+.44f*Sin(.6f*s+elapsed*17.9f);
                        float lift, radial, swirl, up;
                        if(cut)
                        {
                            float v=now-(i%2)*.186f, p=Clamp01((v-.025f)/.745f);
                            l.release=Ease(.49f,.73f,v);
                            lift=1-l.release;
                            swirl=lift*l.radius*(5.95f*6*p*(1-p)/.745f)*(.56f+.19f*Rand(s+4));
                            radial=lift*6*(r*(.88f+.35f*Ease(.025f,.77f,v)+.19f*Rand(s+11))-l.radius)+l.release*r*.87f+eddy*17;
                            up=lift*(56+32*Rand(s+8))/l.mass+eddy*8;
                        }
                        else
                        {
                            float pressure=wide?Bell(now,.005f,.22f,1.46f,1.99f):Bell(now,.015f,.18f,1,1.42f);
                            float engaged=Ease(.02f,wide?.24f:.18f,elapsed);
                            l.release=Max(l.release,Max(Ease(l.reach-(wide?80:height*.13f),l.reach+(wide?64:height*.10f),l.altitude),
                                wide?Ease(1.44f,2.01f,now):Ease(1.02f,1.42f,now)));
                            float coupled=1-l.release;
                            lift=pressure*coupled;
                            float wall=l.waist+r*(wide?.48f*Exp(-l.altitude/83)+.43f*Pow(l.altitude/high,2)
                                :.21f*Exp(-l.altitude/35)+.26f*Pow(l.altitude/height,2));
                            float intake=(wall-l.radius)*5.9f-(wide?112:.47f*r)*(1-engaged);
                            float exhaust=wide?260+115*Rand(s+3):r*(.87f+.39f*Rand(s+3));
                            radial=pressure*(coupled*intake+l.release*exhaust+eddy*(wide?41:15));
                            float omega=wide?Min(5.95f,2.21f*radius/Max(95,l.radius)):Min(6.45f,(3.44f+.22f*id)*r/Max(l.radius,.5f*r));
                            swirl=lift*(.94f+.1f*Rand(s+4))*omega*l.radius;
                            up=lift*(wide?102+engaged*(529+124*Rand(s+8)):height*(.20f+engaged*(.91f+.29f*Rand(s+8))))/l.mass+eddy*(wide?29:16);
                        }
                        float drag=1-Exp(-step/(l.lag+l.release*(wide?.225f:cut?.115f:.155f)));
                        l.radial=Lerp(l.radial,radial,drag);
                        l.tangent=Lerp(l.tangent,swirl,drag);
                        l.vertical=Lerp(l.vertical,up,drag)-step*(125+690*l.release);
                        l.radius=Max(1,l.radius+l.radial*step);
                        l.angle-=step*l.tangent/l.radius;
                        l.altitude=Max(cut?-48:0,l.altitude+l.vertical*step);
                        l.spin=Lerp(l.spin,6.2f*lift+1.46f+2.03f*eddy,step*6);
                        l.roll+=step*l.spin;
                    }
                    Vector2 dir=Dir(l.angle), delta=dir*l.radius;
                    Vector2 pos=(wide?Vector2.zero:b.foot)+V(delta.x,l.spacing+depthScale*delta.y-l.altitude-l.slope*delta.x);
                    Vector2 velocity=l.radial*dir-l.tangent*Normal(dir);
                    velocity.y=depthScale*velocity.y-l.vertical-l.slope*velocity.x;
                    float z=OrbitZ(dir.y,b.depth), front=Ease(-.88f,.88f,dir.y), turn=Cos(l.roll);
                    float yaw=Atan2(velocity.y,velocity.x)+.40f*Sin(l.roll*.82f+s)+.19f*Sin(t*10.1f+s);
                    Vector2 blade=Dir(yaw)*l.size*(.86f+.28f*front);
                    float flat=(.18f+.82f*Abs(turn))*(.84f+.46f*Rand(s+7));
                    a*=(.98f-.54f*l.release)*(.62f+front*.30f);
                    var tail=Vector2.ClampMagnitude(velocity*.019f,17);
                    Quad(pos-tail*.44f,tail+velocity.normalized*11,Normal(velocity.normalized)*6*flat,z,Mist,
                        new Color(.68f,1,.43f),a*.57f);
                    Quad(pos,blade*13,Normal(blade)*flat*6,z,Leaf,
                        Rand(s+21)<.55f?new Color(.47f,.93f,.36f):new Color(.78f,.99f,.34f),a,Sin(s+time*5));
                }
            }
        }
    }
}
