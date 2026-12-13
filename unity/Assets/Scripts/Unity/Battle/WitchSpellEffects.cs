using System.Collections;
using UnityEngine;

namespace RainbowEngine.Unity.Battle
{
    // First encounter (#16). The return encounter keeps its original brushes and timing.
    public sealed partial class HD2DBattleVfxSystem
    {
        private static readonly Color Pollen = new Color(1.82f, 1.54f, 0.48f);

        private static Vector3 Axis(float a) => new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);

        // The two sides of each curved barb catch different amounts of light.
        private static void Barb(WitchGeometry g, Vector3 start, Vector3 axis, float w, float bend,
            Color shade, Color edge, float alpha, bool leaf = false)
        {
            Vector3 n = new Vector3(-axis.y, axis.x, 0).normalized;
            for (int k = 0; k <= 10; ++k)
            {
                float q = k*0.1f;
                float arch = Mathf.Sin(q * Mathf.PI);
                Vector3 p = start + axis*q + n*(bend*arch);
                float width = w*arch*(leaf ? 1f : 1.6f-1.2f*q);
                Color c = Color.Lerp(shade,edge,q*q);
                c.a = alpha;
                g.Pair(p-n*width,p+n*width,q,leaf ? 8 : 9,c);
            }
        }

        private static void Spark(WitchGeometry g, Vector3 p, Vector3 d, float r, Color c, float alpha)
        {
            Vector3 n = new Vector3(-d.y,d.x,0).normalized;
            g.Fleck(p,d*(r*1.08f),n*(0.70f*r),c,alpha,11);
        }

        private static Vector3 BriarPath(Vector3 delta, float u) =>
            delta*u + new Vector3(0,0.255f,-0.32f)*Mathf.Sin(Mathf.PI*u)
                    - Vector3.up*(0.086f*Mathf.Sin(2*Mathf.PI*u));

        // A continuous strip starts in the hand, narrows behind the tip and
        // unthreads on contact. Its past positions follow the original arc.
        private static void BriarWake(WitchGeometry g, Vector3 delta, float u, float t, float drain)
        {
            float length = Mathf.Min(u,0.48f)*(1-drain);
            if (length < 0.001f) return;
            float grow = Mathf.SmoothStep(0,1,u*6f);
            for (int j=0;j<3;j++)
            for (int k=0;k<=28;k++)
            {
                float x=k/28f;
                float a=u-(1-x)*length;
                Vector3 dir=(BriarPath(delta,a+0.002f)-BriarPath(delta,a)).normalized;
                Vector3 n=new Vector3(-dir.y,dir.x,0).normalized;
                float turn=a*11-4.2f*t+j*2.094f;
                Vector3 radial = n*Mathf.Cos(turn)+Vector3.forward*Mathf.Sin(turn);
                float taper=Mathf.Sin(x*Mathf.PI)*grow*(1-drain);
                Vector3 p=BriarPath(delta,a)+radial*(0.137f*taper);
                Vector3 w=n*(taper*(j==0 ? 0.058f : 0.022f));
                Color c=Color.Lerp(ThornInk,j==1 ? Mint : Orchid, 0.17f+0.81f*x);
                c.a=Mathf.SmoothStep(0,1,x*1.83f)*(1-drain)*grow;
                g.Pair(p-w,p+w,x,16,c,turn);
            }
            for (int k=0;k<36;k++)
            {
                float lag=0.54f*Scatter(k,12);
                float age=lag+drain*0.39f;
                if (age>=u || age>0.54f) continue;
                float spin=k*2.4f+age*2.25f;
                Vector3 d=(BriarPath(delta,u-lag+0.005f)-BriarPath(delta,u-lag)).normalized;
                var n=new Vector3(-d.y,d.x,0);
                var p=BriarPath(delta,u-lag)+(n*Mathf.Cos(spin)+Vector3.forward*Mathf.Sin(spin))*(0.066f+age*0.58f);
                float e=Mathf.Sin(age*5.81f)*grow*(1-drain);
                Color c=k%3==0 ? Mint : Orchid;
                g.Fleck(p,d*(0.036f+0.075f*Scatter(k,9)),n*0.014f,c,e,12);
            }
        }

