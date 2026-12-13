using UnityEngine;
using static UnityEngine.Mathf;

namespace RainbowEngine.Unity.Battle
{
    public sealed partial class HD2DBattleVfxSystem
    {
        private sealed partial class Tempest
        {
            private readonly Vector2[] channel = new Vector2[128];
            private readonly Vector2[] twig = new Vector2[65];
            private readonly Vector2[] nodes = new Vector2[10];
            private bool Purple => skill==5;
            private Color Electric => Purple ? Lilac : Ice;

            // Hierarchical subdivision. Primary bends drift slowly, the smallest branches flicker.
            private void Fracture(Vector2[] points, int offset, int n, Vector2 a, Vector2 b, float seed, float rough)
            {
                points[offset]=a;
                points[offset+n]=b;
                for(int stride=n,layer=0;stride>1;stride/=2,layer++)
                {
                    float tick=time*12.4f*(.49f+.33f*layer), frame=Floor(tick);
                    for(int j=0;j<n;j+=stride)
                    {
                        int k=offset+j;
                        float key=seed*51+124*layer+(j/stride+1)*8;
                        float motion=Lerp(Rand(key+frame+811),Rand(key+frame+812),Ease(.36f,.98f,tick-frame));
                        float bend=rough*((Rand(key)-.5f)*1.44f+(motion-.5f)*(.46f+layer*.16f));
                        Vector2 delta=points[k+stride]-points[k];
                        points[k+stride/2]=points[k]+delta*(.36f+.28f*Rand(key+344))-Normal(delta)*bend;
                    }
                }
            }

            private int Trace(int n, int seed, float rough)
            {
                for(int j=0;j<n;j++) Fracture(channel,8*j,8,nodes[j],nodes[j+1],seed+29*(j+1),rough);
                return 8*n;
            }

            private void Wire(Vector2[] points, int n, float w, float a, float z, bool fade=false, float flatten=1)
            {
                if(a<.012f || n<1) return;
                for(int j=0;j<=n;j++)
                {
                    path[j]=points[j];
                    path[j].y=points[0].y+(points[j].y-points[0].y)*flatten;
                    depth[j]=z;
                    width[j]=fade?1-.80f*j/n:.97f+.15f*Sin(j*1.49f+path[0].x)+.06f*Cos(j*2.88f);
                }
                // The broad core needs room to turn. Filter sub-segment kinks
                // only on heavy strokes, keeping the thin filaments angular.
                if (Purple && !fade && w>6f)
                {
                    float weight=.145f*Ease(6,14,w);
                    for (int j=1;j<n;j++)
                        path[j]+=weight*(points[j-1]+points[j+1]-2*points[j]);
                }
                Strip(n,Purple?Violet:Blue,w*(Purple?3.25f:3.4f),a,w,fade);
            }

            private void Arc(Vector2 from, Vector2 to, float seed, float w, float a, float z, int n=16)
            {
                if(a<.015f) return;
                Fracture(twig,0,n,from,to,seed,.274f);
                Wire(twig,n,w,a,z,true);
            }

            private void Bolt(int n,float age,int seed,float w,float power,int branches,float lead=.117f)
            {
                int end=RoundToInt(n*Ease(-lead,0,age));
                if(power<.008f||end<1) return;
                float kick=Bell(age,-.023f,.004f,.05f,.176f);
                for(int k=0;k<branches;k++)
                {
                    float s=seed*5.13f+146*k;
                    int idx=(int)((.068f+.78f*(k+.82f*Rand(s))/branches)*n);
                    if(idx>=end)break;
                    Vector2 p=channel[idx];
                    float dir=k%2==0?-1:1, l=(.45f+.69f*Rand(s+3))*Min(w<9?119:178,69+9*w);
                    float y=Min(channel[n].y-8,p.y+l*(.54f+.49f*Rand(s+8)));
                    float a=power*(.68f+.22f*Cos(age*28+k*.91f))*Ease(idx,idx+4,end);
                    if(a<.015f) continue;
                    Arc(p,V(p.x+dir*l*(.36f+.57f*Rand(s+9)),y),s,Min(w*.39f,3.1f),a,far);
                    if(k%3!=0) Arc(twig[6],twig[6]+V(dir*l*(k%3==1?-.32f:.51f),l*.35f),s+9,1.5f,a*.82f,far,8);
                }
                for(int j=0;j<(w>=7?2:1);j++)
                {
                    for(int k=0;k<=end;k++)
                    {
                        float split=Sin(k*PI/n)*(j==0?1:-1)*(.70f+.51f*Sin(k*.32f+age*17+seed)+.38f*Sin(k*.81f+seed*5));
                        twig[k]=channel[k]+V(9+1.73f*w,6)*split;
                    }
                    Wire(twig,end,1.45f+.135f*w,power*(j==0?.86f:.56f),far,true);
                }
                // A broad continuous light field follows exactly the channel, including bends.
                for(int k=0;k<end;k+=3)
                {
                    if(Purple) Glow(channel[k],w*4.35f+28,w*4.35f+28,near,new Color(.02f,.52f,1f),power*.68f);
                    Glow(channel[k],w*7+26,w*8+25,far,Electric,power*.13f);
                }
                Wire(channel,end,w*(.92f+kick*.26f+.07f*Cos(57*age)),power,near);
                if(end<n) Glow(channel[end],36,41,near,Electric,power);
            }

