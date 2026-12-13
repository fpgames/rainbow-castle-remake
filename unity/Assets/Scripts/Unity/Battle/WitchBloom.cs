using UnityEngine;

namespace RainbowEngine.Unity.Battle
{
    public sealed partial class HD2DBattleVfxSystem
    {
        private static readonly Color FernShade = new Color(0.007f,0.089f,0.048f);
        private static readonly Color YoungLeaf = new Color(0.49f,1.34f,0.32f);
        private static readonly Color PetalCream = new Color(1.54f,1.45f,0.82f);
        private static readonly Color PetalPink = new Color(1.61f,0.39f,0.66f);
        private static readonly Color PetalLilac = new Color(0.76f,0.45f,1.62f);

        // Each flower opens from a closed bud. The outer whorl opens first, exposing
        // a second row of petals and the warm pollen head. Local units are body heights.
        private static void Blossom(WitchGeometry g, Vector3 p, int id, float r, float open, float opacity, float t)
        {
            if (open < 0.006f || opacity < 0.004f) return;
            float turn = id*2.4f + 0.15f*Mathf.Sin(13*t+id);
            float tilt = 0.58f+0.42f*Scatter(id,6);
            int count = id%3==0 ? 7 : 5;
            Color tip = id%7==1 ? PetalLilac : (id%4==0 ? PetalPink : PetalCream);
            bool doubleBloom = r>0.047f;
            for (int j=0;j<(doubleBloom ? 2 : 1);j++)
            {
                float o = Mathf.SmoothStep(0,1,(open-j*0.19f)/(1-j*0.19f));
                if (o<=0) continue;
                float len = r*(j==0 ? 1 : 0.62f);
                for (int i=0;i<count;i++)
                {
                    float phi = turn + (i+j*0.5f)*6.28318f/count;
                    Vector3 d = new Vector3(Mathf.Cos(phi), Mathf.Sin(phi)*tilt, Mathf.Sin(phi)*(1-tilt));
                    Vector3 n = new Vector3(-d.y,d.x,0);
                    for (int k=0;k<=6;k++)
                    {
                        float u=k/6f;
                        float s=Mathf.Sin(u*Mathf.PI);
                        Vector3 at = p + (d*(u*o) + Vector3.up*(u*(1-o)*0.68f+0.18f*s)
                            +Vector3.back*(0.28f*s+0.05f*j))*len;
                        float w = len*(0.08f+0.35f*o)*Mathf.Sqrt(Mathf.Max(0,s))*Mathf.Lerp(0.45f,1,u);
                        Color col = Color.Lerp(j==0 ? new Color(0.77f,0.14f,0.18f) : Pollen,tip,
                            Mathf.SmoothStep(0,1,u*1.4f));
                        col.a = opacity*Mathf.Clamp01(open*4);
                        g.Pair(at-n*w,at+n*w,u,14,col);
                    }
                }
            }
            float flower = open*opacity;
            g.Fleck(p,Vector3.right*r*0.33f,Vector3.up*r*0.36f,new Color(0.66f,0.16f,0.025f),flower,12);
            g.Fleck(p+Vector3.up*r*0.04f,Vector3.right*r*0.21f,Vector3.up*r*0.23f,Pollen,flower,12);
            if (doubleBloom) g.Glow(p,r*0.93f,Pollen,0.19f*flower);
        }

        // Roots are fixed on the stage. Once a shoot curls around the hem,
        // its upper knots track the tilted sprite, even during cast recovery.
        private static Vector3 MantleShoot(int i, float u, float t, Vector3 delta, Quaternion tilt)
        {
            float bend = Mathf.Sin(u*Mathf.PI);
            float sway = 0.015f*u*u*Mathf.Sin(9*t + i*2.3f + u*3);
            float x = i == 0 ? Mathf.Lerp(-0.32f,0.015f,u) + 0.096f*Mathf.Sin(u*6.3f)
                    : i == 1 ? Mathf.Lerp(0.29f,0.155f,u) - 0.143f*bend
                    : Mathf.Lerp(-0.16f,-0.29f,u) + 0.066f*Mathf.Sin(u*5.3f);
            float y = u*(i == 0 ? 0.60f : i == 1 ? 0.435f : 0.345f);
            float z = Mathf.Lerp(0.09f,-0.082f,Mathf.SmoothStep(0,1,u*4.6f)) - 0.046f*bend;
            var knot = new Vector3(x+sway,y,z);
            return Vector3.Lerp(knot,delta+tilt*knot,Mathf.SmoothStep(0,1,u*3.4f));
        }

