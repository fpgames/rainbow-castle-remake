using UnityEngine;
using static UnityEngine.Mathf;

namespace RainbowEngine.Unity.Battle
{
    public sealed partial class HD2DBattleVfxSystem
    {
        private sealed partial class Tempest
        {
            private static readonly float[] Offsets = { 0, 3.21f, .42f, 4.52f, 2.68f };
            private static readonly float[] Radial = { 1, .86f, 1.11f, 1.22f, .74f };
            private static readonly float[] Thick = { 31, 15, 6, 9, 4 };
            private static readonly float[] Narrow = { 14.4f, 6, 3.6f };
            private static readonly float[] Strength = { .94f, .50f, .51f, .28f, .30f };
            private static readonly float[] Angles = { 5.05f, 7.25f, 9.72f, 12.21f };

            private float LocalDelay(int i) => skill == 2 || count == 1 ? 0 :
                (skill == 0 ? .18f : .15f) * (count-i-1f) / (count-1);
            private float WindRadius(Body body) => skill == 2 ? radius : skill == 0 ?
                Max(92,body.width*.73f) : Clamp(body.width*.657f,87,Max(147,body.height*.79f));
            private float OrbitZ(float z, float center) => skill == 2
                ? Lerp(far,near,Ease(-.54f,.54f,z)) : center - .77f*z;

            private float Wind(float t)
            {
                bool wide = skill == 2;
                float hit = WeatherHits[skill], dt = t-hit, stop = wide ? .078f : .034f;
                // Only the first updraft arrests. Later contacts accelerate the existing flow.
                float age = dt < 0 ? dt : Max(0,dt-stop);
                float clock = skill == 0 || dt < 0 ? t : hit+age+stop*Ease(0,.39f,age);
                float snap = skill == 0 ? 0 : Bell(age,-.036f,0,.002f,wide ? .13f : .098f);
                float sweepAge = dt - StormHitSequence.Second;
                float closeAge = dt - StormHitSequence.Finish;
                float sweep = wide ? Bell(sweepAge,-.078f,.002f,.041f,.18f) : 0;
                float close = wide ? Bell(closeAge,-.095f,0,.050f,.224f) : 0;
                float envelope = skill == 1 ? Bell(dt,-.18f,0,.095f,.49f)
                    : Bell(t,.12f,hit,.59f+skill*.47f,1+skill*.55f);
                for (int i = 0; i < count; ++i)
                {
                    var actor = actors[i];
                    Glow(actor.Chest,actor.width+42,actor.height,actor.depth+.37f,Mint,envelope*.24f);
                    if (skill == 0) Gust(i,actor,clock-LocalDelay(i));
                    else
                    {
                        if (!wide || i == 0) Spiral(i,actor,clock,snap,wide);
                        if (snap > .001f) Lift(i,actor,age,wide ? .76f*snap : snap,wide);
                        if (sweep > 0) WindContact(actor,sweepAge,sweep,false);
                        if (close > 0) WindContact(actor,closeAge,close,true);
                    }
                }
                Leaves(clock);
                if (wide) return .38f*envelope + .62f*Max(.51f*snap,Max(.77f*sweep,close));
                return .52f*envelope + .48f*Max(snap,Bell(dt,-.08f,0,.04f,.28f));
            }

            // The near side of the vortex travels to the right. Pull a highlight and
            // short tangential streaks out of that same moving ribbon at shoulder level.
            private void WindContact(Body actor, float age, float pulse, bool finish)
            {
                float travel = Ease(-.085f,.18f,age);
                float tilt = finish ? -.64f : -.22f;
                Vector2 tangent = V(1,tilt).normalized;
                Vector2 hub = actor.Chest + tangent * ((travel - .30f) * actor.width * .73f);
                float size = finish ? 1.32f : .94f;
                Spark(hub, 27*size, near, pulse, Atan(tilt));
                Glow(hub, 80*size, 42*size, near, Mint, pulse*.57f);
                for (int j = 0; j < (finish ? 8 : 5); j++)
                {
                    float seed = j*11 + actor.foot.x;
                    Vector2 d = Dir(tilt + (Rand(seed)-.5f)*1.2f);
                    Vector2 start = hub + Normal(tangent) * ((Rand(seed+7)-.5f)*actor.height*.49f);
                    float length = size*(46 + 71*Rand(seed+5));
                    for (int k = 0; k <= 8; k++)
                    {
                        float u = k/8f;
                        float v = travel + (u-.58f)*(1-travel)*.69f;
                        path[k] = start + (d*v - V(0,.43f*v*v))*length;
                        depth[k] = near;
                        width[k] = Sin(PI*u);
                    }
                    Strip(8,White,2.7f*size,pulse);
                }
            }