            private Vector2 Palm(bool gem = false)
            {
                if(!caster) return Project(source);
                if(sprite && sprite.SpriteId==2 && sprite.HasLoadedBattlePoseTexture && sprite.ActiveQuadMesh)
                {
                    var bounds=sprite.ActiveQuadMesh.bounds;
                    Vector3 uv = gem ? (time < 0 ? new Vector3(39f/96,40f/88,0) : new Vector3(54f/96,66f/88,0))
                        : new Vector3(22.5f/96,36.5f/88,0);
                    Vector3 p=bounds.min+Vector3.Scale(bounds.size,uv);
                    return Project(sprite.transform.TransformPoint(p));
                }
                return Project(caster.CenterWorldPos)+V((caster.IsPlayer?-1:1)*caster.BillboardWidth*Units*.32f,0);
            }

            private void Chain(int i,float age)
            {
                var actor=actors[i];
                bool first=i==0;
                float travel=first?.20f:.071f, life=first?.062f:.437f;
                if(age<=-travel || age>.48f) return;
                Vector2 to=actor.Chest;
                if(age<life)
                {
                    Vector2 from=first?Palm():actors[i-1].Chest;
                    float phase=time*38+47+i*33;
                    nodes[0]=from;
                    for(int j=1;j<=3;j++) nodes[j]=Vector2.Lerp(from,to,j==1?.31f:j==2?.48f:.715f)
                        +V(7*Sin(phase*.53f+j),(i%2==0?1:-1)*(j==1?24:j==2?-6:16)+6*Sin(phase+j*3));
                    nodes[4]=to;
                    int n=Trace(4,47+i*33,.244f);
                    float q=Clamp01(1+age/travel),distance=0;
                    for(int j=1;j<=n;j++)distance+=Vector2.Distance(channel[j],channel[j-1]);
                    float reach=distance*q*(1.29f-.29f*q);
                    int end=1;
                    while(end<=n)
                    {
                        float len=Vector2.Distance(channel[end-1],channel[end]);
                        if(len>=reach)
                        {
                            channel[end]=Vector2.Lerp(channel[end-1],channel[end],reach/Max(.001f,len));
                            break;
                        }
                        reach-=len;
                        end++;
                    }
                    end=Min(n,end);
                    float head=Ease(.114f,.014f,age),power=Ease(0,.155f,q)*Ease(life,first?0:.101f,age);
                    for(int k=0;k<=end;k++) twig[k]=channel[k]+V(0,Sin(k*PI/n)*(.64f*Cos(k*.48f+phase*.57f)+1)*18);
                    Wire(twig,end,1.9f,power*.78f,far,true);
                    Wire(channel,end,2.72f+2.32f*head,power*(.78f+.22f*head),near);
                    for(int k=8;k<end-1;k+=13)
                        Arc(channel[k],channel[k]+V(-32,k==8?26:-32),k+i*3,1.9f,power*head,near,8);
                    Glow(channel[end],54,34,near,Ice,.90f*power);
                    Spark(channel[end],14,near,power);
                    if(first)
                    {
                        Glow(from,37,29,near,Ice,power);
                        Spark(from,13,near,power);
                    }
                }
                if(age<0) return;
                float a=Bell(age,0,.018f,.078f,.36f), r=actor.width*.31f+8;
                Glow(to,actor.width*.78f+23,actor.height*.6f,actor.depth+.35f,Ice,.63f*a);
                Arc(to+V(r,9),to+V(-r*.63f,23+33*Ease(0,.36f,age)),i+7,2.2f,a,near);
                Burst(to,age,i,.54f,8);
            }