        // Alternating bevels on the black thorn turn through a ribbon of reflected
        // green light. The three short hooks trail the rib, leaving the point clear.
        private static void BriarPoint(WitchGeometry g, Vector3 head, Vector3 dir, float size, float t)
        {
            var n=new Vector3(-dir.y,dir.x,0).normalized;
            float spin=6.13f*t;
            var root=head-dir*(1.04f*size);
            g.Glow(head-dir*(0.35f*size),0.37f*size,Orchid,0.18f);
            for (int j=0;j<3;j++)
            {
                float angle=spin+j*2.094f;
                Vector3 radial=n*Mathf.Cos(angle)+Vector3.forward*Mathf.Sin(angle);
                bool far=radial.z>0;
                if (far) Hook(g,head,dir,radial,size,angle);
            }
            for (int k=0;k<=16;k++)
            {
                float x=k/16f;
                float arch=Mathf.Sin(x*3.14159f);
                var center=root+size*(dir*1.04f*x - n*(0.039f*arch));
                float width=size*arch*0.137f*(1.46f-1.16f*x);
                var cross=n*width;
                Color c=Color.Lerp(WitchViolet,Mint,Mathf.SmoothStep(0,1,(x-0.3f)*1.9f));
                g.Pair(center-cross,center+cross,x,17,c,spin);
            }
            for (int j=0;j<3;j++)
            {
                float angle=spin+j*2.094f;
                Vector3 radial=n*Mathf.Cos(angle)+Vector3.forward*Mathf.Sin(angle);
                if (radial.z<=0) Hook(g,head,dir,radial,size,angle);
            }
            g.Glow(head-dir*0.072f,0.124f*size,Mint,0.43f);
            g.Fleck(head-dir*0.045f,dir*(0.139f*size),n*(0.026f*size),FlameHeart,1,12);
        }

        private static void Hook(WitchGeometry g,Vector3 head,Vector3 dir,Vector3 radial,float size,float angle)
        {
            Vector3 root=head-0.385f*size*dir;
            for (int k=0;k<=12;k++)
            {
                float x=k/12f;
                float arch=Mathf.Sin(x*Mathf.PI);
                var p=root + size*(radial*(0.277f*x-0.097f*arch)-dir*(0.68f*x));
                var w=(radial+dir*0.24f)*(0.064f*arch*size*(1.47f-x));
                g.Pair(p-w,p+w,x,17,Color.Lerp(ThornInk,Orchid,0.36f+0.58f*x),angle);
            }
        }

        public IEnumerator FlyBriar(Vector3 start, Vector3 target, float speed, bool miss, HD2DBattleStage stage)
        {
            Vector3 delta=target-start;
            if (miss) delta+=new Vector3(0.76f,1.05f,0.12f);
            using (var g=new WitchGeometry(transform,"VFX_Briar",start,1))
            try
            {
                for (float t=0;t<1;t+=Time.deltaTime*speed/0.44f)
                {
                    g.Begin();
                    float u=t*(0.655f+0.345f*t);
                    Vector3 head=BriarPath(delta,u);
                    Vector3 dir=(BriarPath(delta,u+0.005f)-head).normalized;
                    float size=Mathf.Min(0.89f,head.magnitude/1.08f);
                    BriarWake(g,delta,u,t,0);
                    float bud=Mathf.SmoothStep(1,0,t/0.38f);
                    g.Glow(Vector3.zero,0.13f,Mint,bud*0.37f);
                    if (size>0) BriarPoint(g,head,dir,size*(miss ? Mathf.SmoothStep(1,0,(t-0.84f)*6.25f) : 1),t);
                    g.Flush();
                    stage.SetDynamicVfxLight(0,start+head,Mint,1.6f+1.2f*size,1.31f,localLight:true);
                    yield return null;
                }
                StartCoroutine(ReelBriar(start,delta,speed));
            }
            finally { if (stage) stage.ClearDynamicVfxLight(0); }
        }

        private IEnumerator ReelBriar(Vector3 start, Vector3 delta, float speed)
        {
            using (var g=new WitchGeometry(transform,"VFX_BriarWake",start,1))
            {
                for (float u=0;u<1;u+=Time.deltaTime*speed/0.115f)
                {
                    g.Begin();
                    BriarWake(g,delta,1,1+u*0.24f,u*(2-u));
                    g.Flush();
                    yield return null;
                }
            }
        }

