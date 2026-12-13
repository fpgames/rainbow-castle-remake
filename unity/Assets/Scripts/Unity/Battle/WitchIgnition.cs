using System.Collections;
using UnityEngine;

namespace RainbowEngine.Unity.Battle
{
    public sealed partial class HD2DBattleVfxSystem
    {
        private static readonly Color WitchJade = new Color(0.12f, 1.62f, 0.38f);
        private static readonly Color WitchViolet = new Color(0.66f, 0.065f, 1.56f);

        public void IgniteWitchFire(HD2DBattleActorView view, float hold, HD2DBattleStage stage)
        {
            if (_witchEntrance && view)
                StartCoroutine(Ignition(_witchEntrance.transform, view, hold, stage));
        }

        // Finger pads in the 336x294 cells. Measure from the live, tilted sprite,
        // not the stage floor. The small bias towards the viewer clears the cuff.
        private static Vector3 WitchPalm(HD2DBattleActorView view, float x, float y)
        {
            float pixel = view.BillboardHeight / 294f;
            return view.transform.TransformPoint(new Vector3(x - 168f, 294f - y, -4f) * pixel);
        }

        private IEnumerator Ignition(Transform parent, HD2DBattleActorView view, float hold, HD2DBattleStage stage)
        {
            float h = view.VisualBodyHeight;
            Vector3 pivot = view.transform.position;
            Color sap = WitchJade;
            Color violet = WitchViolet;
            float opened = -1f;
            using (var gas = new WitchFireVolume(parent, stage ? stage.BattleCamera : null))
            using (var g = new WitchGeometry(parent, "VFX_WitchIgnition", pivot, h))
            try
            {
                for (float t = 0; t < hold && parent && parent.gameObject.activeInHierarchy &&
                    view && view.CurrentBossPose == BossBattlePose.IntroReveal; t += Time.unscaledDeltaTime)
                {
                    if (opened < 0 && !view.IsGatheringWitchFire) opened = t;
                    float age = opened < 0 ? 0 : t - opened;
                    float toss = Mathf.SmoothStep(0.38f, 1, t / 0.22f);
                    float lift = Mathf.SmoothStep(0, 1, age / 0.32f);
                    float catchFire = Mathf.SmoothStep(0, 1, (age - 0.024f) / 0.29f);
                    float remain = hold - t;
                    float fade = Mathf.SmoothStep(0, 1, remain / 0.15f);
                    float tail = Mathf.SmoothStep(0, 1, remain / 0.26f);
                    float spark = Mathf.SmoothStep(0, 1, t / 0.135f) * fade;
                    float flare = Mathf.Exp(-95f * (age - 0.305f) * (age - 0.305f));
                    float pulse = 1 + 0.073f * Mathf.Sin(23*t) + 0.05f * Mathf.Sin(37*t + 1);
                    Vector3 fist = WitchPalm(view, 191, 119);
                    Vector3 palm = WitchPalm(view, 210, 112);
                    Vector3 hand = (view.RevealPalmWorld - pivot) / h;
                    Vector3 root = hand + Vector3.up * (0.003f + 0.009f*spark +
                        lift * (0.022f + 0.003f*Mathf.Sin(12*t) + 0.006f*flare) * fade);
                    float scale = spark * (0.21f + catchFire * (0.79f + 0.12f*flare));
                    Vector3 heart = root + Vector3.up * (0.04f * scale);

                    g.Begin();
                    // Coals trail the wrist for a moment after the palm turns up.
                    if (opened >= 0 && age < 0.14f)
                    {
                        for (int j = 1; j <= 5; j++)
                        {
                            float u = Mathf.Clamp01(age / (0.074f + 0.012f*j));
                            float along = toss * (1 - 0.126f*j*(1-u));
                            var pt = (Vector3.Lerp(fist, palm, along) - pivot) / h;
                            pt.y += 0.01f + 0.019f*Scatter(j,3) + 0.017f*u;
                            g.Glow(pt, 0.009f, sap, 0.74f*(1-u));
                        }
                    }

                    g.Glow(hand, 0.066f, sap, (0.225f - 0.11f*lift) * spark * pulse);
                    g.Glow(heart + Vector3.up * (0.043f*scale), 0.125f*scale, violet, spark*0.063f);
                    g.Glow(heart, 0.092f*scale + 0.016f, sap, 0.05f*spark*pulse);
                    gas.Sample(pivot+h*root, Quaternion.identity, 0.049f*h*scale, t, catchFire*tail, spark);
                    if (scale > 0.002f)
                    {
                        DrawWitchCinders(g, heart, scale, age, tail, sap);
                    }
                    g.Flush();
                    if (stage)
                        stage.SetDynamicVfxLight(1, pivot + h * (heart + Vector3.back*0.038f),
                            new Color(0.23f, 1, 0.255f), spark * (14 + 6*flare) * pulse, 0.215f*h, localLight: true);
                    yield return null;
                }
            }
            finally { if (stage) stage.ClearDynamicVfxLight(1); }
        }

        // Use the same volume as the reveal. Follow the displayed sprite cell:
        // at double battle speed the transitional fist can last just one tick.
        public void ChargeWitchFire(HD2DBattleActorView view, float duration, HD2DBattleStage stage)
            => StartCoroutine(ChargeFire(view, duration, stage));