            private void Burst(Vector2 center,float age,int seed,float size,int n)
            {
                float a=Bell(age,-.022f,.02f,.10f,.37f);
                if(a<.01f)return;
                Glow(center,115*size,83*size,near,Electric,a*.84f);
                Glow(center,48*size,36*size,near,Color.white,a*.88f);
                Spark(center,35*size,near,a,-.28f);
                for(int j=0;j<n;j++)
                {
                    float s=seed*37+j*19, p=Clamp01((age+.014f-Rand(s+2)*.039f)/(.18f+.17f*Rand(s+3)));
                    if(p<=0||p>=1)continue;
                    Vector2 dir=Dir((j+.91f*Rand(s))*Tau/n);
                    dir.y-=.49f;
                    float r=size*(43+86*Rand(s+1));
                    Vector2 head=center+dir*(r*(1-Pow(1-p,2.4f)))+V(0,39*p*p);
                    Vector2 axis=dir*(r*.25f*(1-p));
                    Quad(head-axis,axis,Normal(dir)*2.2f,near,Mist,Electric,a);
                    Quad(head-axis,Normal(dir)*(2.6f+Rand(s+5)),axis,near,White,
                        !Purple && j%6==3?new Color(1,.75f,.27f):Color.white,a*Bell(p,0,.08f,.48f,1));
                    if(j%3==0) Spark(head,7,near,a);
                }
            }

            private float Age(int i) => time-WeatherHits[skill]-WeatherDelay(skill,i,count);

            private void Twins(float t)
            {
                // Each pair shares an actual junction on its parent, including odd-sized formations.
                for (int j=0;j<count;j+=2)
                {
                    int i=Min(j+1,count-1), dir=j==0?-1:1;
                    float age=Age(i), a=Bell(age,-.133f,-.011f,.199f,.479f), bend=Sin(age*22.7f+3*j)*9+Sin(age*44+2*j)*4;
                    Vector2 tip=actors[i].Crown;
                    float top=Min(-748,tip.y-442);
                    Vector2 split=V(Lerp(tip.x,actors[j].Crown.x,.19f)+dir*bend,Lerp(top,tip.y,j==0?.46f:.31f));
                    nodes[0]=V(split.x+dir*94,top);
                    nodes[1]=Vector2.Lerp(nodes[0],split,.52f)+V(-dir*19-bend,0);
                    nodes[2]=split;
                    nodes[3]=Vector2.Lerp(split,tip,.29f)+V(47+bend,0);
                    nodes[4]=Vector2.Lerp(split,tip,.63f)+V(-16-bend,0);
                    nodes[5]=tip;
                    Bolt(Trace(5,23+j*46,.196f),age,122+21*j,8.1f,a,6);
                    if(i==j)continue;
                    nodes[0]=split;
                    nodes[1]=Vector2.Lerp(split,actors[j].Crown,.29f)+V(-65+bend,0);
                    nodes[2]=Vector2.Lerp(split,actors[j].Crown,.54f)+V(32-bend,0);
                    nodes[3]=actors[j].Crown;
                    float sub=Age(j);
                    Bolt(Trace(3,17+j*91,.213f),sub,201+19*j,5.7f,Bell(sub,-.095f,.001f,.151f,.42f),4,.092f);
                    Glow(split,105,97,near,Ice,a*.61f);
                    Spark(split,18,near,a);
                }
                for(int i=1;i<count;i++)
                {
                    float p=t-.012f*i, a=Bell(p,0,.056f,.203f,.527f);
                    if(a<.01f) continue;
                    nodes[0]=actors[i].Chest;
                    nodes[1]=Vector2.Lerp(actors[i-1].Chest,nodes[0],.48f)-V(0,48+9*Sin(t*29));
                    nodes[2]=actors[i-1].Chest;
                    Wire(channel,Trace(2,27+53*i,.31f),3.3f,a,far);
                    Arc(nodes[0]+V(0,31),nodes[2]+V(0,11),i+16,1.81f,.71f*a,near,32);
                }
            }

