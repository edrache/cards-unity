using System;

namespace OsrDungeon
{
    /// <summary>Air drawn into a void below the floor: makes a lantern flame flicker near it.</summary>
    public static class Draft
    {
        /// <summary>Largest share of the light intensity the flicker takes away at full strength.</summary>
        public const double FlickerDepth = 0.35;

        /// <summary>1 at the source, falling linearly to 0 at <paramref name="radius"/>.</summary>
        public static double Strength(double distance, double radius)
        {
            if (radius <= 0)
                return 0;

            return Math.Max(0, Math.Min(1, 1 - distance / radius));
        }

        /// <summary>Intensity multiplier in [1 - FlickerDepth * strength, 1], pulsing unevenly over time.</summary>
        public static double Flicker(double strength, double time)
        {
            strength = Math.Max(0, Math.Min(1, strength));
            double pulse = 0.5 + 0.5 * Math.Sin(time * 11.3) * Math.Sin(time * 4.7);
            return 1 - FlickerDepth * strength * pulse;
        }
    }
}
