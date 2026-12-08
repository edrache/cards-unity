namespace OsrDungeon
{
    public enum LidState
    {
        Closed,
        SwungOpen,
        Jammed,
        Ajar
    }

    public enum LidResponse
    {
        None,
        Hollow,
        SwungOpen,
        Jammed,
        Rearmed
    }

    /// <summary>
    /// Trapdoor rules: a pole strike swings the lid open on its
    /// counterweight for <see cref="SwingOpenDuration"/>, a pole in the hinge gap jams it shut, and a fall
    /// leaves it ajar for good. Any lid that is not jammed drops whoever stands on it.
    /// </summary>
    public sealed class TrapdoorLid
    {
        public const double SwingOpenDuration = 3.0;

        private double closesAt;

        public LidState State { get; private set; }
        public bool IsOpenHole => State == LidState.SwungOpen || State == LidState.Ajar;
        public bool DropsWeight => State != LidState.Jammed;

        public LidResponse Strike(double now)
        {
            switch (State)
            {
                case LidState.Jammed:
                    return LidResponse.Hollow;

                case LidState.Closed:
                    State = LidState.SwungOpen;
                    closesAt = now + SwingOpenDuration;
                    return LidResponse.SwungOpen;

                default:
                    return LidResponse.None;
            }
        }

        public LidResponse StrikeHinge()
        {
            if (State != LidState.Closed)
                return LidResponse.None;

            State = LidState.Jammed;
            return LidResponse.Jammed;
        }

        public LidResponse Unjam()
        {
            if (State != LidState.Jammed)
                return LidResponse.None;

            State = LidState.Closed;
            return LidResponse.Rearmed;
        }

        public void Update(double now)
        {
            if (State == LidState.SwungOpen && now >= closesAt)
                State = LidState.Closed;
        }

        /// <summary>Back to how it was built: closed, nothing pending.</summary>
        public void Reset()
        {
            State = LidState.Closed;
            closesAt = 0;
        }

        public void Fall()
        {
            if (State != LidState.Jammed)
                State = LidState.Ajar;
        }
    }
}