            private void Discharge(int i,float age,float gain=1)
            {
                if(age<-.025f)return;
                Body b=actors[i];
                float a=gain*Bell(age,-.039f,.02f,Purple?.225f:.169f,Purple?1.02f:.82f);
                if(a<.007f)return;
                Glow(b.Crown,167,158,b.depth+.39f,Electric,a*.49f);
                Glow(b.foot,b.width+42,54,b.depth-.18f,Electric,a*.66f);
                Burst(b.Crown,age,i, (Purple?.84f:.97f)*gain,15);
                for(int k=0;k<2;k++)
                {
                    int sign=k==0?-1:1;
                    float s=i*138+k*9+Floor(age*7+k*.36f);
                    float y=b.height*(.17f+.41f*Repeat(.33f*i+age*.96f+k*.51f,1));
                    nodes[0]=b.Crown;
                    nodes[1]=b.foot+V(sign*(b.width*.412f+11),-b.height*.39f);
                    nodes[2]=b.foot+V(sign*b.width*.29f,-3);
                    Wire(channel,Trace(2,(int)s,.27f),2.4f,a*.89f,b.depth+.32f,true);
                    Arc(b.foot+V(sign*(b.width*.46f+7),-y-36),b.foot+V(sign*4,-y+4),s,2.75f,a,near);
                }
                float q=Clamp01((age-.018f)/.38f);
                float power=Purple?a*.74f:Bell(age,.017f,.085f,.166f,.535f);
                if(power<.01f)return;
                float r=(b.width*.39f+43)*(.48f+.59f*(1-Pow(1-Clamp01(q*1.8f),3))+.14f*q);
                for(int j=0;j<8;j++)
                {
                    float s=139*i+81*j+7,theta=j*PI/4+.051f+.128f*Sin(s+age*17);
                    float flick=power*(.71f+.27f*Sin(s*4+age*46));
                    for(int k=0;k<=11;k++)
                    {
                        float v=k/11f, angle=theta+v*(.40f+.37f*Rand(s+3));
                        float rr=r*(1+.082f*Sin(6*angle+age*33)+.146f*(Rand(s+32*v)-.5f));
                        twig[k]=b.foot+V(rr*Cos(angle),-3+rr*.211f*Sin(angle)+9*(Rand(s+117*v)-.5f));
                    }
                    float z=j<4?near:b.depth+.13f;
                    Wire(twig,11,Purple?2.4f:3.45f,flick,z,true);
                    var p=twig[5];
                    Arc(p,p+V(Cos(theta+.34f)*(24+48*Rand(s+13)),-5-Rand(s+6)*31),s,2.4f,flick,z,8);
                    if(j%3==0) Spark(p,10,z,flick);
                }
            }

            // The cloud deck stays horizontal. Each channel originates just
            // inside a local fold, with no overall height change across the field.
            private Vector2 CloudRoot(int lane, float top, bool second)
            {
                if (lane==0) return second ? V(span*.295f,top-26) : V(-span*.19f,top-18);
                var edge=actors[lane < 0 ? 0 : count-1].foot;
                return lane<0 ? V(edge.x*(second?.79f:1.01f),top-(second?12:27))
                    : V(edge.x*(second?1.04f:.87f),top-(second?24:9));
            }

            // A sheet of lightning forks inside the cloud before the vertical
            // leader. Use the same route as it grows so it reads as one discharge.
            private void CloudArc(Vector2 from, Vector2 to, float progress, float strength, int seed)
            {
                if (strength<.015f || progress<=0) return;
                int n=RoundToInt(32*progress);
                if (n<1) return;
                Vector2 seam=Vector2.Lerp(from,to,.53f)-V(0,49);
                Fracture(twig,0,16,from,seam,seed,.229f);
                Fracture(twig,16,16,seam,to,seed+5,.191f);
                for (int k=0;k<=n;k++)
                {
                    path[k]=twig[k];
                    depth[k]=near;
                    float veil=Sin(k*.49f+seed+time*8f);
                    width[k]=(.75f+.37f*veil)*Lerp(.23f,1f,Ease(0,5,k));
                }
                Strip(n,Violet,19.5f,strength,6f);
                Glow(twig[n],103,49,near,Lilac,strength*.78f);
                Vector2 fork=twig[9], branch=twig[19];
                float dir=Sign(to.x-from.x);
                if (n>9) Arc(fork,fork+V(dir*89,-44),seed+11,3.39f,strength*Ease(9,17,n),near);
                if (n>19) Arc(branch,branch+V(dir*58,16),seed+15,2.79f,strength*Ease(19,26,n),near);
            }

