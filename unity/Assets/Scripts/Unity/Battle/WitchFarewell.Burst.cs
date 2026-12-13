using UnityEngine;

namespace RainbowEngine.Unity.Battle
{
    internal sealed partial class WitchFarewell
    {
        // The clasp gives way just after the light streams converge. The
        // pressure front clears the centre before the large moth opens.
        internal const float Unseal = FirstWing + 0.19f;
        private static readonly Color Lilac = new Color(1.78f,0.96f,3.24f);
        private static readonly Color Mint = new Color(0.62f,2.22f,1.51f);

        private static float BurstLight(float seconds) =>
            Pulse(Unseal-0.052f,Unseal+0.051f,Unseal+0.34f,seconds);

        // Four fans echo the two lobes of each wing. Fast tips split into
        // scales along the folds while slower motes boil up behind them.
        private readonly struct Spray
        {
            private readonly Vector3 ray, lift, curl;
            public readonly float Life, Delay, Size;
            public readonly Color Hue;

            public Spray(int i)
            {
                int side = i%2==0 ? -1 : 1;
                bool upper = (i/2)%3!=0;
                float a = upper ? 0.09f+1.10f*Hash(i,102) : -0.08f-0.75f*Hash(i,102);
                float span = (upper ? 1.18f : 0.79f)*(0.40f+0.60f*Hash(i,103));
                float height = upper ? 0.84f : 0.62f;
                ray = Tilt * new Vector3(side*Mathf.Cos(a)*span,Mathf.Sin(a)*height*span,
                    -0.33f + 0.45f*Hash(i,104));
                lift = Tilt * new Vector3(-side*(0.05f+0.22f*Hash(i,105)),
                    (upper ? 0.05f : 0.18f)+0.24f*Hash(i,106),-0.12f*Hash(i,107));
                // Bend along the cloak first, then climb in two loose curls.
                float turn = (upper ? -1f : 1f)*(0.039f + 0.119f*Hash(i,118));
                curl = Tilt * new Vector3(-side*Mathf.Sin(a),Mathf.Cos(a),0.27f)*turn;
                Delay = 0.119f*Hash(i,108);
                Life = 0.42f+0.64f*Hash(i,109);
                Size = 0.0022f+0.0084f*Hash(i,110);
                Hue = Hash(i,111)<0.31f ? Color.Lerp(Soul,Mint,Hash(i,112))
                    : Color.Lerp(Heather,Lilac,Hash(i,113));
            }

            public Vector3 Point(float u)
            {
                float travel = 1f-Mathf.Exp(-5f*u);
                return Heart + ray*travel + curl*(4f*travel*(1f-travel)) + lift*(u*u);
            }
        }

        private void Unfurl(float seconds,float flash)
        {
            float t = seconds-Unseal;
            if (t < -0.052f || t > 1.52f) return;
            if (flash > 0f)
            {
                Glow(Heart,0.38f,Heather,0.32f*flash);
                Glow(Heart,0.155f,Mint,0.68f*flash);
                Color pearl = new Color(2.35f,2.91f,2.72f);
                Fleck(Heart,Vector3.right*(0.46f*flash),Vector3.up*0.013f,pearl,0.62f*flash,3);
                Glow(Heart,0.084f,pearl,flash);
            }
            if (t <= 0f) return;

            for (int i=0;i<228;++i)
            {
                var strand = new Spray(i);
                float u = (t-strand.Delay)/strand.Life;
                if (u<=0 || u>=1) continue;
                var tip = strand.Point(u);
                Vector3 tangent = (tip-strand.Point(Mathf.Max(0,u-0.015f))).normalized;
                Vector3 normal = Vector3.Cross(Vector3.back,tangent).normalized;
                float alpha = Ease(0,0.047f,u)*(1f-Ease(0.19f,1f,u));
                float size = strand.Size*(1-0.58f*u);
                Color hue = strand.Hue;
                if (i%7==0 && u<0.59f)
                {
                    // Cut the streak loose from the centre as soon as it
                    // decelerates. Never leave a fixed spoke behind a spark.
                    float start = Mathf.Max(0f,u-0.129f*(1f-u));
                    for (int j=0;j<=7;++j)
                    {
                        float v = j/7f;
                        var p = strand.Point(Mathf.Lerp(start,u,v));
                        var w = normal*(size*1.23f*v);
                        hue.a = 0.79f*alpha*v*(1f-Ease(0.20f,0.59f,u));
                        Pair(p-w,p+w,v,4,hue);
                    }
                }
                if (Hash(i,119)<0.18f) Glow(tip,size*3.2f,hue,0.18f*alpha);
                float length = size*(1.10f+3.8f*(1f-Ease(0.015f,0.31f,u)));
                Fleck(tip,tangent*length,normal*size,hue,alpha,12);
            }

            for (int i=0;i<14;++i)
            {
                float age = t - 0.047f - 0.087f*Hash(i,114);
                float life = 0.80f+0.55f*Hash(i,115);
                float u = age/life;
                if (u<=0 || u>=1) continue;
                var jet = new Spray(i+272);
                var p = jet.Point(u);
                var facing = Attitude(p-jet.Point(u-0.02f),jet.Point(u+0.02f)-p);
                float beat = age*(17f+8f*Hash(i,116))+i*2.37f;
                float size = (0.027f+0.038f*Hash(i,117))*Ease(0,0.137f,u);
                Color tint = Hash(i,120)<0.21f ? Lagoon : Heather;
                tint.a = Ease(0.01f,0.11f,u)*(1f-Ease(0.44f,1,u));
                var up = facing*Vector3.up*size;
                var across = facing*Vector3.right*size;
                var front = facing*Vector3.back*size;
                for (int sign=-1;sign<=1;sign+=2)
                {
                    Wing(p,up,across*sign,front,beat,true,tint,14,0f);
                    Wing(p,up,across*sign,front,beat,false,tint,16,0f);
                }
                Fleck(p,up*0.44f,across*0.075f,Mint,tint.a,12);
            }
        }
    }
}