        // Only a thorn striking a hero uses this directional burst.
        public void PlayBriarContact(Vector3 center, bool critical, float speed, HD2DBattleStage stage)
        {
            stage.SetDynamicVfxLight(1,center+Vector3.back*0.18f,Mint,critical ? 4.7f : 3.4f,
                0.81f,0.118f/speed,localLight:true);
            StartCoroutine(BriarContact(center,critical,speed,Mint));
        }

        private IEnumerator BriarContact(Vector3 center, bool critical, float speed, Color glint)
        {
            float radius=(critical ? 1.24f : 1)*0.76f;
            Vector3 origin=center+new Vector3(0.087f,0.023f,-0.33f);
            const float axis=-0.58f;
            var fwd=Axis(axis);
            var side=Axis(axis+Mathf.PI*0.5f);
            using (var g=new WitchGeometry(transform,"VFX_BriarContact",origin,radius))
            {
                for (float t=0;t<1;t+=Time.deltaTime*speed/0.48f)
                {
                    g.Begin();
                    float flash=Mathf.SmoothStep(1,0,t*4.3f);
                    Color core=Color.Lerp(glint, new Color(2.21f,2.47f,1.71f),0.66f);
                    if (flash>0)
                    {
                        g.Glow(Vector3.zero,0.33f,glint,0.53f*flash);
                        g.Fleck(Vector3.zero,fwd*(0.52f*flash),side*0.046f,core,flash,12);
                        g.Fleck(Vector3.zero,side*(0.17f*flash),fwd*0.033f,core,flash,12);
                    }
                    int count=critical ? 64 : 43;
                    for (int i=0;i<count;i++)
                    {
                        float q=Scatter(i,5);
                        float u=(t-0.076f*Scatter(i,7))*(1+0.77f*Scatter(i,12));
                        if (u<=0 || u>=1) continue;
                        bool fragment=i<7;
                        float angle=axis+((Scatter(i,19)-0.5f)*(fragment ? 2.48f : 1.83f));
                        if (i%7==2) angle+=Mathf.PI;
                        var velocity=Axis(angle)*(0.51f+1.09f*q);
                        velocity.z=0.45f*(Scatter(i,4)-0.5f);
                        float lift=fragment ? 0.47f : 0.16f;
                        float drag=u*(2-u);
                        var p=velocity*drag+Vector3.up*(lift*u-0.84f*u*u);
                        var tangent=(velocity*(2-2*u)+Vector3.up*(lift-1.68f*u)).normalized;
                        float e=Envelope(u,0.09f);
                        Color c=i%3==0 ? glint : (fragment ? Orchid : Mint);
                        if (fragment)
                        {
                            float roll=u*(5.5f+4.1f*q)+i;
                            Vector3 d=Axis(angle+u*u*(i%2==0 ? 3 : -3));
                            Vector3 w=Vector3.Cross(d,Vector3.forward)*Mathf.Cos(roll)+Vector3.forward*Mathf.Sin(roll);
                            float r=e*(0.047f+q*0.106f);
                            for(int k=0;k<=5;k++)
                            {
                                float x=k/5f;
                                float curve=Mathf.Sin(x*Mathf.PI);
                                var pos=p+r*(d*(2*x-1)+w*(0.31f*curve));
                                var cut=w*(r*0.35f*curve);
                                var tone=Color.Lerp(ThornInk,c,(0.56f+0.38f*Mathf.Sin(roll)));
                                tone.a=e;
                                g.Pair(pos-cut,pos+cut,x,17,tone,roll);
                            }
                        }
                        else
                        {
                            var n=Vector3.Cross(tangent,Vector3.forward);
                            float len=(0.036f+0.111f*q)*(1.0f-0.91f*u);
                            g.Fleck(p,tangent*len,n*(0.011f+0.009f*q),Color.Lerp(c,core,e*e*0.72f),e,12);
                            if (i%5==0) g.Glow(p,0.062f,c,e*0.29f);
                        }
                    }
                    g.Flush();
                    yield return null;
                }
            }
        }