            private float Storm(float t)
            {
                float finalAge=t-ThunderRoll.Finish;
                float cloud=Ease(.003f,.257f,time)*Ease(.76f,-.12f,finalAge);
                float top=Min(-403,-high*.64f);
                float spread=Max(span*1.74f,685);
                // An early flash runs across the left bank, briefly recedes,
                // then the two sides feed a single bright junction at the leader.
                float crawl=Bell(t,-.607f,-.493f,-.436f,-.309f);
                float first=Bell(t,-.426f,-.173f,-.064f,.130f);
                float charge=Bell(t,-.366f,-.148f,-.045f,.052f);
                float echo=Bell(finalAge,-ThunderRoll.FinalCharge,-.091f,.014f,.197f);
                float left=.80f*crawl+.39f*first+.11f*echo;
                float center=.19f*crawl+.62f*first+.38f*charge+.82f*echo;
                float right=.70f*first+.79f*echo;
                Quad(V(0,top-154-72*(1-cloud)),V(spread,0),V(0,303),near,Cloud,
                    new Color(left,center,right),cloud,time);

                // Draw from the whole bank while the ground is clear. The
                // converging sparks vanish into the leader, never strike a target.
                float drawIn=Bell(finalAge,-ThunderRoll.FinalCharge,-.095f,-.048f,.012f);
                if (drawIn>.01f)
                {
                    Vector2 focus=CloudRoot(0,top,true)-V(0,11);
                    float progress=Ease(-ThunderRoll.FinalCharge,-.081f,finalAge);
                    CloudArc(V(-.46f*spread,top-64),focus,progress,drawIn,37);
                    CloudArc(V(.51f*spread,top-71),focus,progress,drawIn*.91f,119);
                    float gather=Ease(-.205f,-.061f,finalAge);
                    CloudArc(V(-.21f*spread,top-115),focus,gather,drawIn*.88f,10);
                    CloudArc(V(.36f*spread,top-138),focus,gather,drawIn*.83f,171);
                    for (int j=0;j<26;j++)
                    {
                        float seed=67*j+2, angle=Tau*Rand(seed);
                        float u=Clamp01((finalAge+ThunderRoll.FinalCharge-.244f*Rand(seed+1))/.228f);
                        if (u<=0 || u>=1) continue;
                        float squeeze=1-u*u;
                        Vector2 offset=V((124+spread*.18f)*Cos(angle),47*Sin(angle)-31);
                        Vector2 p=focus+offset*squeeze;
                        float a=Sin(PI*u)*drawIn;
                        Quad(p,offset*(.043f+.075f*u),Normal(offset.normalized)*2.4f,near,Mist,
                            new Color(.92f,.68f,1),a);
                        Spark(p,6+8*u,near,a);
                    }
                    Glow(focus,293-121*gather,113-41*gather,near,Lilac,drawIn);
                    Glow(focus,117,48,near,new Color(.83f,.61f,1),drawIn);
                    Glow(focus,53,28,near,Color.white,drawIn*gather);
                }
                Vector2 chargeRoot=CloudRoot(0,top,false)-V(0,14);
                CloudArc(V(-.537f*spread,top-67),chargeRoot,Ease(-.607f,-.384f,t),
                    crawl+.83f*charge,103);
                CloudArc(V(.472f*spread,top-78),chargeRoot,Ease(-.426f,-.160f,t),
                    first*Ease(.038f,-.052f,t),75);
                if (charge>.01f)
                {
                    // Short tributaries trace the interior of the cloud. The
                    // narrow hot spot gives way to the bolt itself at contact.
                    CloudArc(V(.178f*spread,top-118),chargeRoot,Ease(-.351f,-.152f,t),charge*.83f,41);
                    CloudArc(V(-.338f*spread,top-108),chargeRoot,Ease(-.257f,-.096f,t),charge*.76f,60);
                    Glow(chargeRoot,221,87,near,Lilac,charge);
                    Glow(chargeRoot,104,38,near,new Color(.88f,.68f,1),charge);
                    Glow(chargeRoot,47,26,near,Color.white,charge);
                }
                for(int j=-1;j<=1;j++)
                {
                    if (count == 1 && j != 0) continue;
                    Vector2 p=CloudRoot(j,top,finalAge>=-ThunderRoll.FinalCharge);
                    float a=j<0 ? left : j==0 ? center : right;
                    if(a<.01f) continue;
                    Glow(p-V(0,39),254,124,near,Lilac,a*1.29f);
                    Glow(p,88,58,near,new Color(.88f,.66f,1),a);
                    if (t<-.092f) continue;
                    for(int d=-1;d<=1;d+=2)
                    {
                        float reach=d==j ? .173f : .342f;
                        Arc(p,p+V(d*spread*reach,-32-d*39+16*Sin(time*4.2f+j*21)),
                            j*7+d,2.76f,a,near,32);
                    }
                }

                int beat=ThunderRoll.DrawingAt(t);
                float age=t-ThunderRoll.Offset(beat);
                bool finish=beat==ThunderRoll.Count-1;
                float force=ThunderRoll.Strength(beat);
                MainStroke(age,top,beat,finish);
                StormSparks(t,top);
                if(age>=0)
                    for(int i=0;i<count;i++) Discharge(i,age,finish?1f:force*Ease(.143f,.054f,age));

                float light=finish ? Bell(age,-.032f,0,.12f,.58f) :
                    Bell(age,-.032f,0,.023f,.122f)*force;
                return Max(.35f*charge+.16f*first+.21f*drawIn,light);
            }

