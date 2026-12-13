using System;

namespace RainbowEngine.Unity.Battle
{
    /// <summary>Three rapid strikes, then a long charge and a heavy finisher.
    /// Times are relative to the first contact, shared by actors, sound and the sky.</summary>
    public static class ThunderRoll
    {
        public const int Count = 4;
        public const string Rumble = "thunder_roll";
        public const float Opening = .85f;
        public const float FinalCharge = .52f;
        public const float FinalHold = .045f;
        public const float RapidSpacing = 4f / 30f;
        public const float Finish = 2f * RapidSpacing + 19f / 30f;

        public static float Offset(int beat) => beat switch
        {
            0 => 0,
            1 => RapidSpacing,
            2 => 2f * RapidSpacing,
            3 => Finish,
            _ => throw new ArgumentOutOfRangeException(nameof(beat))
        };

        public static bool IsReturn(int beat) => beat == 1 || beat == 2;

        // Two return strokes retrace the first channel. Only the final strike changes it.
        public static float Lead(int beat) => IsReturn(beat) ? .032f :
            beat == Count - 1 ? .058f : .074f;

        public static int DrawingAt(float age)
        {
            for (int i = Count - 1; i > 0; --i)
                // age is already rounded to float. Allow for a subtraction kept
                // at higher precision by Mono at the exact leader boundary.
                if (age + 1e-6f >= Offset(i) - Lead(i)) return i;
            return 0;
        }

        public static float Strength(int beat) => beat switch
        {
            0 => .82f,
            1 => .84f,
            2 => .91f,
            3 => 1.59f,
            _ => throw new ArgumentOutOfRangeException(nameof(beat))
        };

        // The three fast strikes share a single light kick. Keep the lens still as the cloud reloads.
        public static float CameraGain(int beat) => beat switch
        {
            0 => .34f,
            1 or 2 => 0f,
            _ => Strength(beat)
        };

        public static int StrokeAt(float age)
        {
            for (int i = Count - 1; i >= 0; --i)
                if (age >= Offset(i)) return i;
            return -1;
        }

        public static string Sound(int stroke) => stroke switch
        {
            0 => "thunder_impact",
            1 => "thunder_left",
            2 => "thunder_right",
            3 => "thunder_finish",
            _ => throw new ArgumentOutOfRangeException(nameof(stroke))
        };
    }
}