        private static void MantleFlowers(WitchGeometry g, float t, Vector3 delta, Quaternion tilt)
        {
            for (int i=0; i<3; i++)
            {
                float age = (t-0.078f-i*0.038f)/(0.337f-i*0.046f);
                float reach = Mathf.SmoothStep(0,1,age);
                float fade = Mathf.SmoothStep(1,0,(t-0.705f+0.038f*i)/0.244f);
                if (reach*fade<0.005f) continue;
                for (int k=0;k<=24;k++)
                {
                    float u = k/24f;
                    Vector3 p = MantleShoot(i,u*reach,t,delta,tilt);
                    Vector3 v = MantleShoot(i,u*reach+0.005f,t,delta,tilt)-p;
                    Vector3 n = new Vector3(-v.y,v.x,0).normalized*(0.009f-0.006f*u);
                    Color c = Color.Lerp(FernShade,YoungLeaf,0.35f+0.49f*u);
                    c.a = fade;
                    g.Pair(p-n,p+n,u,9,c);
                }
                int nodes = 9-2*i;
                for (int k=1; k<=nodes; k++)
                {
                    float u = k/(nodes+1f);
                    float f = Mathf.SmoothStep(0,1,(reach-u)*6);
                    if (f<=0) break;
                    float sign = (k+i)%2==0 ? -1 : 1;
                    Vector3 start = MantleShoot(i,u,t,delta,tilt);
                    Vector3 dir = new Vector3(sign*(0.065f+0.023f*Mathf.Sin(k)),0.042f+0.019f*Mathf.Sin(7*t+k),-0.014f)*f;
                    Barb(g,start,dir,0.019f*f,sign*0.013f,FernShade,YoungLeaf,fade,true);
                    if (k%4==0)
                        Blossom(g,start+dir*0.72f,8*i+k,0.036f,Mathf.SmoothStep(0,1,(age-u)*3),fade,t);
                }
                var end = MantleShoot(i,reach,t,delta,tilt);
                float open = Mathf.SmoothStep(0,1,(age-0.77f)*2.43f);
                g.Glow(end,0.104f,Mint,0.23f*fade*(1-open*0.58f));
                Blossom(g,end,i==0 ? 3 : i==1 ? 8 : 1,0.065f-0.007f*i,open,fade,t);
            }
        }

        private static Vector3 HerbPoint(int i, float u, float t)
        {
            bool tall = i<8;
            float side = i%2==0 ? -1 : 1;
            float tier = i/2;
            float r = Scatter(i,18);
            float angle = i*2.4f;
            float sway = Mathf.Sin(7*t+angle+u*2)*u*u;
            if (!tall)
            {
                // A low meadow spreads on the stage floor, including in front of the boots.
                float radius = 0.15f+0.63f*r;
                float h = (0.089f+0.18f*Scatter(i,2))*(0.58f+0.52f*r);
                Vector3 basePos = new Vector3(Mathf.Cos(angle)*radius,0.012f,Mathf.Sin(angle)*radius*0.52f);
                return basePos + new Vector3(side*(0.093f*u*u+0.021f*sway),h*u,0.048f*u*Mathf.Sin(i));
            }
            // This stem grows on the camera side of the cloak. Even its most
            // recessed leaf stays in front of the 14-degree sprite plane.
            if (i==0)
            {
                float frontX = -0.255f - 0.065f*u - 0.049f*Mathf.Sin(8.3f*u-1.1f)
                             - 0.017f*sway + 0.118f*Mathf.SmoothStep(0,1,(u-0.64f)/0.36f);
                return new Vector3(frontX,0.014f+0.985f*u,-0.176f+0.158f*u);
            }
            float bow = Mathf.Sin((u*1.72f+0.21f*tier)*Mathf.PI);
            float spread = 0.18f+0.115f*tier+0.096f*r;
            float x = Mathf.Lerp(0.12f+0.057f*tier,0.18f+spread,Mathf.SmoothStep(0,1,u*1.66f))
                    +u*(0.105f*bow+0.04f*sway);
            float y = 0.022f+u*(1.045f-tier*0.177f-0.074f*r);
            return new Vector3(side*x,y,0.19f+0.098f*Mathf.Sin(4*u+angle)+0.25f*u);
        }

