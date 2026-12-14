using System;

namespace OsrDungeon
{
    /// <summary>Visual timing inside the existing knockdown. Short holds compress all phases together.</summary>
    public readonly struct KnockdownPose
    {
        public readonly float Prone;
        public readonly float Brace;
        public readonly float Impact;

        private KnockdownPose(float prone, float brace, float impact)
        {
            Prone = prone;
            Brace = brace;
            Impact = impact;
        }

        public static KnockdownPose Sample(double elapsed, double duration)
        {
            if (elapsed <= 0 || elapsed >= duration)
                return default;

            double scale = Math.Min(1, duration / 1.1);
            double t = elapsed / scale;
            double remaining = (duration - elapsed) / scale;
            float drop = Ease(t / 0.30);
            float lift = Ease(remaining / 0.58);
            float reach = Ease(t / 0.15) * Ease(remaining / 0.26);
            float impact = Ease((t - 0.20) / 0.09) * Ease((0.46 - t) / 0.17);
            return new KnockdownPose(drop * lift, reach, impact);
        }

        private static float Ease(double value)
        {
            double t = Math.Clamp(value, 0, 1);
            return (float)(t * t * (3 - 2 * t));
        }
    }
}
