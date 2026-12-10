using System;

namespace PuzzleApple.V5
{
    // Also compiled into the Windows PLAYBULB helper.
    internal static class LampFadeCurve
    {
        internal static float AdvanceLevel(float current, float target, float step, float finishFraction = 0)
        {
            float dark = 1f - Math.Min(1f, Math.Max(0f, current));
            if (target < current) step *= 1f + 1.5f * dark * dark;
            float distance = Math.Abs(target - current);
            step = Math.Max(step, distance * finishFraction);
            if (distance <= step) return target;
            return target > current ? current + step : current - step;
        }

        internal static float Emission(float level)
        {
            float t = Math.Min(1f, Math.Max(0f, level));
            return t * t * (3f - 2f * t);
        }
    }
}