        private static void GroundCover(WitchGeometry g, float t)
        {
            // Stagger shoots by distance. Each rosette has a contact shadow and fans
            // out from its own root, sharing the same ground plane as the tall stems.
            for (int i=0;i<62;i++)
            {
                float theta = 2.4f*i;
                float r = Mathf.Sqrt(Scatter(i,12));
                float age = (t-0.122f*r)/0.22f;
                float open = Mathf.SmoothStep(0,1,age);
                float alpha = Mathf.SmoothStep(1,0,(t-0.65f-0.06f*r)/0.27f);
                if (open*alpha<0.005f) continue;
                Vector3 root = new Vector3(0.81f*r*Mathf.Cos(theta),0.012f,0.37f*r*Mathf.Sin(theta));
                float size = (0.07f+0.074f*Scatter(i,1))*open;
                g.Fleck(root,Vector3.right*size,Vector3.forward*size*0.72f,FernShade,0.56f*alpha,3);
                for (int j=0;j<4;j++)
                {
                    int id = 4*i+j;
                    float a = theta+j*1.74f;
                    float lean = 0.48f+0.56f*Scatter(id,20);
                    float blade = size*(0.66f+0.43f*Scatter(id,2));
                    Vector3 p = root + Vector3.up*0.025f*open;
                    float sway = Mathf.Sin(t*9+theta);
                    var d = new Vector3(lean*Mathf.Cos(a)+0.14f*sway,0.67f-0.32f*lean,0.76f*Mathf.Sin(a))*blade;
                    var mid = root + new Vector3(d.x*0.31f,blade*0.75f,d.z*0.52f);
                    var width = Vector3.right*blade*(0.071f+0.061f*Scatter(id,9));
                    Color c = Color.Lerp(new Color(0.025f,0.31f,0.115f),YoungLeaf,0.48f*Scatter(id,12));
                    c.a=alpha;
                    var dark = FernShade; dark.a=alpha;
                    g.Pair(root,root,0,9,dark);
                    g.Pair(mid-width,mid+width,0.52f,9,c);
                    g.Pair(p+d,p+d,1,9,c);
                }
            }
        }