            private void MainStroke(float t, float top, int beat, bool finish)
            {
                int seed=finish?391:17;
                float lead=ThunderRoll.Lead(beat);
                float force=ThunderRoll.Strength(beat);
                float power=Bell(t,-lead,-.006f,finish?.124f:.018f,finish?.437f:.113f)*Min(1,force*1.22f);
                // Secondary flashes follow the previous bends rather than switching
                // the trunk, handedness and branching seed on every short pulse.
                float roll=Sin(time*9.5f)*9+Sin(time*27.2f)*4;
                nodes[0]=CloudRoot(0,top,finish);
                for(int j=1;j<6;j++)
                {
                    float f=j/6f;
                    float bend=(j%2==0?1:-1)*(finish?-1.12f:1)*(31-roll)*Sin(j*PI/6);
                    nodes[j]=nodes[0]*(1-f)+V(bend,0);
                }
                nodes[6]=Vector2.zero;
                Bolt(Trace(6,26+seed,.177f),t,271+seed,finish?21.7f+13.4f*Bell(t,-.014f,.004f,.045f,.154f):8.3f+6.1f*force,power,
                    finish?13:ThunderRoll.IsReturn(beat)?5:10,lead);
                // Return current races up the very same branch on contact.
                if (finish && t>=0 && t<.126f)
                {
                    int head=RoundToInt(48*Ease(-.034f,.084f,t));
                    float a=Ease(.126f,.036f,t);
                    for(int k=0;k<=head;k++) twig[k]=channel[48-k];
                    Wire(twig,head,14,a,near,true);
                    Glow(twig[head],140,126,near,Lilac,.65f*a);
                }
                Vector2 left=channel[10], rightFork=channel[15];
                for(int i=0;i<count;i++)
                {
                    float age=t;
                    var end=actors[i].Crown;
                    bool outer=count>1 && (i==0||i==count-1);
                    float sign=end.x<0?-1:1;
                    nodes[0]=outer?CloudRoot(i==0?-1:1,top,finish):sign<0?left:rightFork;
                    nodes[1]=Vector2.Lerp(nodes[0],end,.25f)+V(-sign*(29+roll),0);
                    nodes[2]=Vector2.Lerp(nodes[0],end,.48f)+V(sign*38,0);
                    nodes[3]=Vector2.Lerp(nodes[0],end,.72f)+V(-sign*(29-roll*.43f),0);
                    nodes[4]=end;
                    Bolt(Trace(4,seed+174+7*i,outer?.22f:.19f),age,seed+34+i*31,outer?7.64f:5.37f,
                        power*(outer && (finish?sign<0:sign>0)?.62f:1f),outer?5:3,outer?lead:lead*.57f);
                }
                // Short return paths light the cloud from within, even after the
                // initial sheet lightning has faded. Avoid a square end on the core.
                if (power>.01f)
                {
                    for (int j=-1;j<=1;j++)
                    {
                        if (count==1 && j!=0) continue;
                        Vector2 root=CloudRoot(j,top,finish);
                        float strength=power*(j==0?1f:(finish?j>0:j<0)?.82f:.38f);
                        for (int dir=-1;dir<=1;dir+=2)
                        {
                            float s=seed+11*j+dir;
                            Arc(root,root+V(dir*(37+45*Rand(s)),-23-38*Rand(s+5)),s,
                                j==0?4.25f:3.1f,strength*.81f,near);
                        }
                        Glow(root,119,72,near,Lilac,.91f*strength);
                        Glow(root,39,32,near,new Color(.97f,.81f,1),.95f*strength);
                    }
                }
                skyIndexCount = triangles.Count;
                if(t<0)return;
                if (finish)
                {
                    // The blast has a finite radius on its first visible frame.
                    // Only expand the front once contact has actually occurred.
                    ThunderBlowout(t,seed);
                    ThunderGroundBreak(t+.026f,seed);
                }
                float light=finish?Bell(t,0,.017f,.20f,.684f):Bell(t,0,.012f,.04f,.12f)*force*.82f;
                Glow(Vector2.zero,span*1.34f,116,near,Lilac,light*.70f);
                Glow(Vector2.zero,284,28,near,new Color(.79f,.57f,1),light);
                for(int j=0;j<15 && light>0;j++)
                {
                    float s=61*j+4+seed,phi=(j+.43f*Rand(s))*Tau/15;
                    float reach=Clamp01(t/(.101f+.13f*Rand(s+1)));
                    int n=1+(int)(31*(1-Pow(1-reach,2.8f)));
                    Fracture(twig,0,32,Vector2.zero,Dir(phi)*(span*(.71f+.53f*Rand(s+8))),s,.337f);
                    Wire(twig,n,j%3==0?4.6f:3.6f,light,near,true,.185f);
                    if(n>13)
                    {
                        var at=V(twig[13].x,twig[13].y*.185f);
                        Arc(at,at+V(91*Cos(phi+.71f),43*Sin(phi+.71f)),s+2,2.1f,light*.88f,near);
                    }
                }
                Glow(Vector2.zero,83,56,near,new Color(1,.88f,1),light*.98f);
                Burst(Vector2.zero,finish?t:t*2.65f,52+seed,finish?2.06f:1.31f*force,finish?31:15);
            }

