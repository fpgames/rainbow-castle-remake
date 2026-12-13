using UnityEngine;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>One camera-local offset per frame, independent of camera framing and HUD.</summary>
    public sealed class BattleCameraShake
    {
        private float _shakeTime, _shakeDuration, _intensity;
        private float _impactTime, _impactDuration, _impactHold;
        private Vector2 _kick;

        // Lift, lateral sweep, then a stronger vertical release. Preserve the
        // authored shake control, including a zero amplitude for disabled motion.
        public static Vector2 WindKick(int beat, float amplitude) => amplitude * (beat switch
        {
            0 => new Vector2(-.29f, .74f),
            1 => new Vector2(1.45f, -.85f),
            2 => new Vector2(-1.51f, 2.76f),
            _ => throw new System.ArgumentOutOfRangeException(nameof(beat))
        });

        public void Reset()
        {
            _shakeTime = _shakeDuration = _intensity = 0f;
            _impactTime = _impactDuration = _impactHold = 0f;
            _kick = Vector2.zero;
        }

        // Preserve the existing short, horizontal shake for ordinary attacks.
        public void Shake(float strength, float seconds)
        {
            if (strength <= 0f || seconds <= 0f) return;
            _intensity = Mathf.Max(_intensity, strength);
            _shakeDuration = Mathf.Max(.04f, Mathf.Max(seconds, _shakeDuration - _shakeTime));
            _shakeTime = 0f;
        }

        // Hit on the first rendered frame, then return along the impact axis with a smaller
        // transverse vibration. Never accumulate displacement across targets or camera moves.
        public void Impact(Vector2 displacement, float seconds, float hold = 0f)
        {
            if (seconds <= 0f || displacement.sqrMagnitude <= 0f) return;
            _kick = Vector2.ClampMagnitude(displacement, .24f);
            _impactTime = 0f;
            _impactDuration = seconds;
            _impactHold = Mathf.Clamp(hold, 0, seconds * .5f);
        }

        public Vector2 Tick(float delta)
        {
            delta = Mathf.Max(0, delta);
            Vector2 offset = Vector2.zero;
            if (_shakeTime < _shakeDuration)
            {
                _shakeTime = Mathf.Min(_shakeDuration, _shakeTime + delta);
                float decay = 1f - _shakeTime / _shakeDuration;
                float phase = _shakeTime * 56f;
                offset = new Vector2(Mathf.Sin(phase), Mathf.Cos(phase * 1.45f) * .42f)
                    * (_intensity * decay * decay);
                if (_shakeTime >= _shakeDuration) _intensity = 0f;
            }
            if (_impactTime < _impactDuration)
            {
                // A heavy blow holds the initial displacement before springing back.
                float u = Mathf.Max(0, _impactTime - _impactHold) / (_impactDuration - _impactHold);
                float envelope = (1f-u) * (1f-u) * Mathf.Exp(-1.42f * u);
                var cross = new Vector2(-_kick.y, _kick.x);
                offset += (_kick * Mathf.Cos(18.6f * u) + cross * (.32f * Mathf.Sin(29f * u))) * envelope;
                _impactTime += delta;
            }
            return Vector2.ClampMagnitude(offset, .28f);
        }
    }
}