        private static void Wildflowers(WitchGeometry g, float t)
        {
            GroundCover(g,t);
            // Floor and canopy have different starting times. Blossoms stay attached
            // to the moving stem, then disperse on the wind independently.
            // Transparent foliage does not write depth. Draw the tall rear
            // stems first, then the near stem and finally the short meadow.
            for (int pass=0;pass<49;pass++)
            {
                int i = pass<8 ? (pass+1)%8 : pass;
                bool tall = i<8;
                float birth = tall ? 0.052f+0.102f*Scatter(i,17) : 0.128f*Scatter(i,18);
                float duration = tall ? 0.32f+0.077f*Scatter(i,4) : 0.16f+0.13f*Scatter(i,7);
                float age = (t-birth)/duration;
                float startFade = 0.58f+0.19f*Scatter(i,13);
                float alpha = Mathf.SmoothStep(1,0,(t-startFade)/(0.986f-startFade));
                if (age<=0 || alpha<=0) continue;
                float reach = Mathf.SmoothStep(0,1,age);
                int knots = tall ? 26 : 7;
                Color fresh = Color.Lerp(YoungLeaf,Mint,Scatter(i,9));
                for (int k=0;k<=knots;k++)
                {
                    float x = k/(float)knots;
                    float u=x*reach;
                    Vector3 tip = HerbPoint(i,u,t);
                    Vector3 d = HerbPoint(i,u+0.013f,t)-tip;
                    Vector3 n = new Vector3(-d.y,d.x,0).normalized;
                    var w = n*((tall ? (i==0 ? 0.014f : 0.011f) : 0.0055f)*(1-0.69f*x)*Mathf.Sqrt(alpha));
                    Color c = Color.Lerp(FernShade,fresh,0.29f+0.65f*x);
                    c.a = alpha;
                    g.Pair(tip-w,tip+w,x,9,c);
                }
                int nodes = tall ? 10 : 4;
                for (int k=1;k<=nodes;k++)
                {
                    float u = k/(nodes+1f);
                    float f = Mathf.SmoothStep(0,1,(reach-u)*(tall ? 5.6f : 3.8f));
                    if (f<=0) break;
                    int id = i*13+k;
                    float sign = (i+k)%2==0 ? -1 : 1;
                    float len = (tall ? 0.096f : 0.057f)*(0.78f+0.75f*Scatter(id,5))*f;
                    float angle = 0.25f + 0.71f*Scatter(id,3)+0.18f*Mathf.Sin(9*t+id)+0.63f*(1-f);
                    // Fan away from the fingers, then cross the lower lock of hair.
                    if (i==0)
                    {
                        if (k==4 || k==5) sign=-1;
                        if (k==3) { sign=1; angle=0.32f; len=0.118f*f; }
                        if (k==6) { sign=-1; len*=0.78f; }
                        if (k==7) { sign=1; angle=0.41f+0.09f*Mathf.Sin(7*t); len=0.078f*f; }
                        if (k==9) { sign=-1; angle=0.63f; len=0.063f*f; }
                    }
                    Vector3 d = new Vector3(sign*Mathf.Cos(angle),Mathf.Sin(angle),0.48f*Mathf.Cos(id*3.7f));
                    var p = HerbPoint(i,u,t);
                    var hue = Color.Lerp(fresh,YoungLeaf,0.56f*Scatter(id,16));
                    if (i==0) hue=Color.Lerp(hue,new Color(0.72f,1.10f,0.19f),0.53f);
                    Barb(g,p,d*len,len*(tall ? 0.275f : 0.179f),sign*len*0.16f,FernShade,hue,alpha,true);
                    if (tall && (i==0 ? (k==3 || k==7) : (k+i)%3==0))
                    {
                        var center = p+d*len*0.85f;
                        float o = Mathf.SmoothStep(0,1,(age-0.19f-u*0.82f)/0.43f);
                        Blossom(g,center,id,i==0 ? 0.037f : 0.033f+0.021f*Scatter(id,20),o,alpha,t);
                    }
                }
                Vector3 end = HerbPoint(i,reach,t);
                float bloom = Mathf.SmoothStep(0,1,(age-0.76f)/0.54f);
                if (tall || i%3!=1)
                {
                    float r = tall ? 0.057f+0.034f*Scatter(i,26) : 0.021f+0.022f*Scatter(i,14);
                    Blossom(g,end,i,i==0 ? 0.061f : r,bloom,alpha,t);
                }
                if (tall) g.Glow(end,0.096f,fresh,0.29f*alpha*Envelope(age,0.64f));
            }
            // Wind carries individual petals away from their own flowers.
            for (int j=0;j<69;j++)
            {
                float birth = 0.41f+0.29f*Scatter(j,4);
                float u = (t-birth)/(0.28f+0.13f*Scatter(j,15));
                if (u<=0 || u>=1) continue;
                int i = (j*23)%49;
                if (i>=8 && i%3==1) continue;
                float a = j*2.4f+u*5.4f;
                var pt = HerbPoint(i,1,birth)+new Vector3(0.18f+0.22f*Mathf.Cos(a),0.37f+0.23f*Scatter(j,6),0.29f*Mathf.Sin(a))*u;
                float e = Envelope(u,0.21f)*Mathf.SmoothStep(1,0,(t-0.82f)/0.17f);
                Color hue = j%4==0 ? PetalPink : (j%3==0 ? PetalLilac : PetalCream);
                Barb(g,pt,Axis(a)*0.044f,0.012f*e,0.007f,hue,PetalCream,e,true);
            }
        }
    }
}