            // A split-second return flash feeds the ground burst. Broken arcs climb
            // behind the silhouettes while the shorter shards pass in front of their feet.
            private void ThunderBlowout(float t, int seed)
            {
                if (t >= .39f) return;
                float flash=Bell(t,-.009f,.008f,.042f,.148f);
                float range=Clamp(radius*1.12f,247,530);
                float front=1-Pow(1-Clamp01((t+.037f)/.166f),3);
                Glow(V(0,-29),range*.91f,172,far,Lilac,flash);
                Glow(Vector2.zero,range*(.57f+front),28,near,new Color(.9f,.75f,1),flash*.86f);

                // Two crooked, rapidly separating shoulders frame the white core.
                for(int sign=-1;sign<=1;sign+=2)
                {
                    float spread=range*front;
                    Vector2 elbow=V(sign*spread*.42f,-spread*(sign>0?.38f:.29f));
                    Vector2 tip=V(sign*spread,-spread*(sign>0?.525f:.63f));
                    Fracture(twig,0,8,Vector2.zero,elbow,seed+sign*19,.17f);
                    Fracture(twig,8,8,elbow,tip,seed+sign*47,.16f);
                    Wire(twig,16,14.6f,flash,far,true);
                    Glow(tip,122,79,far,Lilac,flash*.83f);
                    Arc(elbow,elbow+V(sign*32,-spread*.33f),seed+sign*11,5,flash,far);
                }
                for(int j=0;j<18;j++)
                {
                    float s=seed+71*j;
                    float u=Clamp01((t+.043f-.021f*Rand(s+2))/(.22f+.16f*Rand(s+4)));
                    if(u<=0 || u>=1) continue;
                    int sign=(j&1)==0?-1:1;
                    float edge=Rand(s+5);
                    bool back=j%3!=0;
                    float reach=range*(.45f+.64f*edge);
                    float lift=back ? (123+181*Rand(s+3))*(1.18f-.61f*edge) : 15+54*Rand(s+3);
                    Vector2 outDir=V(sign*reach,-lift);
                    float head=1-Pow(1-u,3.5f);
                    float trail=head*Ease(.075f,.94f,u);
                    float a=Bell(u,0,.084f,.34f,1);
                    float z=back?far:near;
                    Vector2 foot=V(0,back?-6:12);
                    Vector2 tip=foot+outDir*head+V(0,lift*.64f*u*u);
                    Vector2 tail=foot+outDir*trail;
                    Vector2 axis=(tip-tail)*.5f;
                    Quad(tail+axis,axis,Normal(outDir.normalized)*(back?28:16),z,Mist,Lilac,.78f*a);
                    if (back)
                    {
                        Fracture(twig,0,16,tail,tip,s,.17f);
                        Wire(twig,16,5.6f+5.4f*Rand(s+9),a,z,true);
                        Vector2 fork=twig[10];
                        Arc(fork,fork+V(sign*38,-lift*.46f)*(1-u),s+3,2.85f,a,z,8);
                    }
                    else
                        Quad(tail+axis,Normal(outDir.normalized)*3.2f,axis,z,White,Color.white,a);
                    Spark(tip,8+14*(1-u),z,a,-sign*.44f);
                }
            }

