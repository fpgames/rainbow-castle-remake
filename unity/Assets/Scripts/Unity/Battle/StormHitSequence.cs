using System;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>Present one resolved hit in several beats. Never repeat the combat roll,
    /// status effects or defeat. Calculate cumulative amounts so rounding stays local.</summary>
    public readonly struct StormHitSequence
    {
        public const float Second = .46f, Finish = .98f;
        private readonly int _total, _startHp, _finalHp;
        private readonly bool _thunder;

        public StormHitSequence(int damage, int displayedHp, int finalHp, bool thunder = false)
        {
            if (damage < 1) throw new ArgumentOutOfRangeException(nameof(damage));
            _total = damage;
            _startHp = Math.Max(displayedHp, finalHp);
            _finalHp = finalHp;
            _thunder = thunder;
        }

        public static int WindBeatAt(float age) => age < 0 ? -1 : age < Second ? 0 : age < Finish ? 1 : 2;
        public int Count => _thunder ? ThunderRoll.Count : 3;
        public float Offset(int beat) => _thunder ? ThunderRoll.Offset(beat) :
            beat == 0 ? 0f : beat == 1 ? Second : Finish;

        private int Cumulative(int beat)
        {
            if (beat < 0) return 0;
            if (beat == Count - 1) return _total;
            // The fast thunder strokes share 40% evenly. Round only after accumulating
            // their shares, so the last stroke keeps the remaining 60%.
            long cumulative = _thunder
                ? (long)_total * 2 * (beat + 1) / (5 * (Count - 1))
                : (long)_total * (beat == 0 ? 20 : 50) / 100;
            // Tiny damage rolls can have fewer points than contacts. Reserve the last
            // point for the finisher, omitting zero-valued popups in the earlier beats.
            int reserve = Count - 1 - beat;
            if (_total < Count) return Math.Max(0, _total - reserve);
            return Math.Min(_total - reserve, Math.Max(beat + 1, (int)cumulative));
        }

        public int Damage(int beat)
        {
            if (beat < 0 || beat >= Count) throw new ArgumentOutOfRangeException(nameof(beat));
            return Cumulative(beat) - Cumulative(beat - 1);
        }

        public int HpAfter(int beat)
        {
            if (beat < 0 || beat >= Count) throw new ArgumentOutOfRangeException(nameof(beat));
            if (beat == Count - 1) return _finalHp;
            return _startHp - (int)((long)(_startHp - _finalHp) * Cumulative(beat) / _total);
        }
    }
}
