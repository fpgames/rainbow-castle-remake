using UnityEngine;

namespace RainbowEngine.Unity.Battle
{
    // First encounter only. Local units are fractions of the witch's visible height.
    // Clocked by the presenter so sprite erosion, moths and lights cannot drift apart.
    internal sealed partial class WitchFarewell : WitchGeometry
    {
        private readonly HD2DBattleStage stage;
        private static readonly Color Lagoon = new Color(0.36f, 1.68f, 0.92f);
        private static readonly Color Heather = new Color(1.18f, 0.52f, 2.15f);
        private static readonly Color Soul = new Color(0.09f,1.68f,1.27f);
        private static readonly Color Azure = new Color(0.10f,0.47f,1.58f);
        private static readonly int LastSpell = Shader.PropertyToID("_LastSpell");
        private static readonly int Seam = Shader.PropertyToID("_Seam");
        private readonly WitchFireVolume[] flames = new WitchFireVolume[5];
        private static readonly Color Ink = new Color(0.052f, 0.008f, 0.17f);
        private static readonly Quaternion Tilt = Quaternion.Euler(14f,0,0);

        // Moth origins on the final cel. The clasp is the first to open.
        // Art coordinates are measured from the top left of the 336 x 294 cell.
        private static readonly Vector2[] Anchors =
        {
            new Vector2(92,209), new Vector2(112,217), new Vector2(104,194),
            new Vector2(123,234), new Vector2(133,210), new Vector2(141,178),
            new Vector2(154,257), new Vector2(116,186), new Vector2(167,190),
            new Vector2(92,172), new Vector2(221,227), new Vector2(209,207),
            new Vector2(230,196), new Vector2(172,178), new Vector2(140,232),
            new Vector2(184,182), new Vector2(244,180), new Vector2(189,251),
            new Vector2(123,217), new Vector2(153,200), new Vector2(157,231),
            new Vector2(207,235), new Vector2(229,217), new Vector2(175,267),
            new Vector2(80,168), new Vector2(253,176), new Vector2(179,249),
            new Vector2(147,192), new Vector2(165,219), new Vector2(186,222),
            new Vector2(143,273), new Vector2(163,254), new Vector2(194,268),
            new Vector2(171,213)
        };

        private struct Flight
        {
            public Vector3 Start, Drift;
            public float Birth, Span, Beat, Roll, Width, Phase;
            public bool IsLead;
            public EmberDraft Draft;
        }

        private readonly Flight[] flock = new Flight[Anchors.Length];
        private readonly Flight[] dust = new Flight[210];
        private static readonly int Lead = Anchors.Length - 1;
        // Authored in seconds. The view, camera and moths share one unscaled playhead.
        internal const float Duration = AshOut + 0.15f;
        // The flock still clears the shot on the original beat. Only its leader
        // fights to stay airborne after the spell begins to fail.
        private const float FlockGone = 9f;
        private const float RiseSpan = Scorch + 0.15f - FirstWing;
        private const float Dash = 6.56f;
        internal const float Crest = 9.16f;
        private const float Stall = 9.74f;
        internal const float LastLift = 10.22f;
        private const float Scorch = 10.94f;
        private const float Dip = 11.22f;
        private const float Push = 11.43f;
        private const float Hitch = 11.54f;
        internal const float BurningPeak = 11.84f;
        private const float Spent = BurningPeak + 0.15f;
        private const float Catch = BurningPeak + 0.43f;
        internal const float Slip = BurningPeak + 0.64f;
        private const float Collapse = BurningPeak + 0.96f;
        private const float WingsOut = BurningPeak + 1.54f;
        private const float AshOut = BurningPeak + 1.87f;
        internal const float Kneel = 1.40f;
        private const float Open = 2.24f;
        private const float Gather = 1.98f;
        private const float FirstWing = 3.53f;
        private const float StartTime = 3.65f;
        internal const float LeadLift = 5.66f;
        internal const float EndTime = 7.13f;
        private static readonly Vector2 Clasp = OnCel(Anchors[Lead]);
        private static readonly Vector3 Heart = Tilt * new Vector3(Clasp.x, Clasp.y, -0.115f);
        private static readonly float[] CelStart =
        {
            0f, 0.07f, 0.15f, 0.40f, 0.55f, 0.86f, // hit, recoil, catch her breath
            1.07f, 1.24f, Kneel, 1.57f, 2.04f, Open // fall, settle, lift the cloak
        };

        internal static int ExitCel(float progress)
        {
            float seconds = progress * Duration;
            int i = CelStart.Length-1;
            while (i>0 && seconds<CelStart[i]) --i;
            return i;
        }

        internal static Vector4 ExitUV(int cel)
        {
            float width = 1f/CelStart.Length;
            return new Vector4(width,1f,cel*width,0f);
        }