        private static Vector3 ShootPoint(float u, int j)
        {
            float sign = j%2==0 ? -1 : 1;
            float a = u*5.4f + 0.37f*j;
            float w = (0.31f-0.064f*Mathf.Cos(a)+0.11f*Mathf.Sin(3.14f*u));
            return new Vector3(sign*w*Mathf.SmoothStep(0.31f,1,u*4),0.033f+u*(1.03f-0.093f*j),
                              0.12f+0.24f*Mathf.Sin(a-1.4f));
        }

        public void PlayWitchMend(HD2DBattleActorView target, float duration, HD2DBattleStage stage)
            => StartCoroutine(Foliage(target,target.FootWorldPos,target.VisualBodyHeight,duration,stage));

        private IEnumerator Foliage(HD2DBattleActorView target, Vector3 foot, float h, float duration, HD2DBattleStage stage)
        {
            Color hue = Mint;
            using (var g = new WitchGeometry(transform,"VFX_ForestAwakens",foot,h))
            try
            {
                for (float t=0;t<1;t+=Time.deltaTime/duration)
                {
                    g.Begin();
                    if (!target) yield break;
                    Wildflowers(g,t);
                    MantleFlowers(g,t,(target.transform.position-foot)/h,target.transform.rotation);
                    float e = Envelope(t,0.37f);
                    for (int i=0;i<78;i++)
                    {
                        float u = (t-0.34f*Scatter(i,15))/(0.47f+0.18f*Scatter(i,3));
                        if (u<0 || u>=1) continue;
                        float r = Scatter(i,7);
                        float a = i*2.4f+u*3.5f;
                        float radius = 0.21f+0.37f*r-0.16f*u;
                        var p = Orbit(a,radius,0.028f+u*(0.74f+0.54f*r));
                        float f = Envelope(u,0.38f);
                        Color c = i%4==0 ? Pollen : hue;
                        Spark(g,p,Axis(1.57f+0.24f*Mathf.Cos(a))*1.8f,0.008f+0.013f*r,c,f);
                    }
                    g.Flush();
                    for (int j=0;j<2;j++)
                    {
                        var pos = foot+h*ShootPoint(Mathf.SmoothStep(0,1,t*1.45f),j);
                        stage.SetDynamicVfxLight(j,pos,hue,e*4.5f,h*1.17f);
                    }
                    yield return null;
                }
            }
            finally
            {
                if (stage) { stage.ClearDynamicVfxLight(0); stage.ClearDynamicVfxLight(1); }
            }
        }

        public void GatherForestBud(Vector3 hand, float h, float duration, HD2DBattleStage stage)
            => StartCoroutine(Gather(hand,h,duration,stage));

        private IEnumerator Gather(Vector3 hand, float h, float duration, HD2DBattleStage stage)
        {
            Color c = new Color(0.16f,1.28f,0.64f);
            stage.PulseVfxLight(hand,c,2.95f,1.86f,duration);
            using (var g = new WitchGeometry(transform,"VFX_ForestBud",hand,h))
            {
                for (float t=0;t<1;t+=Time.deltaTime/duration)
                {
                    float e = Envelope(t,0.70f);
                    g.Begin();
                    g.Glow(Vector3.zero,0.102f,c,0.17f*e);
                    for (int i=0;i<8;i++)
                    {
                        float angle = t*3.5f+i*2.4f;
                        Vector3 d = Orbit(angle,0.052f+0.07f*Scatter(i,9),0.035f+0.12f*Scatter(i,3));
                        Barb(g,Vector3.zero,d*e,0.029f*e,Mathf.Sin(angle)*0.034f,c,Pollen,e,true);
                    }
                    for (int i=0;i<44;i++)
                    {
                        float u = Mathf.Clamp01(t*1.56f-0.54f*Scatter(i,7));
                        float a = i*2.4f + u*1.8f;
                        var p = Orbit(a,0.43f*(1-u),(Scatter(i,5)-0.56f)*0.73f*(1-u));
                        Spark(g,p,Axis(a),0.014f,c,Envelope(u,0.45f));
                    }
                    g.Flush();
                    yield return null;
                }
            }
        }
    }
}