            // A single irregular outward front on the last ground contact.
            // Each fragment advects away and breaks up; the centre stays clear.
            private void ThunderGroundBreak(float t, int seed)
            {
                if (t<0 || t>.36f) return;
                float shock=Bell(t,0,.013f,.047f,.19f);
                Glow(Vector2.zero,span*1.58f,46,near,new Color(.80f,.62f,1),shock);
                Glow(Vector2.zero,147,87,near,new Color(.96f,.83f,1),shock*.82f);
                for (int j=0;j<19;j++)
                {
                    float s=seed+j*43;
                    float u=Clamp01((t-.018f*Rand(s))/(.21f+.138f*Rand(s+1)));
                    if (u<=0 || u>=1) continue;
                    float angle=Tau*(j+.22f*Rand(s+2))/19;
                    float radius=(1-Pow(1-u,3))*Max(198,span)*(1.16f+.30f*Rand(s+3));
                    float sweep=.092f+.19f*Rand(s+4);
                    float a=Bell(u,0,.07f,.29f,1);
                    Vector2 start=Dir(angle)*radius;
                    Vector2 end=Dir(angle+sweep)*(radius*(.96f+.075f*Rand(s+7)));
                    Fracture(twig,0,8,Vector2.zero,end-start,s,.23f);
                    for (int k=0;k<=8;k++)
                    {
                        Vector2 pt=start+twig[k];
                        twig[k]=V(pt.x,pt.y*.187f);
                    }
                    float z=start.y<0?far:near;
                    Wire(twig,8,4.7f+4.1f*(1-u),a,z,true);
                    if (j%3==1)
                    {
                        Vector2 origin=twig[4];
                        Vector2 branch=V(47*Cos(angle),-33-47*Rand(s+8))*(1-u);
                        Arc(origin,origin+branch,s+9,2.85f,a,z,8);
                    }
                    Glow(V(start.x,start.y*.187f),67,21,z,Lilac,a*.87f);
                    Spark(V(start.x,start.y*.187f),(11+11*Rand(s+6))*(1-u),z,a,angle);
                }
            }

            // The suspended sparks keep moving through the gaps between flashes.
            private void StormSparks(float t, float top)
            {
                for(int i=0;i<52;i++)
                {
                    float s=97*i+11, p=Clamp01((t+.065f-.27f*Rand(s+12))/(.41f+.56f*Rand(s+4)));
                    if(p<=0||p>=1)continue;
                    Vector2 pos=V((Rand(s+6)-.5f)*(350+377*p),top+341*Rand(s+7)+206*p*p);
                    float a=Bell(p,0,.16f,.5f,1)*(.6f+.38f*Sin(22*t+s));
                    Spark(pos,(i%6==0?11:4)+4*Rand(s+1),near,a,-.28f);
                    Glow(pos,16,16,near,Lilac,a*.53f);
                }
            }

            private float Lightning(float t)
            {
                float age=t-WeatherHits[skill];
                if(skill==3)
                {
                    if (caster && t < .162f)
                    {
                        Vector2 gem=Palm(true);
                        float a=Bell(t,-.42f,-.045f,0,.162f)*(t<0?1:.63f);
                        Glow(gem,52,52,near,Ice,a*.85f);
                        Glow(gem,24,24,near,Color.white,a);
                        Spark(gem,13,near,a);
                        if(t<0)
                        {
                            for(int j=0;j<9;j++)
                            {
                                float p=Repeat(Rand(64*j+13)+t*2.82f,1);
                                Vector2 pos=gem+Dir(j*2.32f+t*2.6f)*((1-p)*(23+29*Rand(64*j+14)));
                                Spark(pos,5,near,a*Sin(PI*p));
                                if(j%3==0) Arc(gem,pos,j,1.45f,a*Sin(PI*p),near,8);
                            }
                            return 0;
                        }
                    }
                    for(int i=0;i<count;i++) Chain(i,Age(i));
                    return Bell(age,-.16f,0,.085f*count,.085f*count+.31f);
                }
                if(Purple) return Storm(age);
                Twins(age);
                for(int i=0;i<count;i++) Discharge(i,Age(i));
                return Bell(age,-.155f,.015f,.12f,.58f);
            }
        }
    }
}