        private static float Ease(float start, float end, float time) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, time));

        // The brightest point gives way to the first pair of wings.
        internal static float HeartLight(float progress)
        {
            float t = progress * Duration;
            return Ease(Gather, FirstWing, t) * (1f - Ease(FirstWing, FirstWing + 0.91f, t));
        }

        public WitchFarewell(Transform parent, HD2DBattleStage lights, Vector3 origin, float height)
            : this(parent,lights,origin,height,System.Guid.NewGuid().GetHashCode()) { }

        internal WitchFarewell(Transform parent, HD2DBattleStage lights, Vector3 origin, float height, int seed)
            : base(parent, "VFX_BossExit_BlackForest", origin, height)
        {
            stage = lights;
            if (!root) return;
            for (int i = 0; i < flock.Length; ++i) flock[i] = MakeFlight(i, false);
            for (int i = 0; i < dust.Length; ++i) dust[i] = MakeFlight(i, true);
            // One local seed per performance. Never advance the battle RNG.
            flock[Lead].Draft = new EmberDraft(seed);
        }

        private static float Hash(int i, int salt)
        {
            uint h = unchecked((uint)(i * 1597334677 + salt * 3812011));
            h = unchecked((h ^ (h >> 16)) * 2246822519u);
            return ((h ^ (h >> 13)) & 65535) / 65535f;
        }

        private static Vector2 OnCel(Vector2 pixel) =>
            new Vector2(pixel.x - 168f, 294f - pixel.y) / 235.2f;

        // Match the moving edge in NeoPixelSpriteLit. The hand opens first,
        // then the folds on either side. Only the shader adds pixel-scale jitter.
        private static float Front(Vector2 p)
        {
            Vector2 d = p - Clasp;
            float reach = Mathf.Abs(d.x);
            float weave = d.y - reach * (1.35f*reach - 0.21f) + 0.022f*Mathf.Sin(29f*d.x + 13f*d.y);
            float radius = new Vector2(d.x * 2.00f, d.y * (d.y < 0 ? 0.64f : 1.12f)).magnitude;
            float fold = 0.071f * Mathf.Sin(48f*weave) + 0.043f * Mathf.Sin(77f*weave + 10f*d.x);
            return Mathf.Clamp01(radius + Mathf.Min(radius * 4f, 1f) * fold);
        }

        internal static float Erosion(float progress) => Mathf.InverseLerp(StartTime, EndTime, progress * Duration);

        private static Flight MakeFlight(int i, bool mote)
        {
            bool lead = !mote && i == Lead;
            Vector2 pixel = Anchors[i % Anchors.Length];
            if (mote) pixel += new Vector2(Hash(i,7)-0.5f, Hash(i,9)-0.5f) * 33f;
            Vector2 p = OnCel(pixel);
            float release = Mathf.Lerp(StartTime, EndTime, (Front(p) + 0.08f) / 1.18f);
            // Spread the inner births across the unfurl instead of queuing
            // every early wing at one minimum time. Cloth near the tips
            // lifts just before the last few threads disappear.
            float delay = Mathf.Lerp(0.25f, -0.26f, Mathf.InverseLerp(StartTime, EndTime, release));
            float birth = lead ? FirstWing : release + (mote ? -0.02f : delay + 0.20f*Hash(i,28));
            float direction = p.x > 0.02f || (p.x > -0.05f && i%2==0) ? 1f : -1f;
            float depth = Hash(i,4);
            return new Flight
            {
                IsLead = lead,
                Start = lead ? Heart : Tilt * new Vector3(p.x, p.y, -0.050f),
                Birth = birth,
                Span = lead ? Duration - birth : (mote ? 1.02f + 0.97f * Hash(i,12) :
                    Mathf.Min(FlockGone - birth, 2.50f + 1.08f * Hash(i,1))),
                Drift = new Vector3(direction * (0.23f + 0.72f * Hash(i,3)), 0.44f + Hash(i,6) * 0.57f, 0.14f - depth * 0.64f),
                Phase = 6.283f * Hash(i,5),
                Beat = lead ? 14f : 15f + 10f * Hash(i,10),
                Roll = direction * (0.16f + 0.53f * Hash(i,16)),
                Width = lead ? 0.139f : 0.036f + depth * depth * 0.063f
            };
        }

        private static Vector3 Cubic(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float v = 1 - t;
            return a*(v*v*v) + b*(3*v*v*t) + c*(3*v*t*t) + d*(t*t*t);
        }

        // World-height offsets and velocities, in seconds from the hit.
        // Match both tangents across each beat so the wings never teleport.
        private static Vector3 Arc(float t, float start, float end,
            Vector3 a, Vector3 velocityA, Vector3 b, Vector3 velocityB)
        {
            float handle = (end - start) / 3f;
            return Cubic(a, a + velocityA*handle, b - velocityB*handle, b, Mathf.InverseLerp(start,end,t));
        }

        // Bank first, then coast across the old line of flight. Keep lateral
        // drift going through the reversals in height, even on the failed catch.
        private static float Sideslip(float t) =>
            -0.041f*Pulse(9.00f,9.42f,9.97f,t) + 0.043f*Pulse(9.97f,10.38f,10.81f,t)
            + 0.042f*Pulse(BurningPeak-0.13f,Spent+0.034f,Slip-0.01f,t)
            - 0.019f*Pulse(Slip-0.03f,Collapse+0.05f,WingsOut-0.04f,t);

        // Crossing the gap is shared with the camera. Only the smaller
        // banks and the involuntary movements play across the screen.
        internal static float Crossing(float t) => Ease(LeadLift+0.31f,Crest-0.72f,t);

        private static Vector3 EscapePath(float t)
        {
            var position = ClimbAndFall(t);
            float drift = Sideslip(t);
            position.x += 0.36f*Crossing(t) + drift;
            position.z += 0.88f*Sideslip(t-0.137f) - 0.38f*drift;
            return position;
        }

        private static Vector3 ClimbAndFall(float t)
        {
            // Break left under the flock, then take the open gap above the
            // clasp. Carry vertical speed through both banks of the climb.
            var clear = new Vector3(-0.163f,0.215f,-0.108f);
            var dart = new Vector3(0.108f,0.18f,-0.18f);
            if (t <= Dash)
                return Arc(t,LeadLift,Dash,Vector3.zero,new Vector3(-0.028f,0.23f,-0.06f),clear,dart);

            const float Turn = 7.48f, GlideOut = 8.41f;
            var right = new Vector3(0.122f,0.642f,-0.245f);
            var floatUp = new Vector3(0.055f,0.29f,-0.09f);
            if (t < Turn)
                return Arc(t,Dash,Turn,clear,dart,right,floatUp);

            var left = new Vector3(-0.105f,1.018f,-0.298f);
            var gather = new Vector3(-0.061f,0.27f,-0.14f);
            if (t < GlideOut)
                return Arc(t,Turn,GlideOut,right,floatUp,left,gather);

            var top = new Vector3(0.019f,1.400f,-0.384f);
            var coast = new Vector3(0.216f,0,-0.054f);
            if (t < Crest)
                return Arc(t,GlideOut,Crest,left,gather,top,coast);

            // The first missed beat takes her below the canopy.
            var low = new Vector3(-0.084f,0.962f,-0.429f);
            var slip = new Vector3(0.031f,0,-0.046f);
            if (t < Stall)
                return Arc(t,Crest,Stall,top,coast,low,slip);
            // Each catch follows the downstroke by a few frames. Preserve forward
            // momentum while the wings fight for height, then slide off the low wing.
            var recoveryPeak = new Vector3(-0.049f,1.190f,-0.451f);
            var forward = new Vector3(0.112f,0,0);
            if (t < LastLift)
            {
                var recovery = Arc(t,Stall,LastLift,low,slip,recoveryPeak,forward);
                recovery.y = low.y + 0.127f*Ease(Stall,9.91f,t) - 0.026f*Ease(9.91f,10.03f,t)
                    + 0.127f*Ease(10.03f,LastLift,t);
                return recovery;
            }

            // The first rim ignites as the moth reaches the branches.
            var singed = new Vector3(0.052f,1.385f,-0.483f);
            var check = new Vector3(0.083f,0,-0.018f);
            if (t < Scorch)
            {
                var climb = Arc(t,LastLift,Scorch,recoveryPeak,forward,singed,check);
                climb.y = recoveryPeak.y - 0.036f*Ease(LastLift,10.40f,t) + 0.174f*Ease(10.40f,10.66f,t)
                    - 0.014f*Ease(10.66f,10.76f,t) + 0.071f*Ease(10.76f,Scorch,t);
                return climb;
            }

            // One hot wing buckles. Slip sideways, then gain real height
            // on the downstrokes. The head and shoulder lead each recovery.
            var skid = new Vector3(-0.037f,1.195f,-0.509f);
            var turn = new Vector3(0.063f,0,-0.142f);
            if (t < Dip)
                return Arc(t,Scorch,Dip,singed,check,skid,turn);

            var high = new Vector3(0.086f,1.453f,-0.538f);
            var coastRight = new Vector3(0.043f,0,0);
            if (t < BurningPeak)
            {
                var lunge = Arc(t,Dip,BurningPeak,skid,turn,high,coastRight);
                // The good wing carries the first push. The burned one
                // stalls halfway up before a shorter, crooked second push.
                lunge.y = skid.y + 0.156f*Ease(Dip,Push,t) - 0.042f*Ease(Push,Hitch,t)
                    + (high.y-skid.y-0.114f)*Ease(Hitch,BurningPeak,t);
                return lunge;
            }

            // Only the thorax catches. Smoke, fire and detached scales continue
            // in real time. The weak wing pulls her sideways at each contraction.
            var lowWing = new Vector3(0.041f,high.y-0.366f,-0.435f);
            var slipLeft = new Vector3(-0.117f,0,0.042f);
            if (t < Collapse)
            {
                var fall = Arc(t,BurningPeak,Collapse,high,coastRight,lowWing,slipLeft);
                float recoil = Contraction(t);
                fall.x += 0.011f*Contraction(t-0.045f) - 0.052f*Pulse(Spent,Catch,Slip,t);
                fall.y = high.y - 0.021f*recoil - 0.012f*Ease(BurningPeak,Spent+0.04f,t)
                    - 0.177f*Ease(Spent+0.031f,Catch+0.011f,t) + 0.032f*Ease(Catch,Catch+0.12f,t)
                    - 0.016f*Ease(Catch+0.12f,Slip,t) - 0.179f*Ease(Slip,Collapse-0.08f,t)
                    - 0.014f*Ease(Collapse-0.08f,Collapse,t);
                return fall;
            }

            return Arc(t,Collapse,WingsOut,lowWing,slipLeft,new Vector3(0.014f,0.621f,-0.412f),
                new Vector3(-0.054f,-0.88f,0.057f));
        }

        // Two quick spasms at the top, one weaker reflex on the
        // last catch. At 30 fps the contractions take two frames to peak.
        private static float Contraction(float t) =>
            Ease(BurningPeak,BurningPeak+0.06f,t)*(1f-Ease(BurningPeak+0.09f,Spent+0.01f,t))
            + 0.79f*Pulse(Spent+0.01f,Spent+0.07f,Spent+0.15f,t)
            + 0.64f*Pulse(Catch+0.115f,Slip-0.03f,Slip+0.07f,t);

        private static Vector3 Course(Flight f, float v, bool lead)
        {
            v = Mathf.Clamp01(v);
            if (lead)
            {
                // Hold a living wing silhouette over the dissolving torso. At lift
                // the tangent points up, carrying the eye into the clearing.
                float lift = (LeadLift - FirstWing) / f.Span;
                float rise = Mathf.Min(1f, v / lift);
                var hover = new Vector3(0.012f * Mathf.Sin(Mathf.PI*rise), 0.058f * rise * rise, -0.04f*rise);
                float t = f.Birth + v*f.Span;
                return f.Start + hover + EscapePath(f.Draft.FallTime(t)) + Vector3.right*f.Draft.Carry(t);
            }
            // Split the flock into rising arcs. No moth reverses direction at the
            // release point, even if its arc initially bends away from the group.
            var arc = new Vector3(f.Roll,0.23f*Mathf.Sin(f.Phase),0.17f*Mathf.Cos(f.Phase));
            // Unfold at the seam before taking off, then open into wider arcs.
            v *= 0.49f + 0.51f * Ease(0f, 0.44f, v);
            Vector3 drift = f.Drift * v;
            return f.Start + drift + arc*(0.23f*Mathf.Sin(v*Mathf.PI))
                + Vector3.right*(0.048f*Mathf.Sin(v*6.28f+f.Phase)*Mathf.Sin(v*Mathf.PI));
        }

        private static float StrokePhase(Flight f, float age)
        {
            // Separate clusters of quick flaps with a longer open-wing glide.
            float time = age * f.Span;
            if (f.IsLead)
            {
                // One slow unfurl from edge-on before sustained wingbeats.
                float flying = Mathf.Max(0, time - 0.79f);
                float t = f.Birth + time;
                float phase = Mathf.Min(flying, Dash-FirstWing-0.79f) * f.Beat;
                float basePhase = 1.40f + 2.11f * Ease(0, 0.79f, time) + phase + 0.83f*Mathf.Sin(0.36f*phase);
                // Only the first part of this cycle is visible. The launch
                // blends to the articulated shoulder and its delayed wing tips.
                float flight = Mathf.InverseLerp(Dash,Dash+1.20f,Mathf.Min(t,Dash+0.21f));
                return basePhase + Mathf.PI*8f*flight + 0.36f*Mathf.Sin(8f*Mathf.PI*flight);
            }
            float cycle = time * f.Beat;
            return f.Phase + cycle + 0.95f*Mathf.Sin(cycle*0.36f+f.Phase);
        }

        private static Vector3 Position(Flight f, float age, bool lead)
        {
            float v = Mathf.Clamp01(age);
            float heave = f.Width*0.069f*Mathf.Sin(StrokePhase(f,v)-1.14f)*Mathf.Clamp01(12*v);
            if (lead)
            {
                float t = f.Birth + v*f.Span;
                float rise = 0.020f*(LaunchBeat(t-0.154f) - 0.58f*LaunchBeat(t));
                heave = Mathf.Lerp(heave,rise,Ease(FlexStart,Dash+0.20f,t));
            }
            Vector3 position = Course(f,v,lead) + Vector3.up*heave;
            return lead ? position + f.Draft.Displacement(f.Birth+v*f.Span) : position;
        }

        // The local +Y axis runs from the abdomen to the antennae.
        // Build a frame from the filtered velocity and bank about that same axis.
        // Looking slightly ahead keeps the belly from leading the head in turns.
        internal static Quaternion Attitude(Vector3 incoming, Vector3 outgoing)
        {
            var before = incoming.normalized;
            var after = outgoing.normalized;
            Vector3 nose = before*0.38f+after*0.62f;
            nose.z *= 0.71f;
            if (nose.sqrMagnitude < 0.00001f) return Quaternion.identity;
            nose.Normalize();
            Vector3 across = Vector3.Cross(Vector3.back,nose).normalized;
            float turn = Vector3.Cross(before,after).z;
            float bank = Mathf.Clamp(-turn*86f,-37f,37f);
            return Quaternion.AngleAxis(bank,nose)*Quaternion.LookRotation(Vector3.Cross(across,nose),nose);
        }

        private static Quaternion Attitude(Flight f, float age, bool lead)
        {
            var p = Course(f,age,lead);
            float t = f.Birth + age*f.Span;
            // Heading looks ahead a fixed number of seconds, independent of exit length.
            float step = lead ? Mathf.Lerp(0.434f,0.170f,Ease(Dash,Crest,t))/f.Span : 0.055f;
            Quaternion flying = Attitude(p-Course(f,age-step,lead),Course(f,age+step,lead)-p);
            if (!lead) return flying;

            // She banks into the turn before a downstroke takes her clear of the flock.
            if (t > Dash && t < Crest)
            {
                float lift = LaunchBeat(t+0.03f);
                float bankIntoTurn = 16f*Pulse(Dash,6.87f,7.16f,t)
                    - 18f*Pulse(7.16f,7.51f,8.04f,t) + 15f*Pulse(8.04f,8.43f,8.88f,t);
                flying *= Quaternion.Euler(19f*lift,bankIntoTurn,6f*lift);
            }

            // A fall is not a dive: the thorax still pulls toward the canopy.
            // Lose heading slowly with the last stroke, no end-over-end flip.
            float drift = Ease(Crest-0.27f,Crest+0.11f,t);
            Quaternion falling = Quaternion.Euler(14f,11f*Mathf.Sin(5f*t),-67f + 7f*Mathf.Sin(6f*t));
            // The damaged side dips before the shoulder regains purchase.
            // Steer towards the gap with the head while the abdomen trails.
            float buckle = Pulse(10.84f,11.04f,11.28f,t);
            float effort = 0.85f*Pulse(8.93f,9.18f,9.518f,t)
                + 0.80f*Pulse(9.54f,9.73f,9.88f,t) + Pulse(9.88f,10.02f,10.24f,t)
                + Pulse(10.25f,10.435f,10.63f,t) + 0.88f*Pulse(10.62f,10.77f,Scorch,t)
                + Pulse(11.045f,11.21f,11.39f,t) + 0.84f*Pulse(11.39f,11.54f,11.76f,t)
                + 0.62f*Pulse(Spent+0.08f,Catch,Slip-0.06f,t);
            float reach = Ease(10.27f,10.57f,t)*(1f-Ease(BurningPeak,Catch-0.06f,t));
            float turn = Sideslip(t+0.16f) - Sideslip(t-0.075f);
            float recoil = Contraction(t-0.035f);
            float rebound = Contraction(t-0.114f);
            float giveWay = Ease(Catch-0.08f,WingsOut-0.32f,t);
            float yaw = -42f + 15f*effort + 24f*reach - 12f*recoil + 4f*rebound - 68f*giveWay
                - 265f*turn - 13f*Pulse(9.20f,9.44f,9.68f,t)
                + 39f*buckle - 18f*Pulse(11.075f,11.34f,11.72f,t);
            float roll = 15f - 32f*Ease(9.89f,10.37f,t) + 40f*Ease(10.64f,11.05f,t)
                - 43f*Pulse(11.08f,11.35f,11.73f,t) + 12f*buckle
                - 25f*Pulse(Spent+0.03f,Catch,Slip+0.11f,t) - 46f*giveWay + 17f*Contraction(t) - 6f*rebound
                + 185f*turn - 30f*Pulse(8.93f,9.33f,9.68f,t);
            float pitch = 4f + 27f*effort - 37f*giveWay + 4f*Mathf.Sin(9f*(t-LastLift))
                - 11f*Contraction(t-0.062f) + 5f*rebound - 11f*buckle;
            if (t >= EmberDraft.Start)
            {
                var current = f.Draft.Flow(t-0.045f);
                float torque = f.Draft.Jolt(t-0.028f,1) - f.Draft.Jolt(t-0.028f,-1);
                roll += 23f*current.x + 11f*torque;
                pitch += 16f*current.y - 8f*torque;
                yaw -= 17f*current.x + 6f*torque;
            }
            var bank = Tilt * Quaternion.AngleAxis(yaw,Vector3.forward) * Quaternion.Euler(pitch,roll,0f);
            falling = Quaternion.Slerp(falling,bank,Ease(Crest-0.16f,Crest+0.19f,t));
            flying = Quaternion.Slerp(flying,falling,drift);
            return Quaternion.Slerp(Tilt, flying, Ease(FirstWing+1.476f,FirstWing+2.46f,t));
        }

        private static float Glide(float t) =>
            0.30f*Ease(Dash,Dash+0.15f,t) + 0.70f*Ease(Crest-0.14f,Crest+0.06f,t);

        private static float LeadOpacity(float t) =>
            Ease(FirstWing,FirstWing+0.707f,t) * (1f-Ease(BurningPeak-0.50f,WingsOut,t));

        private static float WingScale(Flight f, float age, bool lead)
        {
            if (!lead) return f.Width * Mathf.Sqrt(Fade(age));
            // Unfurl at the clasp on the same beat regardless of how long she flies.
            const float unfurl = 6.15f;
            float rise = Mathf.Min(age*f.Span / unfurl, 0.62f);
            return f.Width * Ease(0,0.125f,rise) * (1f+0.18f*Mathf.Sin(rise*Mathf.PI));
        }

        private static float Fade(float age) => Mathf.SmoothStep(0,1,age*9f) * Mathf.SmoothStep(1,0,(age-0.58f)/0.42f);

        private const float FlexStart = Dash + 0.02f;

        private static float Pulse(float start, float peak, float end, float t) =>
            Ease(start,peak,t) * (1f-Ease(peak,end,t));

        // Two quick beats under the flock, an open-wing bank, then a second
        // push through the gap. The thorax follows the shoulders a beat later.
        private static float LaunchBeat(float t)
        {
            if (t < 7.25f)
                return Pulse(6.62f,6.797f,6.955f,t) + 0.91f*Pulse(6.955f,7.099f,7.25f,t);
            return 0.78f*Pulse(7.25f,7.426f,7.628f,t) + Pulse(7.70f,7.862f,8.031f,t)
                + 0.83f*Pulse(8.031f,8.171f,8.324f,t) + 0.94f*Pulse(8.324f,8.483f,8.65f,t);
        }

        // Radians from the open wing plane. A quick double beat, a longer
        // gathering of both wings and a fourth, lopsided attempt. The last
        // tremor travels farther on the side the fire reaches second.
        private static float Hinge(float t, bool weak)
        {
            // One wing misses the stroke at the crest. The other reaches
            // forward, catches the air late and peels away from the body.
            if (t < 8.65f)
                return -0.23f + (weak ? 1.49f : 1.57f)*LaunchBeat(t);
            if (t < 9.518f)
            {
                float reach = Pulse(8.65f,8.802f,8.97f,t);
                float slip = weak ? 0.91f*Pulse(8.97f,9.135f,9.455f,t)
                    : 1.38f*Pulse(8.97f,9.22f,9.518f,t);
                return -0.23f + 1.34f*reach + slip;
            }
            float scramble = Pulse(9.518f,9.69f,9.836f,t) + Pulse(9.836f,9.99f,10.16f,t);
            float gather = Ease(10.22f,10.375f,t)*(1f-Ease(10.415f,10.58f,t));
            float falter = Pulse(10.58f,10.735f,10.91f,t);
            // The singed side snatches shut. The strong wing is already
            // gathering air when it finally reopens a fraction of a beat late.
            float flinch = weak ? 0.89f*Pulse(10.87f,10.994f,11.105f,t) : 0f;
            float rescue = Pulse(weak ? 11.098f : 10.99f,11.17f,11.36f,t);
            float reachAgain = Pulse(11.36f,11.504f,11.75f,t);
            float jerk = weak ? 1.10f*Contraction(t+0.037f) : 0.54f*Contraction(t-0.042f);
            float twitch = Pulse(Catch-0.21f,Catch-0.03f,Catch+0.13f,t);
            return -0.23f + (weak ? 1.58f : 1.66f)*scramble + (weak ? 1.51f : 1.61f)*gather
                + (weak ? 1.29f : 1.52f)*falter + flinch + (weak ? 1.21f : 1.63f)*rescue
                + (weak ? 1.04f : 1.52f)*reachAgain + jerk + (weak ? 0.53f : 1.53f)*twitch
                + (weak ? 0.89f*Ease(BurningPeak-0.03f,Slip-0.02f,t) + 0.48f*Ease(Slip+0.01f,WingsOut-0.28f,t)
                        : 1.42f*Ease(Slip,WingsOut-0.29f,t));
        }

        // Sample the same moving surface for the membrane, fire and departing scales.
        // The spar bends under drag. Integrating its arc preserves rib length
        // through foreshortening and lets the thin trailing edge lag the spar.
        private readonly struct WingPose
        {
            private readonly Vector3 pivot, up, outward, front;
            private readonly bool hind;
            private readonly float phase, glide, blend, shoulder, bend, twist, sweep, curl, burn;

            public WingPose(Vector3 pivot, Vector3 up, Vector3 side, Vector3 front,
                float t, float phase, int sign, bool hind, EmberDraft draft)
            {
                this.pivot = pivot;
                this.up = up;
                outward = side * sign;
                this.front = front;
                this.hind = hind;
                this.phase = phase;
                glide = Glide(t);
                blend = Ease(FlexStart,Dash+0.21f,t);
                bool weak = sign > 0;
                burn = BurnReach(t,sign);
                float beat = t - (hind ? 0.029f : 0f) - (weak ? 0.016f + 0.042f*Ease(10.56f,Spent,t) : 0f);
                float s = beat-LastLift;
                float loose = weak ? Ease(Scorch,BurningPeak+0.48f,beat) : Ease(BurningPeak+0.17f,Collapse-0.10f,beat);
                // The muscles resist the hot air until the last catch fails.
                float slack = 0.24f + 0.76f*Ease(Catch,Slip,beat);
                Vector2 current = draft.Flow(beat);
                float eddy = slack*(current.x + 0.61f*sign*current.y);
                float drive = Hinge(beat,weak) + slack*draft.Jolt(beat,sign);
                // A bend travels from joint to tip as the wing changes direction.
                // The outer edge overshoots once, then unloads into the next beat.
                float lag = (hind ? 0.051f : 0.042f) + (weak ? 0.020f : 0.010f)*burn;
                float previous = Hinge(beat-lag,weak) + slack*draft.Jolt(beat-lag,sign);
                float delay = previous - drive;
                float rebound = previous - (Hinge(beat-2.1f*lag,weak) + slack*draft.Jolt(beat-2.1f*lag,sign));
                shoulder = drive + (hind ? -0.09f : 0f) + 0.27f*eddy*loose;
                bend = 0.96f*delay + (0.066f+0.20f*burn)*rebound + loose*(0.37f*eddy - 0.16f*sign);
                twist = 0.52f*delay - 0.21f*rebound + 0.11f*Mathf.Sin(13.3f*s+sign) + loose*0.41f*eddy;
                sweep = loose*((weak ? 0.29f : 0.19f)-0.21f*current.y) + 0.076f*drive + 0.037f*delay;
                curl = 0.078f*delay + loose*(0.12f+0.076f*eddy);
            }

            public void Rib(float u, out Vector3 leading, out Vector3 trailing, out Vector3 bow, out float shine)
            {
                WingProfile(hind,u,out float top,out float bottom);
                // The lower lobe fans open on the last catch. Round the front
                // corner as the scalloped edge bends under the air pressure.
                float arch = Mathf.Sin(Mathf.PI*u);
                if (hind) bottom -= 0.121f*blend*arch;
                else
                {
                    top += blend*(0.092f*arch-0.026f*u*u);
                    float width = (0.23f + 0.61f*Mathf.Sin(2.50f*u))*Mathf.Sqrt(1-u*u*u*u);
                    bottom = Mathf.Lerp(bottom,top-width+0.032f*Mathf.Sin(26f*u)*arch,blend);
                }
                float extent = u*(hind ? 0.68f : 1f);
                float oldAngle = WingAngle(phase,hind,u,glide);
                float heatCurl = Ease(0.07f,0.43f,burn)*(1-Ease(0.62f,1f,burn));
                float curve = blend*(bend+heatCurl*0.19f)*u*0.5f;
                float angle = Mathf.Lerp(oldAngle,shoulder,blend) + curve;
                float drag = sweep*blend;
                Vector3 radial = outward*Mathf.Cos(angle) + front*Mathf.Sin(angle);
                Vector3 normal = front*Mathf.Cos(angle) - outward*Mathf.Sin(angle);
                Vector3 spar = radial*Mathf.Cos(drag) - up*Mathf.Sin(drag);
                Vector3 chord = up*Mathf.Cos(drag) + radial*Mathf.Sin(drag);
                float arc = Mathf.Abs(curve)<0.001f ? 1f : Mathf.Sin(curve)/curve;
                Vector3 basePoint = pivot + spar*(extent*arc);
                if (hind) basePoint -= front*0.045f;
                float pitch = twist*u*blend;
                Vector3 cloth = chord*Mathf.Cos(pitch) - normal*Mathf.Sin(pitch);
                // Pivot about the joint, so sweep does not stretch the leading
                // edge or open a gap between the two halves of the thorax.
                float joint = hind ? -0.08f : 0.105f;
                leading = basePoint + up*joint + chord*(top-joint);
                trailing = leading - cloth*(top-bottom)
                    + arch*(front*(0.105f*Mathf.Cos(phase)*(1f-blend)) + normal*(curl*blend));
                bow = normal*((top-bottom)*blend*(0.097f*arch+0.13f*pitch+0.045f*heatCurl));
                float oldShine = Mathf.Lerp(Mathf.Clamp01(0.46f + 0.49f*Mathf.Sin(phase+0.92f)),0.68f,glide*0.85f);
                float light = Vector3.Dot(normal.normalized,new Vector3(-0.39f,0.61f,-0.69f));
                shine = Mathf.Lerp(oldShine,0.14f + 0.82f*Mathf.Max(0,light),blend);
            }
        }

        private static Vector3 Skin(Vector3 a,Vector3 b,Vector3 bow,float v) =>
            Vector3.Lerp(a,b,v) + bow*(4f*v*(1-v));

        private void DrawWing(WingPose wing, int sign, bool hind, Color edge)
        {
            int segments = hind ? 28 : 32;
            for (int k=0; k<=segments; ++k)
            {
                const int cuts = 6;
                float u = k/(float)segments;
                wing.Rib(u,out var a,out var b,out var bow,out float light);
                // Signed sheen identifies the side for the two burn fronts.
                for (int j=0; j<=cuts; ++j)
                {
                    float v = j/(float)cuts;
                    float value = light*(1f - 0.30f*v*v);
                    WingPoint(Skin(a,b,bow,v),u,v,hind ? 20 : 19,edge,-sign*value,cuts+1);
                }
            }
        }

        private void Moth(Flight f, float u, int index)
        {
            bool lead = index == Lead;
            float age = (u - f.Birth) / f.Span;
            if (age <= 0 || age >= 1) return;
            float fade = lead ? LeadOpacity(u) : Fade(age);
            float glide = lead ? Glide(u) : 0f;
            float dissolve = 0.59f + 0.10f * Hash(index,49);
            float erosion = !lead && age > dissolve ? Mathf.InverseLerp(dissolve,0.97f,age) : -1f;
            float phase = StrokePhase(f,age);
            Quaternion bank = Attitude(f,age,lead);
            float scale = WingScale(f,age,lead);
            Vector3 up = bank * Vector3.up * scale, side = bank * Vector3.right * scale, front = bank * Vector3.back * scale;
            Vector3 pivot = Position(f, age, lead);
            Color edge = lead || index % 4 == 0 ? Lagoon : Heather;
            if (lead) edge = Color.Lerp(Lagoon, Soul, Ease(Crest,LastLift,u));
            edge.a = lead && u>Dash ? fade : Mathf.Min(1, fade * 1.35f) * (1f - Ease(0.55f,1f,erosion));
            float shimmer = glide * fade * (1f - fade);
            Glow(pivot,scale*(0.78f+0.59f*glide),edge,fade*(lead ? 0.06f : 0.03f)+0.048f*shimmer);
            bool articulated = lead && u >= FlexStart;
            float slack = lead ? Ease(Crest,LastLift+0.38f,u) : 0;
            float silk = articulated ? 1f-Ease(Spent-0.14f,WingsOut-0.36f,u) : 1f;
            // The flexible abdomen and antennae trail opposite ends of the
            // same turn. Sample past attitudes so playback speed and seeks agree.
            float sway = 0, feelers = 0;
            if (articulated)
            {
                float flex = Ease(FlexStart,Dash+0.38f,u);
                Vector3 past = Attitude(f,age-0.092f/f.Span,true)*Vector3.up;
                float lag = Vector3.Dot(past,bank*Vector3.right);
                sway = flex*Mathf.Clamp(-2.2f*lag + 0.36f*slack*Mathf.Sin(11f*(u-LastLift)), -1.1f,1.1f);
                feelers = flex*Mathf.Clamp(1.64f*lag + 0.24f*Mathf.Sin(17f*u), -1f,1f);
            }
            int far = articulated && side.z > 0 ? 1 : -1;
            for (int layer = 0; layer < 2; ++layer)
            {
                int sign = layer == 0 ? far : -far;
                if (articulated)
                {
                    DrawWing(new WingPose(pivot,up,side,front,u,phase,sign,true,f.Draft),sign,true,edge);
                    DrawWing(new WingPose(pivot,up,side,front,u,phase,sign,false,f.Draft),sign,false,edge);
                }
                else
                {
                    Wing(pivot,up,side*sign,front,phase,true,edge,lead ? 21 : 11,erosion,glide);
                    Wing(pivot,up,side*sign,front,phase,false,edge,lead ? 24 : 12,erosion,glide);
                }
                if (lead || f.Width > 0.071f)
                {
                    for (int j = 0; j <= 5; ++j)
                    {
                        float q = j/5f;
                        Vector3 stem = pivot + up*(0.15f+0.22f*q) + side * (sign*q*q*0.157f);
                        stem += q*q*(front*(slack*0.084f)+side*(feelers*0.103f)-up*(0.063f*slack));
                        Color thread = edge;
                        thread.a *= silk;
                        Pair(stem, stem + side*0.019f, q, 2f, thread);
                    }
                }
            }
            Color velvet = Color.Lerp(Ink, Lagoon, 0.64f * glide * (1f-fade));
            fade *= silk;
            velvet.a = edge.a*silk;
            var tail = pivot-up*(0.46f-0.044f*sway*sway) + side*(0.19f*sway) - front*(slack*0.16f);
            Pair(tail, tail+side*0.01f, 0, 2, velvet);
            if (articulated)
            {
                var belly = pivot - up*0.25f + side*(0.049f*sway) - front*(slack*0.055f);
                Pair(belly-side*0.039f,belly+side*0.039f,0.31f,2,velvet);
            }
            Pair(pivot-up*0.045f-side*0.062f, pivot-up*0.045f+side*0.062f, 0.54f, 2, velvet);
            Pair(pivot+up*0.17f-side*0.025f, pivot+up*0.17f+side*0.025f, 1, 2, velvet);
            Fleck(pivot+up*0.123f,side*0.083f,up*0.103f,velvet,fade,12);
            Fleck(pivot+up*0.084f,side*0.043f,up*0.066f,edge,fade,12);
        }

        // A brief flare falters at the first stall. The second flare spreads
        // through the wings and leaves nothing for another stroke.
        private static float SpellHeat(float t)
        {
            float spark = Ease(Crest-0.32f,Crest,t) * (1f-Ease(Crest,Stall-0.04f,t));
            float burn = Ease(Stall-0.16f,LastLift+0.08f,t) * (1f-Ease(Spent-0.17f,WingsOut,t));
            return 0.48f*spark + burn;
        }

        // Fire travels around the scallops while the two rescue strokes
        // still have a load-bearing spar. The next tear runs to the root.
        private static float BurnReach(float t, int sign) => sign > 0
            ? 0.31f*Ease(Stall+0.18f,10.82f,t) + 0.22f*Ease(10.52f,Hitch,t)
                + 0.47f*Ease(11.48f,WingsOut-0.58f,t)
            : 0.17f*Ease(Stall+0.44f,11.07f,t) + 0.14f*Ease(10.83f,BurningPeak,t)
                + 0.69f*Ease(BurningPeak+0.04f,WingsOut-0.34f,t);

        private static Vector3 Wick(Flight f, float t, float along, int sign, float chord=0.53f, bool hind=false)
        {
            float age = (t-f.Birth) / f.Span;
            var pivot = Position(f,age,true);
            float width = WingScale(f,age,true);
            var frame = Attitude(f,age,true);
            var surface = new WingPose(pivot,frame*Vector3.up*width,frame*Vector3.right*width,
                frame*Vector3.back*width,t,StrokePhase(f,age),sign,hind,f.Draft);
            surface.Rib(along,out var a,out var b,out var bow,out _);
            return Skin(a,b,bow,chord);
        }

        // Across the chord, the trailing silk goes first. The front slows
        // over the spar, so the sound wing can still make one last stroke.
        private const float ChordSkew = 0.43f;
        private const float HindLead = 0.137f;
        private static float BurnEdge(float reach) =>
            1.15f - 1.27f*reach - 0.18f*Ease(0.84f,1f,reach) + 0.24f*(1f-Ease(0f,0.18f,reach));

        private static float SeamSpan(float reach, float chord, bool hind) =>
            Mathf.Clamp01(BurnEdge(reach)+ChordSkew*(0.5f-chord)-(hind ? HindLead : 0f));

        private static Vector3 Source(Flight f, float time, int side, bool hind, float chord)
        {
            if (side==0) return Position(f,(time-f.Birth)/f.Span,true);
            return Wick(f,time,SeamSpan(BurnReach(time,side),chord,hind),side,chord,hind);
        }

        // A tongue follows the air released by the wing, not its present
        // orientation. Resample the past surface so pause and seek produce
        // exactly the same curve as continuous playback.
        private readonly Vector4[] wake = new Vector4[9];
        private void FeedFlame(Flight f, float t, int side, bool hind, int strand, float fuel, float phase)
        {
            float chord = strand==0 ? 0.22f : strand==1 ? 0.81f : 0.51f;
            chord += 0.112f*Mathf.Sin(phase*6.53f);
            float intensity = 0.5f+0.5f*Mathf.Sin(phase*9.9f + 0.61f*Mathf.Sin(phase*6.81f));
            float life = (0.075f+0.077f*intensity)*(strand==2 ? 0.84f : 1f);
            float burn = Mathf.Sqrt(fuel);
            float width = (strand==2 ? 0.017f : 0.020f)*(hind ? 0.80f : 1f)*burn;
            float air = (side==0 ? 0.85f : 1f)*(hind ? 0.83f : 1f)*(0.54f+0.57f*intensity);
            Vector3 origin = Source(f,t,side,hind,chord);
            for (int j=0; j<3; ++j)
            {
                float age = j==0 ? 0 : j==1 ? 0.43f : 1;
                float emitted = t-life*age;
                Vector3 lag = j==0 ? Vector3.zero : Source(f,emitted,side,hind,chord)-origin;
                lag = Vector3.ClampMagnitude(lag,0.137f*age);
                Vector2 gust = f.Draft.Flow(emitted);
                float twist = Mathf.Sin(phase*11.3f-4.72f*age) + 0.45f*Mathf.Sin(phase*17.6f-3.8f*age);
                float lift = 0.091f+0.026f*Mathf.Sin(phase*13.4f-3.4f*age)+0.048f*gust.y;
                var drift = new Vector3(0.039f*twist+0.081f*gust.x+0.018f*side,lift,
                    -0.026f+0.019f*Mathf.Cos(phase*8.1f-3.5f*age));
                Vector3 pos = origin + burn*(0.58f*lag + drift*(age*air));
                float radius = width*(j==0 ? 0.58f+0.10f*intensity :
                    j==1 ? 0.32f+0.33f*intensity+0.095f*twist : 0.012f);
                wake[3*strand+j] = new Vector4(pos.x,pos.y,pos.z,radius);
            }
        }

        // The heart flickers, then the thin wing rims become the only fuel.
        // Let the last torn lobe glow for a moment after the pulse has faded.
        private static float Fuel(float t, int side, bool hind)
        {
            float heat = SpellHeat(t);
            if (side==0)
            {
                // Allow only the faint glow to survive the missed stroke.
                float spark = 0.48f*Pulse(Crest-0.32f,Crest,Stall-0.10f,t);
                return spark + Ease(Stall,LastLift,t)*(1f-Ease(10.24f,10.61f,t));
            }
            float reach = BurnReach(t,side);
            float live = hind ? Ease(0.025f,0.20f,reach)*(1f-Ease(0.54f,0.86f,reach))
                              : Ease(0.068f,0.28f,reach)*(1f-Ease(0.74f,0.998f,reach));
            return live*Mathf.Lerp(heat,Mathf.Sqrt(heat),0.60f);
        }

        private void BurnWings(Flight f, float t)
        {
            for (int i=0; i<flames.Length; ++i)
            {
                int side = i==0 ? 0 : i%2==0 ? 1 : -1;
                bool hind = i>2;
                float heat = Fuel(t,side,hind);
                if (flames[i]==null)
                {
                    if (heat < 0.002f) continue;
                    flames[i] = new WitchFireVolume(root.transform.parent, stage ? stage.BattleCamera : null, onWing:true);
                }
                float phase = t + i*1.71f;
                if (heat > 0.002f)
                {
                    FeedFlame(f,t,side,hind,0,heat,phase);
                    FeedFlame(f,t,side,hind,1,heat,phase+1.61f);
                    FeedFlame(f,t,side,hind,2,heat,phase+0.81f);
                }
                flames[i].SampleWing(root.transform,wake,phase,(hind ? 0.78f : 0.96f)*Mathf.Sqrt(heat));
            }
        }

        // A few pieces of silk keep the angle and velocity of the rib they
        // leave. Each rolls into the warm wake and burns away from the free end.
        private void LooseSilk(Flight f, float t)
        {
            for (int i=0; i<26; ++i)
            {
                int side = i%2==0 && i<21 ? 1 : -1;
                float birth = (side>0 ? 10.52f : 10.81f) + 0.084f*i + 0.051f*Hash(i,102);
                float u = (t-birth)/(0.43f+0.29f*Hash(i,103));
                if (u<=0 || u>=1) continue;
                bool hind = i%4==0;
                float chord = 0.16f+0.61f*Hash(i,101);
                float span = SeamSpan(BurnReach(birth,side),chord,hind);
                Vector3 start = Wick(f,birth,span,side,chord,hind);
                Vector3 delta = start - Wick(f,birth-0.042f,span,side,chord,hind);
                Vector3 rim = Wick(f,birth,span,side,chord+0.11f,hind)-start;
                Vector2 wind = f.Draft.Flow(birth);
                float phase = Hash(i,104)*6.283f;
                var drift = new Vector3(0.12f*wind.x+0.071f*Mathf.Sin(phase+4*u),
                    0.126f+0.116f*wind.y+0.058f*Hash(i,105),-0.056f*Hash(i,106));
                Vector3 p = start + Vector3.ClampMagnitude(delta,0.047f)*(1.44f*(1f-Mathf.Exp(-6f*u)))
                    + drift*(u*(0.58f+0.42f*u));
                float angle = Mathf.Atan2(rim.y,rim.x) + (i%3==0 ? -1 : 1)*u*(2f+4.2f*Hash(i,107));
                var along = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                var normal = Vector3.Cross(Vector3.forward,along);
                float size = 0.018f+0.014f*Hash(i,108);
                for (int k=0; k<=6; ++k)
                {
                    float x = k/6f;
                    float roll = phase+7.1f*u+2.1f*x;
                    Vector3 cross = normal*Mathf.Cos(roll) + Vector3.forward*Mathf.Sin(roll);
                    float curl = 0.18f*Mathf.Sin(4.75f*x+roll);
                    Vector3 at = p+size*((x-0.5f)*along+curl*normal);
                    float width = size*(0.10f+0.11f*Hash(i,110+k))*Mathf.Sin(3.14159f*x);
                    float edge = x-1.41f*u;
                    Color tint = Color.Lerp(Soul,Heather,0.76f*Ease(0.02f,0.41f,edge));
                    tint.a = 0.84f*Ease(0,0.09f,u)*Ease(-0.37f,0,edge);
                    Pair(at-cross*width,at+cross*width,x,2,tint);
                }
            }
        }

        private void LastSpellFire(Flight f, float t, float heat, Vector3 pivot)
        {
            float early = BurnReach(t,1), late = BurnReach(t,-1);
            float reach = 0.5f*(early+late);
            material.SetVector(LastSpell,new Vector4(t,early,heat,late));
            material.SetVector(Seam,new Vector4(BurnEdge(early),BurnEdge(late),ChordSkew,HindLead));
            if (Application.isPlaying) BurnWings(f,t);
            if (t < Crest - 0.32f) return;
            if (heat > 0f)
            {
                Glow(pivot,0.15f,Soul,heat*0.081f);
                Glow(pivot,0.061f,Soul,heat*0.31f*(1f-reach));
            }

            LooseSilk(f,t);

            // Sparks remember where the surface was when they separated.
            // They rise as the moth falls and expire before the cut to victory.
            for (int i=0; i<136; ++i)
            {
                int side = i%2==0 ? 1 : -1;
                float start = side>0 ? Stall+0.57f : Stall+0.83f;
                float birth = i<10 ? Crest-0.17f+0.39f*Hash(i,31) : Mathf.Lerp(start,WingsOut-(side>0 ? 0.59f : 0.33f),Hash(i,31));
                float u = (t-birth) / Mathf.Min(AshOut-birth,0.40f+0.51f*Hash(i,32));
                if (u<=0 || u>=1) continue;
                bool scale = i>=10 && i%3==1;
                float chord = 0.075f + 0.85f*Hash(i,27);
                float span = i<10 ? 0 : SeamSpan(BurnReach(birth,side),chord,i%3==0);
                Vector3 p = Wick(f,birth,span,side,chord,i%3==0);
                float angle = Hash(i,34)*6.28f + u*3f;
                if (scale)
                {
                    // The loosened edge carries the velocity of the actual stroke
                    // before convection draws each thin scale up into the fire.
                    Vector3 prior = Wick(f,birth-0.04f,span,side,chord,false);
                    p += Vector3.ClampMagnitude(p-prior,0.045f)*(1.7f*(1f-Mathf.Exp(-6f*u)));
                }
                var convection = f.Draft.Flow(birth+0.33f*(t-birth));
                p += new Vector3(0.23f*convection.x,0.22f*convection.y,-0.07f*convection.y)*u;
                p += new Vector3(side*0.13f*Hash(i,35)+0.055f*Mathf.Sin(angle)-0.042f,
                    0.07f+0.21f*Hash(i,36), -0.21f*Hash(i,37))*u;
                float alpha = Ease(0,0.12f,u) * (1f-Ease(0.18f,1,u));
                float radius = (0.002f+0.0045f*Hash(i,38))*(1-0.36f*u)*(1+0.46f*convection.y);
                Color c = i%4==0 ? Azure : Soul;
                var axis = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                var across = Vector3.Cross(Vector3.forward,axis);
                if (scale)
                {
                    float turn = u*8.2f+Hash(i,39)*6.28f;
                    Vector3 width = (across*Mathf.Cos(turn) + Vector3.forward*Mathf.Sin(turn))*radius;
                    Vector3 end = axis*radius*1.77f;
                    Color shard = Color.Lerp(Heather,Soul,Ease(0,0.34f,u));
                    shard.a = 0.85f*alpha;
                    Pair(p-end,p-end+width*0.07f,0,2,shard);
                    Pair(p-width*0.34f,p+width*0.77f,0.42f,2,shard);
                    shard = Color.Lerp(shard,Azure,0.56f);
                    shard.a = 0.70f*alpha;
                    Pair(p+end,p+end+width*0.23f,1,2,shard);
                }
                else
                {
                    if (i%3 == 0) Glow(p, 2.16f*radius, c, 0.14f*alpha);
                    Fleck(p,axis*(1.26f*radius),across*radius*0.69f,c*1.18f,alpha*0.84f,12);
                }
            }
        }

        private void Dust(Flight f, float u, int i)
        {
            float age = (u-f.Birth)/f.Span;
            if (age <= 0f || age >= 1f) return;
            float fade = Fade(age);
            float angle = f.Phase + age * 6f;
            Vector3 p = f.Start + f.Drift * (age * (1.5f - 0.5f*age) * 0.48f) +
                new Vector3(-0.17f + 0.12f*Mathf.Sin(angle), 0.061f*Mathf.Cos(angle), -0.13f)*age;
            float size = f.Width * Mathf.Sqrt(fade);
            Vector3 axis = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle),0);
            Vector3 across = new Vector3(-axis.y, axis.x, 0);
            Color tint = i % 7 == 0 ? Lagoon : Heather;
            if (i % 3 == 0)
            {
                Fleck(p, axis*size*0.13f, across*size*0.062f, Heather, fade*0.69f, 12);
            }
            else
            {
                Glow(p, size*0.23f, tint, fade*0.18f);
                Fleck(p, axis*size*0.09f, across*size*0.050f, tint*1.7f, fade, 12);
            }
        }

        private void Trail(Flight f, float u, bool lead)
        {
            float age = (u-f.Birth)/f.Span;
            if (age <= 0f || age >= 1f) return;
            for (int j = 0; j <= 14; j++)
            {
                float x = j / 14f;
                float a = Mathf.Max(0,age - (1f-x)*(lead ? 0.55f/f.Span : 0.065f));
                Vector3 p = Position(f, a, lead);
                Vector3 d = (Position(f,a+0.012f,lead)-p).normalized;
                Vector3 normal = new Vector3(-d.y, d.x, 0);
                Color tint = lead ? Lagoon : Heather;
                tint.a = lead ? Fade((u-FirstWing)/RiseSpan)*0.19f*(1f-Ease(Dash,Crest,u)) : Fade(age)*0.10f;
                Vector3 w = normal * ((lead ? 0.019f : 0.011f)*x);
                p += normal * (0.020f * Mathf.Sin(5.4f*x + age*5.1f) * (1-x));
                Pair(p-w,p+w,x,4,tint);
            }
        }

        public static System.Collections.IEnumerator Preview(Transform parent, Vector3 origin, float height, float duration)
        {
            using (var effect = new WitchFarewell(parent, null, origin, height))
            {
                for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
                {
                    effect.Render(t / duration);
                    yield return null;
                }
            }
        }

        // The same green-edged moth that drifts away at the end settles into the
        // opening flame. Its whole route is tied to the skippable entrance root.
        private static Vector3 ArrivalPoint(int j, float v)
        {
            float sign = j==1 ? -1 : 1;
            float t = Mathf.SmoothStep(0,1,v);
            return Cubic(new Vector3(sign*(0.77f+0.13f*j),0.19f+0.11f*j,-0.04f),
                new Vector3(sign*0.65f,0.66f+0.14f*j,0.16f),
                new Vector3(0.176f+0.32f*sign,0.51f+0.09f*j,-0.12f),
                new Vector3(0.176f+0.102f*sign,0.80f,0.104f),t);
        }

        public static System.Collections.IEnumerator Arrival(Transform parent, Vector3 foot, float h)
        {
            using (var g = new WitchFarewell(parent,null,foot,h))
            {
                for (float t=0;t<1 && parent && parent.gameObject.activeInHierarchy;t+=Time.unscaledDeltaTime/1.62f)
                {
                    g.Begin();
                    for (int j=0;j<3;j++)
                    {
                        float u = (t-0.09f*j)/0.81f;
                        if (u<=0 || u>=1) continue;
                        var p = ArrivalPoint(j,u);
                        float phi = u*29+2*j;
                        float scale = (j==0 ? 0.088f : 0.049f)*Mathf.SmoothStep(0,1,6*u)
                            * Mathf.SmoothStep(1,0.16f,(u-0.62f)/0.38f);
                        var bank = Attitude(p-ArrivalPoint(j,u-0.05f), ArrivalPoint(j,u+0.05f)-p);
                        Color tint = j==0 ? Lagoon : Heather;
                        tint.a = Mathf.SmoothStep(1,0,(u-0.76f)/0.24f);
                        g.Glow(p,scale*1.2f,tint,0.14f*tint.a);
                        for (int side=-1;side<=1;side+=2)
                        for (int w=0;w<=1;w++)
                            g.Wing(p,bank*Vector3.up*scale,bank*Vector3.right*(scale*side),bank*Vector3.back*scale,
                                phi,w==0,tint,14,-1);
                    }
                    g.Flush();
                    yield return null;
                }
            }
        }

        // Fragments leave the far edge in the direction of travel. Streaks
        // separate into individual chips before the moths take over.
        private void BreakSpell(float u)
        {
            if (u >= 0.62f) return;
            var strike = Tilt * new Vector3(-0.056f, 0.55f, -0.085f);
            float flash = Mathf.SmoothStep(1, 0, u / 0.19f);
            Glow(strike, 0.18f, Heather, 0.38f * flash);
            for (int i = 0; i < 26; i++)
            {
                float t = Mathf.Clamp01((u - 0.038f * Hash(i,7)) / (0.29f + 0.29f * Hash(i,8)));
                if (t <= 0 || t >= 1) continue;
                float angle = (Hash(i,3) - 0.44f) * 1.15f;
                Vector3 dir = new Vector3(-Mathf.Cos(angle), Mathf.Sin(angle), 0.48f * (Hash(i,6)-0.46f));
                Vector3 normal = new Vector3(-dir.y, dir.x, 0);
                float r = Hash(i,5);
                var p = strike + dir * ((0.39f + r*0.64f) * t * (2-t));
                p.y -= 0.18f*t*t;
                var c = i%5==0 ? Lagoon : Color.Lerp(Heather, new Color(2.1f,1.45f,2.7f),r);
                float fade = Mathf.SmoothStep(1,0,t);
                float length = (0.013f + 0.125f*r*r) * fade;
                Fleck(p, dir*length, normal*(0.006f + 0.009f*r)*fade, c, fade, 12);
                if (i%3 == 0) Glow(p,0.04f, c, 0.31f*fade);
            }
        }

        // Each small current starts at a different depth, curves along a fold
        // and narrows to the clasp. Only the travelling tip leaves a trail.
        private static Vector3 Inward(Vector3 start, Vector3 bow, float t)
        {
            float v = t * (0.54f + 0.46f*t);
            float bend = 4f*v*(1f-v);
            return Heart + start*(1f-v) + bow*(bend*(1.5f-v));
        }

        private void GatherLight(float seconds, float power)
        {
            if (seconds < Gather || seconds > FirstWing + 0.98f) return;
            for (int i = 0; i < 118; ++i)
            {
                float span = 0.71f + 0.46f * Hash(i,52);
                float arrival = Mathf.Lerp(Gather + span, FirstWing + 0.16f, Hash(i,53));
                float t = 1f + (seconds - arrival) / span;
                if (t <= 0 || t >= 1) continue;
                float sign = (i & 1) == 0 ? -1f : 1f;
                bool fromHem = i % 4 == 2 || i % 4 == 1;
                float x = sign * (0.25f + 0.61f*Hash(i,55));
                float y = fromHem ? -0.30f + 0.17f * Hash(i,56) : 0.04f + 0.41f * Hash(i,56);
                Vector3 offset = Tilt * new Vector3(x, y, 0.36f*Hash(i,57)-0.20f);
                float arc = (fromHem ? 1f : -1f) * (0.07f + 0.11f*Hash(i,58));
                Vector3 bow = Tilt * new Vector3(sign*(0.08f*Hash(i,54)-0.03f), arc, -0.10f);
                Vector3 tip = Inward(offset, bow, t);
                float strength = Ease(0,0.26f,t) * (1f - Ease(0.86f,1,t));
                Color hue = Hash(i,61)<0.36f ? Lagoon : Heather;
                float r = 0.0032f + 0.0076f*Hash(i,59);
                if (i % 3 == 0 || i % 7 == 0)
                {
                    for (int j = 0; j <= 9; ++j)
                    {
                        float v = j / 9f;
                        float u = Mathf.Max(0,t-(1-v)*0.25f);
                        Vector3 p = Inward(offset,bow,u);
                        Vector3 velocity = Inward(offset,bow,u+0.01f) - p;
                        Vector3 width = Vector3.Cross(Vector3.back,velocity).normalized * (r*v*0.65f);
                        hue.a = strength * v * 0.86f;
                        Pair(p-width, p+width, v, 4, hue);
                    }
                    Glow(tip,r*3.1f,hue,strength*0.32f);
                }
                Fleck(tip, Vector3.right*r, Vector3.up*r, hue*1.6f, strength, 12);
            }

            float radius = (0.030f + 0.088f*power) * (1f - 0.57f*Ease(FirstWing-0.07f,Unseal,seconds));
            Glow(Heart,radius*1.45f,Heather,0.29f*power);
            Glow(Heart,radius*0.58f,Lagoon,0.49f*power);
            Glow(Heart,radius*0.22f,new Color(1.40f,2.1f,1.56f),power);
        }

        public void Render(float progress)
        {
            if (!root) return;
            float u = progress * Duration;
            float power = HeartLight(progress);
            Begin();
            GatherLight(u, power);
            // A last trace of the gathered spell sits behind the open wings.
            float leadAge = (u-flock[Lead].Birth)/flock[Lead].Span;
            Vector3 lead = Position(flock[Lead],leadAge,true);
            float heat = SpellHeat(u);
            float halo = Ease(FirstWing, FirstWing+0.68f, u) * (1f - Ease(LeadLift,EndTime,u));
            Glow(lead, 0.268f, new Color(0.32f,0.07f,0.86f), 0.23f*halo);
            BreakSpell(u);
            float flash = BurstLight(u);
            Unfurl(u,flash);
            float glow = power + 0.36f * Ease(FirstWing, FirstWing + 0.86f, u) * (1f - Ease(LeadLift, EndTime, u));
            if (stage != null)
            {
                var seam = Vector3.Lerp(Heart,lead,Ease(FirstWing,LeadLift,u));
                stage.SetDynamicVfxLight(0,root.transform.TransformPoint(seam), new Color(0.60f,0.10f,1f), 8.2f*glow + 13f*flash,2.48f + 0.87f*flash);
                float light = 5.2f*Mathf.Min(Fade((u-FirstWing)/RiseSpan),LeadOpacity(u));
                stage.SetDynamicVfxLight(1,root.transform.TransformPoint(lead),
                    Color.Lerp(new Color(0.13f,1f,0.61f),new Color(0.06f,0.97f,0.85f),heat),
                    light + 6.4f*heat + 11f*flash,2.1f + 1.24f*flash);
            }
            // Ground response comes exclusively from moving world lights.
            for (int k = 0; k < flock.Length; ++k)
            {
                var f = flock[k];
                float pulse = Mathf.Clamp01(1f-Mathf.Abs(u-f.Birth-0.12f)/0.34f);
                // A brief glint at the separating wing, not a stationary pool
                // left at the original anchor after the cloth has moved.
                if (pulse > 0)
                {
                    var hinge = Position(f, (u-f.Birth)/f.Span, k==Lead);
                    Glow(hinge,0.052f,k%5==0 ? Lagoon : Heather,pulse*pulse*0.105f);
                }
                if (k==Lead || k%7==0) Trail(f,u,k==Lead);
            }
            for (int i = 0; i < dust.Length; ++i) Dust(dust[i],u,i);
            for (int i = 0; i < flock.Length; ++i) Moth(flock[i],u,i);

            LastSpellFire(flock[Lead],u,heat,lead);
            Flush();
        }

        public override void Dispose()
        {
            if (stage != null)
            {
                stage.ClearDynamicVfxLight(0);
                stage.ClearDynamicVfxLight(1);
            }
            for (int i=flames.Length-1; i>=0; --i) flames[i]?.Dispose();
            base.Dispose();
        }
    }
}