        private IEnumerator ChargeFire(HD2DBattleActorView view, float duration, HD2DBattleStage stage)
        {
            float h = view.VisualBodyHeight;
            Vector3 origin = view.transform.position;
            float lifted = -1;
            using (var gas = new WitchFireVolume(transform, stage ? stage.BattleCamera : null))
            using (var embers = new WitchGeometry(transform, "VFX_WitchCast", origin, h))
            try
            {
                for (float t = 0; t < 1 && view; t += Time.deltaTime / duration)
                {
                    bool raised = view.IsWitchPalmRaised;
                    if (raised && lifted < 0) lifted = t;
                    float open = raised ? Mathf.SmoothStep(0, 1, (t-lifted)/0.21f) : 0;
                    float ignition = Mathf.SmoothStep(0, 1, t / 0.28f);
                    float close = Mathf.SmoothStep(0, 1, (1-t) / 0.22f);
                    float scale = (0.46f + 0.54f*open) * ignition * close;
                    Vector3 hand = raised ? WitchPalm(view, 201, 69) : WitchPalm(view, 191, 119);
                    Vector3 flame = hand + Vector3.up * (h * 0.012f * scale);
                    float clock = t * 0.48f;
                    gas.Sample(flame, Quaternion.identity, 0.058f*h*scale, clock, scale, ignition*close);
                    Vector3 heart = (flame-origin)/h + Vector3.up*(0.043f*scale);
                    embers.Begin();
                    if (raised && open < 1)
                    {
                        // Carry a few sparks across the gap between fist and raised fingers.
                        Vector3 fist = (WitchPalm(view,191,119)-origin)/h;
                        for (int j = 0; j < 8; j++)
                        {
                            float u = open + (1-open)*(j+0.5f)/8;
                            Vector3 pt = Vector3.Lerp(fist,heart,u);
                            pt.x += Mathf.Sin(u*3.14f)*0.036f;
                            embers.Glow(pt, 0.010f, j%3 == 0 ? WitchViolet : WitchJade,
                                (1-open)*u*ignition*0.72f);
                        }
                    }
                    embers.Glow(heart, 0.125f*scale, WitchViolet, 0.18f*scale);
                    embers.Glow((hand-origin)/h, 0.066f, WitchJade, 0.25f*scale);
                    DrawWitchCinders(embers, heart, scale, clock+0.17f, close, WitchJade);
                    embers.Flush();
                    if (stage) stage.SetDynamicVfxLight(1, hand+Vector3.back*(0.05f*h),
                        WitchJade, 9*scale, 0.23f*h, localLight: true);
                    yield return null;
                }
            }
            finally { if (stage) stage.ClearDynamicVfxLight(1); }
        }

        private static void DrawWitchCinders(WitchGeometry g, Vector3 heart, float scale, float age, float tail, Color sap)
        {
            for (int j = 0; j < 34; ++j)
            {
                float u = (age - 0.10f - j*0.038f) / (0.28f + 0.24f*Scatter(j, 19));
                if (u <= 0 || u >= 1) continue;
                float side = (j & 1) == 0 ? -1 : 1;
                float drift = u*(0.056f + Scatter(j,7)*0.061f);
                float phase = j*2.3f + 6*u;
                var pt = heart + scale * new Vector3(
                    side*(0.047f + 0.021f*Mathf.Sin(u*2.7f)) + 0.016f*Mathf.Sin(phase) - drift*u*0.28f,
                    -0.028f + drift*(1.55f + Scatter(j,9)) + 0.035f*Scatter(j,17), 0.036f*Mathf.Cos(phase));
                float intensity = Mathf.Sin(Mathf.PI*u)*tail;
                float size = (0.0026f + 0.0031f*Scatter(j,4)) * scale;
                Vector3 dir = Axis(1.57f - 0.55f*Mathf.Cos(phase) + 0.35f*u);
                var hue = j%4 == 0 ? sap : new Color(1.52f, 0.64f, 2.4f);
                g.Glow(pt, size*2.72f, hue, 0.22f*intensity);
                // A few embers detach as hooked tips with a lit leading edge.
                if (j%3 == 1 || j%5 == 0)
                {
                    Vector3 across = new Vector3(-dir.y,dir.x,0)*size;
                    for (int k=0;k<=6;k++)
                    {
                        float along = k/6f;
                        float sweep = Mathf.Sin(3.14159f*along);
                        Vector3 center = pt + dir*((along-0.48f)*size*(4.8f+1.6f*side))
                            + across*(side*(sweep+along*along*0.8f));
                        Vector3 width = across * (sweep*(1.38f-along));
                        Color edge = Color.Lerp(WitchViolet, hue, 0.22f+0.78f*along);
                        edge.a = intensity;
                        g.Pair(center-width,center+width,along,2,edge);
                    }
                    continue;
                }
                g.Fleck(pt, dir*(size*(j%3 == 0 ? 2.75f : 1.52f)),
                    new Vector3(-dir.y, dir.x, 0)*size, hue, intensity, 12);
            }
        }
    }
}
