using UnityEngine;

namespace RainbowEngine.Unity.Battle
{
    internal sealed partial class WitchFarewell
    {
        // The fire, membrane and loose scales read the same local gusts at
        // different times. A seek or a frame-rate change cannot reroll a spasm.
        private sealed class EmberDraft
        {
            public const float Start = 10.64f;
            private readonly struct Gust
            {
                public readonly float Peak, Strength, Drift, Rise, Decay;
                public readonly float Reflex, Attack, Release;
                public readonly int Side;

                public Gust(int seed, int index, float peak, float strength, int side, float breeze)
                {
                    float Sample(int i) => Hash(seed,80+index*8+i);
                    Peak = peak;
                    Side = side;
                    Strength = strength * (0.74f + 0.26f*Sample(0));
                    Drift = 0.55f*breeze + (Sample(1)*2f-1f)*0.57f + 0.19f*side;
                    Rise = 0.104f + 0.066f*Sample(2);
                    Decay = 0.185f + 0.117f*Sample(3);
                    Attack = 0.052f + 0.039f*Sample(4);
                    Release = 0.088f + 0.067f*Sample(5);
                    // Sometimes the joint locks, sometimes it folds inward.
                    Reflex = (Sample(6)<0.39f ? -1f : 1f)*(0.34f+0.28f*Sample(7))*strength;
                }
            }

            private readonly Gust[] gusts;
            public EmberDraft(int seed)
            {
                // Fronts reach the lower wing first. Late tremors are shorter
                // and may miss the opposite side entirely.
                int side = Hash(seed,69) < 0.5f ? 1 : -1;
                float breeze = (Hash(seed,75) < 0.5f ? -1f : 1f)*(0.51f+0.49f*Hash(seed,76));
                gusts = new[]
                {
                    new Gust(seed,0,BurningPeak-0.11f + 0.105f*Hash(seed,70),0.55f,1,breeze),
                    new Gust(seed,1,Spent+0.02f + 0.10f*Hash(seed,71),0.74f,side,breeze),
                    new Gust(seed,2,Catch+0.045f + 0.13f*Hash(seed,72),0.89f,-side,breeze),
                    new Gust(seed,3,Slip+0.155f + 0.115f*Hash(seed,73),1f,-1,breeze),
                    new Gust(seed,4,Collapse+0.09f + 0.105f*Hash(seed,74),0.53f,side,breeze),
                    // During the escape the wing still pushes against the air.
                    new Gust(seed,5,10.83f + 0.12f*Hash(seed,77),0.39f,1,breeze),
                    new Gust(seed,6,Push-0.13f + 0.14f*Hash(seed,78),0.43f,-side,-breeze)
                };
            }

            // Local crosswind and lift. A longer, cooler wake drags behind
            // the fast flame tips. Both layers disappear before the cut.
            public Vector2 Flow(float t)
            {
                Vector2 flow = Vector2.zero;
                if (t < Start || t > WingsOut) return flow;
                foreach (var g in gusts)
                {
                    float age = t - g.Peak;
                    if (age < -g.Rise || age > g.Decay) continue;
                    float lift = g.Strength*Pulse(-g.Rise,0f,g.Decay,age);
                    flow.y += lift;
                    flow.x += lift*(g.Drift + 0.33f*g.Side*(age/g.Decay));
                }
                return flow;
            }

            public float Jolt(float t,int sign)
            {
                if (t < Start || t > WingsOut) return 0f;
                float kick = 0;
                foreach (var g in gusts)
                {
                    float age = t - g.Peak - (sign == g.Side ? 0.016f : 0.082f);
                    if (age < -g.Attack || age > 1.55f*g.Release) continue;
                    float snap = Pulse(-g.Attack,0,g.Release,age);
                    float echo = Pulse(0.35f*g.Release,g.Release,1.55f*g.Release,age);
                    kick += (sign == g.Side ? 1f : -0.22f)*g.Reflex*(snap-0.28f*echo);
                }
                return kick;
            }

            // The second gust catches her during the first slip. It can
            // hold the body back a couple of frames while the wings struggle.
            public float FallTime(float t)
            {
                float delay = 1.27f*(gusts[1].Peak-(Spent+0.07f));
                return t - delay*Ease(BurningPeak-0.17f,BurningPeak+0.28f,t)*(1f-Ease(Collapse,WingsOut,t));
            }

            // Integrate the crosswind of each pulse. The wing keeps the
            // distance gained when the pressure subsides.
            public float Carry(float t)
            {
                if (t < Start) return 0;
                float x = 0;
                foreach (var g in gusts)
                {
                    float a = t - g.Peak - 0.076f;
                    if (a < -g.Rise) continue;
                    float exposure = a < 0 ? g.Rise*Integral(1f + a/g.Rise)
                        : 0.5f*(g.Rise+g.Decay) - g.Decay*Integral(1f - a/g.Decay);
                    x += g.Strength*g.Drift*exposure;
                }
                return 0.55f*x;
            }

            // Area beneath a unit smoothstep.
            private static float Integral(float u) => u <= 0f ? 0f : u*u*u*(1f - 0.5f*u);

            public Vector3 Displacement(float t)
            {
                if (t < Start || t >= WingsOut) return Vector3.zero;
                // The remaining silk is much lighter than the intact wing.
                // The plume tilts first, then it scoops up the dying moth.
                var air = Flow(t-0.084f);
                var wake = Flow(t-0.188f);
                float lightness = Ease(Start,Collapse,t)*(1f-Ease(WingsOut-0.32f,WingsOut,t));
                return new Vector3(0.091f*air.x+0.046f*wake.x,
                    0.064f*air.y+0.042f*wake.y,-0.035f*air.y+0.04f*wake.x)*lightness;
            }
        }
    }
}