            private void Gust(int i, Body actor, float t)
            {
                for (int j = 0; j < 2; ++j)
                {
                    float v=t-j*.186f, alpha=Bell(v,.058f,.264f,.51f,.82f);
                    if (alpha<=0) continue;
                    float rate=Ease(.025f,.77f,v), angle=3.99f-5.95f*rate-j*.26f;
                    float r=WindRadius(actor)*(.80f+.22f*rate+.15f*Ease(.5f,.88f,v));
                    Vector2 origin=actor.foot-V(0,actor.lift+actor.height*(j==0?.706f:.32f)+22*(rate-.5f));
                    for (int k=0; k<=100; k++)
                    {
                        float u=.01f*k, q=angle+(1-u)*5.48f, x=r*Cos(q), z=Sin(q);
                        path[k]=origin+V(x,r*.158f*z-(.4f+.04f*Sin(i*4+2*v))*x);
                        width[k]=Pow(Max(0,Sin(PI*u)),.62f)*(.76f+.23f*z+.20f*Abs(z));
                        depth[k]=OrbitZ(z,actor.depth);
                    }
                    Strip(100,Silk,8.4f*2.8f,alpha,19*v+i);
                    Spark(path[81],13,depth[81],alpha,.27f+v*.6f);
                    Glow(path[81],52,38,depth[81],Mint,.34f*alpha);
                }
            }

            private void Wake(Vector2 p, float z, float r, float t, float a, bool wide)
            {
                if (a < .002f) return;
                float ry=r*(wide?.193f:.208f);
                Glow(p,r*1.44f,ry*1.88f,z-.09f,Mint,a*.35f);
                for (int j=0;j<4;j++)
                {
                    for(int k=0;k<=72;k++)
                    {
                        float u=k/72f, q=j*1.57f-2.7f*t+2.23f*u;
                        float rho=1+.047f*Sin(q*3+5*t+j)+.13f*(u-.5f);
                        path[k]=p+V(r*Cos(q),ry*Sin(q))*rho;
                        width[k]=Pow(Max(0,Sin(PI*u)),1.6f);
                        depth[k]=Min(OrbitZ(Sin(q),z),z-.10f-.48f*Sin(q));
                    }
                    Strip(72,Silk,wide?14:9,.87f*a,t);
                }
                if (!wide) return;
                for (int j=0;j<16;j++)
                {
                    float theta=j*Tau/16-t*.19f;
                    for (int k=0;k<=28;k++)
                    {
                        float u=k/28f, q=theta+.35f*u, rho=.96f+(.078f+.022f*Sin(t*3+j))*Sin(PI*u);
                        path[k]=p+V(r*Cos(q),ry*Sin(q))*rho;
                        width[k]=Max(0,Sin(PI*u));
                        depth[k]=near;
                    }
                    Strip(28,Silk,5.5f,a*.72f,t+j);
                    Spark(path[14],j%2==0?8:4,near,.83f*a);
                }
            }

