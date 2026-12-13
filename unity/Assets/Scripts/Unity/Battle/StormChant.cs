using UnityEngine;

namespace RainbowEngine.Unity.Battle
{
    // One chant per action, even when every target dodges. The same contact offsets
    // drive the damage numbers, weather, sound and caster. All ages are at 1x speed.
    public sealed class StormChant
    {
        private readonly bool _thunder;
        private readonly float _speed;
        private readonly float _hit;
        private float _release;

        public const float Fade = .20f;
        public float LastContact => _thunder ? ThunderRoll.Finish : StormHitSequence.Finish;
        public float RaiseAt => LastContact - (_thunder ? ThunderRoll.FinalCharge * .61f : .24f);

        public StormChant(bool thunder, float speed, float hit, float expectedRelease)
        {
            _thunder = thunder;
            _speed = speed;
            _hit = hit;
            _release = expectedRelease;
        }

        // WaitForSeconds resumes on a frame boundary. Re-anchor to the actual
        // release so a long frame during the wind-up cannot move the last hit.
        public void Launch(float release) => _release = release;
        public float Elapsed(float now) => (now - _release) * _speed;
        public float Age(float now) => Elapsed(now) - _hit;

        // The two fast return strokes light the crystal, without jerking the body.
        public float Pulse(float age)
        {
            int beat = _thunder ? ThunderRoll.StrokeAt(age) : StormHitSequence.WindBeatAt(age);
            if (beat < 0) return 0;
            float offset = _thunder ? ThunderRoll.Offset(beat) :
                beat == 0 ? 0 : beat == 1 ? StormHitSequence.Second : StormHitSequence.Finish;
            float peak = _thunder ? ThunderRoll.Strength(beat) / ThunderRoll.Strength(ThunderRoll.Count - 1)
                : beat == 0 ? .48f : beat == 1 ? .73f : 1f;
            float decay = _thunder && beat < ThunderRoll.Count - 1 ? ThunderRoll.RapidSpacing * .82f : .17f;
            return peak * (1f - Mathf.SmoothStep(0, 1, (age - offset) / decay));
        }

        public float Gather(float age)
        {
            float lead = _thunder ? ThunderRoll.FinalCharge : StormHitSequence.Finish - StormHitSequence.Second;
            return Mathf.SmoothStep(0, 1, 1 + (age - LastContact) / lead);
        }

        public float Visibility(float age) => 1f - Mathf.SmoothStep(0, 1, (age - LastContact) / Fade);
    }
}
