using System;
using System.Collections.Generic;

namespace OsrDungeon
{
    /// <summary>One tumbler's confirm window, in seconds from the start of its cue.</summary>
    public readonly struct LockWindow
    {
        public LockWindow(double earliest, double latest, double cueDuration)
        {
            Earliest = earliest;
            Latest = Math.Max(earliest, latest);
            CueDuration = Math.Max(cueDuration, Latest + 0.1);
        }

        public double Earliest { get; }
        public double Latest { get; }
        public double CueDuration { get; }
    }

    public enum LockStep
    {
        None,
        Advanced,
        Opened,
        Early,
        Late
    }

    /// <summary>
    /// Lock-picking rules shared by every lock type: the player confirms each tumbler inside its window,
    /// the next cue starts at once, a miss (early, late or a cue running out) loses one set tumbler and
    /// restarts the cue after <see cref="RetryDelay"/>. Progress survives <see cref="Cancel"/>.
    /// </summary>
    public sealed class LockAttempt
    {
        public const double RetryDelay = 0.4;

        private enum Phase
        {
            Idle,
            Cue,
            Pause
        }

        private readonly LockWindow[] windows;
        private Phase phase;
        private double cueStartedAt;
        private double pauseUntil;

        public LockAttempt(IReadOnlyList<LockWindow> windows)
        {
            if (windows == null || windows.Count == 0)
                throw new ArgumentException("A lock needs at least one tumbler window.", nameof(windows));

            this.windows = new LockWindow[windows.Count];
            for (int i = 0; i < windows.Count; i++)
                this.windows[i] = windows[i];
        }

        public int TumblerCount => windows.Length;
        public int Reached { get; private set; }
        public bool IsOpen => Reached >= windows.Length;
        public bool IsRunning => phase != Phase.Idle;

        /// <summary>The window of the tumbler being worked (the last one once open).</summary>
        public LockWindow Current => windows[Math.Min(Reached, windows.Length - 1)];

        public float WindowStart => (float)(Current.Earliest / Current.CueDuration);
        public float WindowEnd => (float)(Current.Latest / Current.CueDuration);

        public void Start(double now)
        {
            if (IsOpen || IsRunning)
                return;

            BeginCue(now);
        }

        public LockStep Confirm(double now)
        {
            if (phase != Phase.Cue)
                return LockStep.None;

            double elapsed = now - cueStartedAt;
            LockWindow window = Current;
            if (elapsed < window.Earliest)
                return Miss(now, LockStep.Early);
            if (elapsed > window.Latest)
                return Miss(now, LockStep.Late);

            Reached++;
            if (IsOpen)
            {
                phase = Phase.Idle;
                return LockStep.Opened;
            }

            BeginCue(now);
            return LockStep.Advanced;
        }

        public LockStep Update(double now)
        {
            if (phase == Phase.Cue && now - cueStartedAt > Current.CueDuration)
                return Miss(now, LockStep.Late);

            if (phase == Phase.Pause && now >= pauseUntil)
                BeginCue(pauseUntil);

            return LockStep.None;
        }

        public void Cancel()
        {
            phase = Phase.Idle;
        }

        public float Progress(double now)
        {
            if (phase != Phase.Cue)
                return 0f;

            double position = (now - cueStartedAt) / Current.CueDuration;
            return (float)Math.Max(0.0, Math.Min(1.0, position));
        }

        private void BeginCue(double now)
        {
            phase = Phase.Cue;
            cueStartedAt = now;
        }

        private LockStep Miss(double now, LockStep step)
        {
            Reached = Math.Max(0, Reached - 1);
            phase = Phase.Pause;
            pauseUntil = now + RetryDelay;
            return step;
        }
    }
}
