namespace OsrDungeon
{
    public enum WireState
    {
        Armed,
        Tripped,
        Spent
    }

    /// <summary>
    /// Tripwire rules: a body walking into the wire or a pole cutting it trips it once, and the bolts fire
    /// after a short delay. The wire can be stepped over only while it is still armed.
    /// </summary>
    public sealed class TripwireRules
    {
        private readonly double fireDelay;
        private double firesAt;

        public TripwireRules(double fireDelay)
        {
            this.fireDelay = fireDelay;
        }

        public WireState State { get; private set; }
        public bool CanStepOver => State == WireState.Armed;

        /// <summary>Starts the firing delay. Returns false when the wire was already tripped or spent.</summary>
        public bool Trip(double now)
        {
            if (State != WireState.Armed)
                return false;

            State = WireState.Tripped;
            firesAt = now + fireDelay;
            return true;
        }

        /// <summary>Back to an armed wire; a pending shot is dropped.</summary>
        public void Reset()
        {
            State = WireState.Armed;
            firesAt = 0;
        }

        /// <summary>Returns true exactly once: on the update when the bolts fire.</summary>
        public bool Update(double now)
        {
            if (State != WireState.Tripped || now < firesAt)
                return false;

            State = WireState.Spent;
            return true;
        }
    }
}