            private void Spiral(int i, Body actor, float t, float snap, bool wide)
            {
                float u=t-LocalDelay(i), age=t-WeatherHits[skill];
                // The front reaches the shoulders on impact. Its trailing end immediately
                // peels off the ground, instead of holding a complete cone for another turn.
                float tail = age - LocalDelay(i)*.42f;
                float a=wide ? Bell(t,.04f,.34f,1.54f,2.2f) : Ease(.04f,.30f,t)*Ease(.57f,.146f,tail);
                if (a<.002f) return;
                Vector2 origin=wide?Vector2.zero:actor.foot;
                float z0=wide?0:actor.depth, launch=Pow(Ease(-.092f,.013f,age),1.65f);
                float start=Ease(-.092f,0,age), clear=wide?Ease(1.53f,2.2f,u):Ease(.106f,.59f,tail);
                float h=wide?high:actor.height+106;
                float r=WindRadius(actor)*(.70f+.17f*Ease(-.24f,-.084f,age)+.13f*start);
                Wake(origin,z0,r*(wide?1.04f:.98f),u,a*(.29f+.71f*launch)*(wide?1:Ease(.31f,.061f,tail)),wide);
                if (launch<.002f) return;
                a*=start;
                float head=(wide?.39f:.665f)*launch+(wide?.86f:.59f)*(1-Pow(1-Clamp01(age/(wide?.47f:.215f)),2));
                float follow=Ease(0,wide?.50f:.41f,age);
                float ph=wide?-.16f+.45f*Sin(3.9f*u)+.32f*Sin(2.15f*u):Angles[i%4]+.48f*Sin((4.1f+i*.55f)*u+i);
                float sweep = age-StormHitSequence.Second, finish = age-StormHitSequence.Finish;
                float surge = 0;
                if (wide)
                {
                    surge = .81f*Bell(sweep,-.095f,.01f,.04f,.25f) + 1.26f*Bell(finish,-.10f,.012f,.063f,.28f);
                    ph -= .77f*Ease(-.097f,.15f,sweep) + 1.03f*Ease(-.12f,.17f,finish);
                }
                if (!wide) ph+=((i==2?-1.03f:i==1?.44f:i==0?.04f:.23f)+1.04f*(1-launch))*(1-follow);
                float stream=wide?.39f:.52f+.054f*i;
                Glow(origin-V(0,h*Min(1,head)*.43f),r*(wide?.77f:1.49f),h*Min(1,head)*.88f,
                    z0+.36f,Mint,.20f*a);
                int n=wide?336:144;
                for (int j=0;j<(wide?5:3);j++)
                {
                    float off=Offsets[j]+Sin(.92f*u+j)*.17f;
                    bool lead=j==(wide||i==1||i==2?1:0);
                    float thick=wide?Thick[j]:Narrow[j], alpha=Strength[j];
                    if(lead)
                    {
                        thick=Lerp(thick,wide?14.8f:12.1f,snap);
                        alpha=Lerp(alpha,wide?.85f:.98f,snap);
                    }
                    for(int k=0;k<=n;k++)
                    {
                        float f=(float)k/n, q=ph+off-Tau*f*(wide?2.16f:1.42f+.07f*i)+.11f*Sin(12*f+ph), z=Sin(q);
                        float waist=wide?.274f+.83f*Exp(-f*7.5f)+.61f*f*f:.76f+.17f*Cos(f*6-u*.77f)+.13f*f;
                        float rr=r*waist*(Radial[j]+.061f*Sin(15*f+u*5+off)+.13f*clear);
                        path[k]=origin+V(Cos(q)*rr+Sin(7*f+u*3)*(wide?47:11)*f,
                            -h*f+z*rr*(wide?.154f:.20f)-clear*h*.14f);
                        depth[k]=OrbitZ(z,z0);
                        float crest=wide?.84f+.23f*Cos(18*f-10.8f*u+j)+.16f*Sin(34*f-19.5f*u+j)+.14f*z
                            :.78f+.26f*Cos(17*(f-stream*u)+j)+.13f*Cos(36*f-17*u+j)+.09f*Sin(28*f-14*u+j)+.14f*z;
                        float w=Bell(f,.005f+.19f*clear,.16f+clear*.18f,.7f,1)*crest;
                        if (!wide) w *= Ease(.81f*clear-.19f,.81f*clear+.04f,f);
                        if(lead && snap>0)
                        {
                            float v=f-(wide?.95f:1.62f)*Max(0,age);
                            w=Lerp(w,1.06f*(wide?Bell(v,.032f,.155f,.227f,.387f):Bell(v,.081f,.31f,.45f,.63f)),snap);
                        }
                        float wave = surge*Bell(f,0,.095f,.29f,.52f);
                        width[k]=(w+.34f*wave)*Ease(head,head-(wide?.125f:.22f),f)*(.19f+.81f*Pow(Abs(z),.64f));
                    }
                    Strip(n,Silk,2.8f*thick,a*alpha,j-(wide?6:11*stream)*u);
                    for(int g=0;g<(wide?5:2);g++)
                    {
                        int m=(int)(n*Repeat(Rand(j*32+g)+u*(stream+.043f*g),1));
                        Spark(path[m],5+8*Pow(.5f+.5f*Sin(u*11+j+g),3),depth[m],a*width[m],u*.63f);
                    }
                }
                if(!wide) return;
                float spin=.65f*Ease(-.10f,.13f,sweep)+1.15f*Ease(-.13f,.16f,finish);
                for(int j=0;j<3;j++)
                {
                    float lift=launch*(1+.26f*(1-follow)+surge*.24f);
                    for(int k=0;k<=146;k++)
                    {
                        float f=k/146f,q=.55f-2.23f*u+2.2f*j-f*5.18f+.97f*(1-launch)-spin;
                        float rx=r*(.98f-.13f*f+.029f*Cos(q*3+ph*.6f));
                        path[k]=V(rx*Cos(q),-(28+113*f)*lift+rx*.16f*Sin(q)-.049f*rx*Cos(q));
                        depth[k]=OrbitZ(Sin(q),0);
                        width[k]=Pow(Max(0,Sin(PI*f)),1.35f);
                    }
                    Strip(146,Silk,2.8f*(j==0?9+snap:j==1?5.4f+surge*8:4.2f+snap*4+surge*3),
                        a*(j==0?.93f:j==1?.60f:.45f+.49f*snap),-u*5);
                }
            }

            private void Lift(int i, Body b, float age, float snap, bool wide)
            {
                int dir=wide && b.foot.x<0 ? -1 : 1;
                float p=1-Pow(1-Clamp01((age+.031f)/.178f),2);
                Vector2 hub=b.Chest+V(dir*13*p,-p*(wide?38:27));
                Glow(hub,b.width*.51f,55,near,Mint,snap*.55f);
                Spark(hub,(wide?23:17)*snap,near,snap,-.52f);
                for(int j=0;j<(wide?10:6);j++)
                {
                    float s=13.4f*i+19.3f*j, speed=(wide?136:96)*(.52f+.7f*Rand(s+2)), lean=(Rand(s+6)-.24f)*1.4f;
                    var start=b.Chest+V((Rand(s+3)-.5f)*b.width*.63f,(Rand(s+4)-.5f)*b.height*.18f);
                    for(int k=0;k<=8;k++)
                    {
                        float f=k/8f, d=speed*(p+f*.36f*(1-p));
                        path[k]=start+V(dir*d*(lean-.003f*d),-d);
                        depth[k]=near;
                        width[k]=Sin(PI*f);
                    }
                    Strip(8,White,2.4f,snap);
                }
            }
        }
    }
}
