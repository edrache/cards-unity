using System;

namespace OsrDungeon
{
    public enum SubstanceKind
    {
        Water,
        Blood,
        Chalk,
        Oil,
        Mud
    }

    /// <summary>How a substance behaves on feet and on the floor. Times are world seconds.</summary>
    public readonly struct SubstanceProfile
    {
        public SubstanceProfile(SubstanceKind kind, int stepsOnFeet, double secondsOnFeet, double printLifetime)
        {
            Kind = kind;
            StepsOnFeet = Math.Max(1, stepsOnFeet);
            SecondsOnFeet = Math.Max(0.001, secondsOnFeet);
            PrintLifetime = Math.Max(0.001, printLifetime);
        }

        public SubstanceKind Kind { get; }

        /// <summary>Prints a full load produces.</summary>
        public int StepsOnFeet { get; }

        /// <summary>Time until the substance has dried or worn off, even standing still.</summary>
        public double SecondsOnFeet { get; }

        /// <summary>Time a print stays on the floor.</summary>
        public double PrintLifetime { get; }
    }

    /// <summary>
    /// What one creature carries on its feet: a single substance whose print strength is the lower of the
    /// remaining step share and the remaining time share, so a trail fades out instead of stopping abruptly.
    /// Soaking in another substance replaces the load; soaking again refills it.
    /// </summary>
    public sealed class FootLoad
    {
        private int stepsLeft;
        private double soakedAt;

        public bool HasLoad { get; private set; }
        public SubstanceProfile Profile { get; private set; }

        public void Soak(SubstanceProfile profile, double now)
        {
            Profile = profile;
            stepsLeft = profile.StepsOnFeet;
            soakedAt = now;
            HasLoad = true;
        }

        public float Strength(double now)
        {
            if (!HasLoad)
                return 0f;

            double stepShare = (double)stepsLeft / Profile.StepsOnFeet;
            double timeShare = 1.0 - (now - soakedAt) / Profile.SecondsOnFeet;
            return (float)Math.Max(0.0, Math.Min(1.0, Math.Min(stepShare, timeShare)));
        }

        /// <summary>Nothing on the feet any more (burned off, washed off).</summary>
        public void Clear()
        {
            HasLoad = false;
            stepsLeft = 0;
        }

        /// <summary>Strength of the next print; uses one step. False (and the load is gone) once nothing is left.</summary>
        public bool TryTakeStep(double now, out float strength)
        {
            strength = Strength(now);
            if (strength <= 0f)
            {
                HasLoad = false;
                strength = 0f;
                return false;
            }

            stepsLeft--;
            return true;
        }
    }
}
